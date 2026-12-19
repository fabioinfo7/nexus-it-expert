using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Nexus.DesktopAgent.Services.Remote;

public sealed record RemoteSystemDetailsResult(
    string Target,
    DateTimeOffset CollectedAt,
    string ConnectionMethod,
    JsonElement Services,
    JsonElement Processes);

/// <summary>Read-only remote service and process query with WinRM HTTPS, WinRM HTTP and WMI/DCOM fallback.</summary>
public static class RemoteSystemDetailsClient
{
    private const int MaxOutputCharacters = 4_000_000;

    public static async Task<RemoteSystemDetailsResult> CollectAsync(
        string target,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default,
        RemoteConnectionCredential? credential = null)
    {
        var host = RemoteEndpointProbe.NormalizeAndValidateTarget(target);
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershell))
            throw new InvalidOperationException("Windows PowerShell 5.1 não foi encontrado.");

        // A long -EncodedCommand can exceed Windows' 32,767-character process command-line limit.
        // Execute a temporary script file and keep the process command line short and safely quoted.
        var script = BuildReadOnlyScript(host, credential is not null);
        var scriptDirectory = Path.Combine(Path.GetTempPath(), "AURIX", "RemoteInventory");
        Directory.CreateDirectory(scriptDirectory);
        var scriptPath = Path.Combine(scriptDirectory, $"aurix-remote-{Guid.NewGuid():N}.ps1");
        await File.WriteAllTextAsync(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken);
        var start = new ProcessStartInfo
        {
            FileName = powershell,
            WorkingDirectory = Path.GetDirectoryName(powershell)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = credential is not null,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        start.ArgumentList.Add("-NoLogo");
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-File");
        start.ArgumentList.Add(scriptPath);

        using var process = new Process { StartInfo = start };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout ?? TimeSpan.FromSeconds(60));
        try
        {
            if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o PowerShell.");
            if (credential is not null) credential.WriteTo(process.StandardInput);
            if (start.RedirectStandardInput) process.StandardInput.Close();
            var stdoutTask = ReadBoundedAsync(process.StandardOutput, MaxOutputCharacters, deadline.Token);
            var stderrTask = ReadBoundedAsync(process.StandardError, 16_000, deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            var stdout = await stdoutTask;
            var stderr = await stderrTask;
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Falha na consulta remota: " +
                    (string.IsNullOrWhiteSpace(stderr) ? "sessão WinRM recusada ou indisponível." : Truncate(stderr.Trim(), 1200)));
            using var document = JsonDocument.Parse(stdout);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("Services", out var services) || services.ValueKind != JsonValueKind.Array ||
                !root.TryGetProperty("Processes", out var processes) || processes.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("A resposta remota não contém listas válidas de serviços e processos.");
            var method = root.TryGetProperty("ConnectionMethod", out var methodValue) ? methodValue.GetString() ?? "Não identificado" : "Não identificado";
            return new RemoteSystemDetailsResult(host, DateTimeOffset.Now, method, services.Clone(), processes.Clone());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw new TimeoutException("A consulta remota excedeu o limite de tempo configurado.");
        }
        catch { TryKill(process); throw; }
        finally
        {
            try { if (File.Exists(scriptPath)) File.Delete(scriptPath); }
            catch { /* Best-effort cleanup of the short-lived query script. */ }
        }
    }

    public static string BuildReadOnlyScript(string target, bool useAlternateCredential = false)
    {
        const string winRmQuery = """
            $services = @(Get-CimInstance -ClassName Win32_Service -ErrorAction Stop |
                Select-Object Name, DisplayName, State, StartMode, StartName, ProcessId, ExitCode)
            $processes = @(Get-Process -ErrorAction Stop | Sort-Object WorkingSet64 -Descending |
                Select-Object -First 500 ProcessName, Id, CPU, WorkingSet64, Handles, @{Name='ThreadCount';Expression={$_.Threads.Count}})
            [pscustomobject]@{ Services = $services; Processes = $processes }
            """;

        const string dcomQuery = """
            $services = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_Service -ErrorAction Stop |
                Select-Object Name, DisplayName, State, StartMode, StartName, ProcessId, ExitCode)
            $processes = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_Process -ErrorAction Stop |
                Sort-Object WorkingSetSize -Descending | Select-Object -First 500
                    @{Name='ProcessName';Expression={$_.Name}},
                    @{Name='Id';Expression={$_.ProcessId}},
                    @{Name='CPU';Expression={$null}},
                    @{Name='WorkingSet64';Expression={$_.WorkingSetSize}},
                    @{Name='Handles';Expression={$_.HandleCount}},
                    @{Name='ThreadCount';Expression={$_.ThreadCount}})
            [pscustomobject]@{ Services = $services; Processes = $processes }
            """;

        return RemotePowerShellTransport.BuildReadOnlyScript(target, useAlternateCredential, winRmQuery, dcomQuery, 6);
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int limit, CancellationToken token)
    {
        var buffer = new char[8192];
        var output = new StringBuilder(Math.Min(limit, 32_768));
        while (true)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(), token);
            if (count == 0) break;
            if (output.Length + count > limit)
                throw new InvalidOperationException("A resposta remota excedeu o limite de segurança.");
            output.Append(buffer, 0, count);
        }
        return output.ToString();
    }

    private static string Truncate(string value, int limit) => value.Length <= limit ? value : value[..limit] + "…";
    private static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }
}
