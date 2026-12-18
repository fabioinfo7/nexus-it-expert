using System.Diagnostics;
using System.ComponentModel;
using System.Net;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record PortableOllamaLayout(
    string RootDirectory,
    string RuntimeExecutable,
    string ModelsDirectory,
    string DataDirectory);

public sealed record PortableOllamaStartResult(
    bool IsReady,
    bool StartedByNexus,
    string Message);

/// <summary>
/// Starts only an Ollama executable bundled beside NEXUS. It never searches PATH,
/// reads a system installation, or writes models outside the portable data folder.
/// </summary>
public sealed class PortableOllamaRuntimeManager : IDisposable
{
    private readonly PortableOllamaLayout _layout;
    private Process? _process;
    private bool _disposed;

    public PortableOllamaRuntimeManager(string applicationDirectory)
    {
        if (string.IsNullOrWhiteSpace(applicationDirectory))
            throw new ArgumentException("Informe a pasta da aplicação NEXUS.", nameof(applicationDirectory));

        var root = Path.GetFullPath(applicationDirectory);
        var data = Path.Combine(root, "Data", "AI");
        _layout = new PortableOllamaLayout(
            root,
            Path.Combine(root, "Runtime", "Ollama", "ollama.exe"),
            Path.Combine(data, "Models"),
            data);
    }

    public PortableOllamaLayout Layout => _layout;

    public async Task<PortableOllamaStartResult> EnsureStartedAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!OperatingSystem.IsWindows())
            return new(false, false, "O runtime portátil atual está preparado somente para Windows.");

        if (!File.Exists(_layout.RuntimeExecutable))
            return new(false, false,
                $"Runtime portátil não encontrado: {_layout.RuntimeExecutable}. Coloque a distribuição Windows do Ollama em Runtime\\Ollama no SSD.");

        Directory.CreateDirectory(_layout.ModelsDirectory);

        using var probe = new HttpClient { Timeout = TimeSpan.FromMilliseconds(700) };
        try
        {
            using var response = await probe.GetAsync("http://127.0.0.1:11434/api/tags", cancellationToken);
            if (response.IsSuccessStatusCode)
                return new(false, false,
                    "A porta local 11434 já está ocupada por um serviço Ollama externo. A NEXUS não o utilizará para preservar o isolamento portátil.");
        }
        catch (HttpRequestException) { }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }

        var startInfo = new ProcessStartInfo
        {
            FileName = _layout.RuntimeExecutable,
            Arguments = "serve",
            WorkingDirectory = Path.GetDirectoryName(_layout.RuntimeExecutable)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = false,
            RedirectStandardError = false
        };
        startInfo.Environment["OLLAMA_HOST"] = "127.0.0.1:11434";
        startInfo.Environment["OLLAMA_MODELS"] = _layout.ModelsDirectory;
        startInfo.Environment["OLLAMA_KEEP_ALIVE"] = "5m";

        try
        {
            _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            if (!_process.Start())
            {
                _process.Dispose();
                _process = null;
                return new(false, false, "O Windows não conseguiu iniciar o runtime portátil Ollama.");
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            _process?.Dispose();
            _process = null;
            return new(false, false, $"Falha ao iniciar o runtime portátil: {ex.Message}");
        }

        using var readiness = new HttpClient { Timeout = TimeSpan.FromMilliseconds(900) };
        var deadline = DateTime.UtcNow.AddSeconds(25);
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_process.HasExited)
                return new(false, false, "O runtime portátil encerrou durante a inicialização. Verifique os arquivos distribuídos no SSD.");

            try
            {
                using var response = await readiness.GetAsync("http://127.0.0.1:11434/api/tags", cancellationToken);
                if (response.IsSuccessStatusCode)
                    return new(true, true, "Runtime Ollama iniciado a partir do SSD externo; modelos direcionados à pasta portátil.");
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }

            await Task.Delay(500, cancellationToken);
        }

        StopOwnedProcess();
        return new(false, false, "O runtime portátil não respondeu dentro de 25 segundos.");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopOwnedProcess();
    }

    private void StopOwnedProcess()
    {
        if (_process is null) return;
        try
        {
            if (!_process.HasExited)
                _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        finally
        {
            _process.Dispose();
            _process = null;
        }
    }
}
