using System.Diagnostics;
using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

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

public sealed record PortableOllamaInstallationInfo(
    bool Exists,
    bool IsValid,
    string Version,
    long ExecutableSizeBytes,
    string Message);

/// <summary>
/// Starts only an Ollama executable bundled beside NEXUS. Its process is assigned
/// to a Windows Job Object configured to terminate all associated processes when
/// the owning NEXUS process closes the job handle.
/// </summary>
public sealed class PortableOllamaRuntimeManager : IDisposable
{
    private readonly PortableOllamaLayout _layout;
    private Process? _process;
    private SafeFileHandle? _jobHandle;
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

    public async Task<PortableOllamaInstallationInfo> InspectInstallationAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!File.Exists(_layout.RuntimeExecutable))
            return new(false, false, "", 0, "Runtime portátil ausente no SSD.");

        var size = new FileInfo(_layout.RuntimeExecutable).Length;
        if (size < 1024 * 1024)
            return new(true, false, "", size, "O executável portátil está incompleto ou tem tamanho inválido.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = _layout.RuntimeExecutable,
                Arguments = "--version",
                WorkingDirectory = Path.GetDirectoryName(_layout.RuntimeExecutable)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        try
        {
            if (!process.Start())
                return new(true, false, "", size, "Não foi possível consultar a versão do runtime portátil.");
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output = (await stdout).Trim();
            if (output.Length == 0) output = (await stderr).Trim();
            if (process.ExitCode != 0 || output.Length == 0)
                return new(true, false, "", size, "O executável não confirmou uma versão válida.");
            return new(true, true, output, size, $"Runtime portátil válido: {output}.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            return new(true, false, "", size, "A verificação de versão excedeu 8 segundos.");
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return new(true, false, "", size, $"Falha ao validar o executável portátil: {ex.Message}");
        }
    }

    public void Stop() => StopOwnedProcess();

    public async Task<PortableOllamaStartResult> EnsureStartedAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!OperatingSystem.IsWindows())
            return new(false, false, "O runtime portátil atual está preparado somente para Windows.");

        if (_process is { HasExited: false })
            return new(true, true, "O runtime portátil já está em execução sob gerenciamento da NEXUS.");

        StopOwnedProcess();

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

        SafeFileHandle? job = null;
        Process? process = null;
        try
        {
            job = CreateKillOnCloseJob();
            if (job.IsInvalid)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Não foi possível criar o Windows Job Object.");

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

            process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            if (!process.Start())
                throw new InvalidOperationException("O Windows não conseguiu iniciar o runtime portátil Ollama.");

            if (!AssignProcessToJobObject(job, process.Handle))
                throw new Win32Exception(Marshal.GetLastWin32Error(),
                    "O Windows iniciou o runtime, mas não permitiu vinculá-lo ao Job Object. O processo será encerrado por segurança.");

            _process = process;
            _jobHandle = job;
            process = null;
            job = null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            try { if (process is { HasExited: false }) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            process?.Dispose();
            job?.Dispose();
            return new(false, false, $"Falha ao iniciar/isolar o runtime portátil: {ex.Message}");
        }

        using var readiness = new HttpClient { Timeout = TimeSpan.FromMilliseconds(900) };
        var deadline = DateTime.UtcNow.AddSeconds(25);
        try
        {
            while (DateTime.UtcNow < deadline)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_process is null || _process.HasExited)
                {
                    var exitCode = _process?.ExitCode;
                    StopOwnedProcess();
                    return new(false, false, $"O runtime portátil encerrou durante a inicialização (código {exitCode}). Verifique os arquivos no SSD.");
                }

                try
                {
                    using var response = await readiness.GetAsync("http://127.0.0.1:11434/api/tags", cancellationToken);
                    if (response.IsSuccessStatusCode)
                        return new(true, true, "Runtime Ollama iniciado no SSD e protegido por Windows Job Object; modelos direcionados à pasta portátil.");
                }
                catch (HttpRequestException) { }
                catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested) { }

                await Task.Delay(500, cancellationToken);
            }

            StopOwnedProcess();
            return new(false, false, "O runtime portátil não respondeu dentro de 25 segundos.");
        }
        catch (OperationCanceledException)
        {
            StopOwnedProcess();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopOwnedProcess();
    }

    private void StopOwnedProcess()
    {
        // Closing a kill-on-close job terminates the runtime and every process
        // assigned to it, including children created by Ollama.
        _jobHandle?.Dispose();
        _jobHandle = null;

        if (_process is null) return;
        try
        {
            if (!_process.HasExited)
                _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) { }
        catch (Win32Exception) { }
        finally
        {
            _process.Dispose();
            _process = null;
        }
    }

    private static SafeFileHandle CreateKillOnCloseJob()
    {
        var handle = CreateJobObject(IntPtr.Zero, null);
        if (handle.IsInvalid) return handle;

        var information = new JobObjectExtendedLimitInformation
        {
            BasicLimitInformation = new JobObjectBasicLimitInformation
            {
                LimitFlags = JobObjectLimitKillOnJobClose
            }
        };

        var size = (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>();
        if (!SetInformationJobObject(handle, JobObjectInfoClass.ExtendedLimitInformation, ref information, size))
        {
            var error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error, "Não foi possível configurar encerramento automático do Job Object.");
        }

        return handle;
    }

    private const uint JobObjectLimitKillOnJobClose = 0x00002000;

    private enum JobObjectInfoClass
    {
        ExtendedLimitInformation = 9
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObject(IntPtr jobAttributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetInformationJobObject(
        SafeFileHandle job,
        JobObjectInfoClass informationClass,
        ref JobObjectExtendedLimitInformation information,
        uint informationLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);
}
