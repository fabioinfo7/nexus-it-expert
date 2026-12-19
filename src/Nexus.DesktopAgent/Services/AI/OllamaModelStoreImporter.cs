using System.Security.Cryptography;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record OllamaModelStoreImportResult(
    int StoresFound,
    int FilesCopied,
    int FilesAlreadyPresent,
    int FilesSkipped,
    IReadOnlyList<string> Sources,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Imports an existing Ollama model store into the portable OLLAMA_MODELS directory.
/// Keeps the store layout intact (blobs/manifests/manifests-v2/metadata); blob files
/// are content-addressed and must never be renamed to .gguf.
/// </summary>
public static class OllamaModelStoreImporter
{
    private static readonly string[] StoreDirectories = ["blobs", "manifests", "manifests-v2", "metadata"];

    public static async Task<OllamaModelStoreImportResult> ImportKnownStoresAsync(
        string destinationDirectory,
        string? applicationDirectory = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationDirectory);
        var destination = Path.GetFullPath(destinationDirectory);
        Directory.CreateDirectory(destination);

        var roots = GetSearchRoots(applicationDirectory)
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var stores = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FindStores(root, stores, 0, cancellationToken);
        }

        var sources = new List<string>();
        var warnings = new List<string>();
        var copied = 0;
        var present = 0;
        var skipped = 0;

        foreach (var source in stores.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (PathsEqual(source, destination))
            {
                sources.Add(source + " (já é a pasta de destino)");
                continue;
            }

            sources.Add(source);
            progress?.Report($"Armazenamento Ollama encontrado: {source}");
            foreach (var directoryName in StoreDirectories)
            {
                var sourceDirectory = Path.Combine(source, directoryName);
                if (!Directory.Exists(sourceDirectory)) continue;

                foreach (var file in Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var relative = Path.GetRelativePath(sourceDirectory, file);
                    var target = Path.Combine(destination, directoryName, relative);
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.Length == 0)
                        {
                            skipped++;
                            warnings.Add($"Arquivo vazio ignorado: {file}");
                            continue;
                        }

                        if (directoryName.Equals("blobs", StringComparison.OrdinalIgnoreCase) &&
                            !await HasValidBlobDigestAsync(file, cancellationToken).ConfigureAwait(false))
                        {
                            skipped++;
                            warnings.Add($"Blob com hash inválido ignorado: {file}");
                            continue;
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (File.Exists(target))
                        {
                            var existing = new FileInfo(target);
                            if (existing.Length == info.Length)
                            {
                                present++;
                            }
                            else
                            {
                                skipped++;
                                warnings.Add($"Conflito preservado; arquivo de destino não foi sobrescrito: {target}");
                            }
                            continue;
                        }

                        var temporary = target + ".aurix-importing-" + Guid.NewGuid().ToString("N");
                        try
                        {
                            await using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true))
                            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, true))
                                await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);

                            try { File.Move(temporary, target, false); copied++; }
                            catch (IOException) when (File.Exists(target)) { present++; }
                        }
                        finally
                        {
                            try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { }
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
                    {
                        skipped++;
                        warnings.Add($"Falha ao copiar {file}: {ex.Message}");
                    }
                }
            }
        }

        progress?.Report($"Importação concluída: {copied} copiado(s), {present} já existente(s), {skipped} ignorado(s).");
        return new OllamaModelStoreImportResult(stores.Count, copied, present, skipped, sources, warnings);
    }

    private static IEnumerable<string> GetSearchRoots(string? applicationDirectory)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(profile))
            yield return Path.Combine(profile, ".ollama", "models");
        if (!string.IsNullOrWhiteSpace(local))
            yield return Path.Combine(local, "Ollama", "models");

        var app = string.IsNullOrWhiteSpace(applicationDirectory) ? AppContext.BaseDirectory : applicationDirectory;
        var fullApp = Path.GetFullPath(app);
        yield return fullApp;
        yield return Path.Combine(fullApp, "Models");
        yield return Path.Combine(fullApp, "model");
        yield return Path.Combine(fullApp, "Data", "AI", "Models");
    }

    private static void FindStores(string directory, ISet<string> stores, int depth, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (IsStoreRoot(directory))
        {
            stores.Add(Path.GetFullPath(directory));
            return;
        }

        if (depth >= 4) return;
        IEnumerable<string> children;
        try
        {
            children = Directory.EnumerateDirectories(directory)
                .Where(path => !Path.GetFileName(path).Equals("blobs", StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }

        foreach (var child in children)
            FindStores(child, stores, depth + 1, cancellationToken);
    }

    private static bool IsStoreRoot(string directory) =>
        Directory.Exists(Path.Combine(directory, "blobs")) &&
        (Directory.Exists(Path.Combine(directory, "manifests")) ||
         Directory.Exists(Path.Combine(directory, "manifests-v2")));

    private static bool PathsEqual(string left, string right)
    {
        var a = Path.TrimEndingDirectorySeparator(Path.GetFullPath(left));
        var b = Path.TrimEndingDirectorySeparator(Path.GetFullPath(right));
        return string.Equals(a, b, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static async Task<bool> HasValidBlobDigestAsync(string path, CancellationToken cancellationToken)
    {
        var name = Path.GetFileName(path);
        if (!name.StartsWith("sha256-", StringComparison.OrdinalIgnoreCase)) return true;
        var expected = name[7..];
        if (expected.Length != 64 || !expected.All(Uri.IsHexDigit)) return false;

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        return actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }
}
