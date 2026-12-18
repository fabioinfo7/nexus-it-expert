using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record OllamaRuntimeDownloadProgress(string Stage, long? ReceivedBytes, long? TotalBytes)
{
    public double? Percent => TotalBytes is > 0 && ReceivedBytes is not null
        ? Math.Clamp(ReceivedBytes.Value * 100d / TotalBytes.Value, 0d, 100d) : null;
}

public sealed record OllamaRuntimeBootstrapResult(bool Success, string Version, string Message);

/// <summary>Downloads the official Windows standalone archive into the portable application folder.</summary>
public sealed class PortableOllamaRuntimeBootstrapper
{
    private static readonly Uri LatestReleaseUri = new("https://api.github.com/repos/ollama/ollama/releases/latest");
    private readonly HttpClient _http;
    private readonly string _runtimeDirectory;

    public PortableOllamaRuntimeBootstrapper(HttpClient httpClient, string applicationDirectory)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (!string.IsNullOrWhiteSpace(httpClient.BaseAddress))
            throw new ArgumentException("Use um HttpClient sem BaseAddress para consultar a API oficial.", nameof(httpClient));
        _http = httpClient;
        _runtimeDirectory = Path.Combine(Path.GetFullPath(applicationDirectory), "Runtime", "Ollama");
    }

    public async Task<OllamaRuntimeBootstrapResult> PrepareAsync(
        IProgress<OllamaRuntimeDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return new(false, "", "A preparação automática está disponível somente no Windows.");
        var architecture = RuntimeInformation.ProcessArchitecture;
        var assetName = architecture switch
        {
            Architecture.X64 => "ollama-windows-amd64.zip",
            Architecture.Arm64 => "ollama-windows-arm64.zip",
            _ => ""
        };
        if (assetName.Length == 0)
            return new(false, "", $"Arquitetura não suportada: {architecture}.");

        var releaseRequest = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUri);
        releaseRequest.Headers.UserAgent.ParseAdd("NEXUS-IT-Expert/1.22");
        releaseRequest.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var releaseResponse = await _http.SendAsync(releaseRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        releaseResponse.EnsureSuccessStatusCode();
        using var releaseStream = await releaseResponse.Content.ReadAsStreamAsync(cancellationToken);
        using var release = await JsonDocument.ParseAsync(releaseStream, cancellationToken: cancellationToken);
        var root = release.RootElement;
        var version = root.TryGetProperty("tag_name", out var tag) ? tag.GetString() ?? "" : "";
        if (string.IsNullOrWhiteSpace(version) || !root.TryGetProperty("assets", out var assets))
            throw new InvalidDataException("A API oficial não retornou uma versão e seus assets.");

        JsonElement selected = default;
        foreach (var asset in assets.EnumerateArray())
        {
            if (asset.TryGetProperty("name", out var name) && name.GetString() == assetName)
            {
                selected = asset;
                break;
            }
        }
        if (selected.ValueKind == JsonValueKind.Undefined)
            return new(false, version, $"A versão oficial {version} não publicou o pacote {assetName}.");

        var downloadUrl = new Uri(selected.GetProperty("browser_download_url").GetString() ?? "");
        if (downloadUrl.Scheme != Uri.UriSchemeHttps || downloadUrl.Host != "github.com" ||
            !downloadUrl.AbsolutePath.StartsWith("/ollama/ollama/releases/download/", StringComparison.Ordinal))
            throw new InvalidDataException("A URL do pacote não pertence ao repositório oficial de releases Ollama.");

        var digest = selected.TryGetProperty("digest", out var digestElement) ? digestElement.GetString() : null;
        if (string.IsNullOrWhiteSpace(digest) || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ||
            digest.Length != 71 || !digest.AsSpan(7).ToString().All(Uri.IsHexDigit))
            throw new InvalidDataException("A release não forneceu um digest SHA-256 confiável para o pacote.");

        var stagingRoot = Path.Combine(Path.GetDirectoryName(_runtimeDirectory)!, "Ollama.staging-" + Guid.NewGuid().ToString("N"));
        var archivePath = Path.Combine(stagingRoot, assetName);
        var extractPath = Path.Combine(stagingRoot, "extracted");
        Directory.CreateDirectory(stagingRoot);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
            request.Headers.UserAgent.ParseAdd("NEXUS-IT-Expert/1.22");
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var finalUri = response.RequestMessage?.RequestUri;
            if (finalUri is null || finalUri.Scheme != Uri.UriSchemeHttps ||
                finalUri.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException("O download foi redirecionado para um host não autorizado.");

            var total = response.Content.Headers.ContentLength;
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(archivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, true))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[1024 * 1024];
                long received = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    hash.AppendData(buffer, 0, read);
                    received += read;
                    progress?.Report(new("Baixando runtime oficial", received, total));
                }
                await output.FlushAsync(cancellationToken);
                var actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
                if (!string.Equals(actual, digest[7..], StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A verificação SHA-256 falhou. O pacote foi descartado e não será extraído.");
            }

            progress?.Report(new("Verificando e extraindo pacote", 0, null));
            Directory.CreateDirectory(extractPath);
            using (var archive = ZipFile.OpenRead(archivePath))
            {
                foreach (var entry in archive.Entries)
                {
                    var destination = Path.GetFullPath(Path.Combine(extractPath, entry.FullName));
                    var prefix = Path.GetFullPath(extractPath) + Path.DirectorySeparatorChar;
                    if (!destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("O pacote contém um caminho de extração inválido.");
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith("\\", StringComparison.Ordinal))
                    {
                        Directory.CreateDirectory(destination);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    await using var source = entry.Open();
                    await using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    await source.CopyToAsync(target, cancellationToken);
                }
            }

            var executable = Directory.GetFiles(extractPath, "ollama.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (executable is null || new FileInfo(executable).Length < 1024 * 1024)
                throw new InvalidDataException("O pacote não contém um ollama.exe válido.");
            var stagedRuntime = Path.Combine(stagingRoot, "runtime");
            Directory.CreateDirectory(stagedRuntime);
            var sourceRoot = Path.GetDirectoryName(executable)!;
            foreach (var file in Directory.EnumerateFiles(sourceRoot))
                File.Copy(file, Path.Combine(stagedRuntime, Path.GetFileName(file)), true);
            if (!File.Exists(Path.Combine(stagedRuntime, "ollama.exe")))
                throw new InvalidDataException("Não foi possível preparar o executável Ollama.");

            var parent = Path.GetDirectoryName(_runtimeDirectory)!;
            Directory.CreateDirectory(parent);
            var backup = _runtimeDirectory + ".previous";
            if (Directory.Exists(backup)) Directory.Delete(backup, true);
            if (Directory.Exists(_runtimeDirectory)) Directory.Move(_runtimeDirectory, backup);
            try
            {
                Directory.Move(stagedRuntime, _runtimeDirectory);
                if (!File.Exists(Path.Combine(_runtimeDirectory, "ollama.exe")))
                    throw new InvalidDataException("A instalação portátil não passou na validação final.");
                if (Directory.Exists(backup)) Directory.Delete(backup, true);
            }
            catch
            {
                if (Directory.Exists(_runtimeDirectory)) Directory.Delete(_runtimeDirectory, true);
                if (Directory.Exists(backup)) Directory.Move(backup, _runtimeDirectory);
                throw;
            }

            progress?.Report(new("Runtime portátil preparado", 1, 1));
            return new(true, version, $"Ollama {version} foi verificado e preparado no SSD externo.");
        }
        finally
        {
            try { if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, true); } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
