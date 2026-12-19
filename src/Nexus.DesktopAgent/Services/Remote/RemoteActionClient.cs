using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Nexus.DesktopAgent.Services.Remote;

/// <summary>Executes only allow-listed remote service/process actions over WinRM Negotiate.</summary>
public static class RemoteActionClient
{
    public static async Task<string> ExecuteAsync(
        string target, string operation, string identifier,
        RemoteConnectionCredential? credential = null, CancellationToken cancellationToken = default)
    {
        var host = RemoteEndpointProbe.NormalizeAndValidateTarget(target);
        if (operation is not ("start_service" or "stop_service" or "restart_service" or "kill_process"))
            throw new ArgumentException("Operação remota não permitida.", nameof(operation));

        if (operation == "kill_process")
        {
            if (!int.TryParse(identifier, out var pid) || pid <= 0)
                throw new ArgumentException("PID inválido.", nameof(identifier));
            identifier = pid.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (!Regex.IsMatch(identifier ?? "", @"^[A-Za-z0-9_.-]{1,256}$", RegexOptions.CultureInvariant))
            throw new ArgumentException("Nome de serviço inválido.", nameof(identifier));

        var action = operation switch
        {
            "start_service" => "Start-Service -Name $item -ErrorAction Stop",
            "stop_service" => "Stop-Service -Name $item -Force -ErrorAction Stop",
            "restart_service" => "Restart-Service -Name $item -Force -ErrorAction Stop",
            _ => "Stop-Process -Id ([int]$item) -Force -ErrorAction Stop"
        };
        var script = """
            $ErrorActionPreference = 'Stop'
            $target = '__TARGET__'
            $operation = '__OPERATION__'
            $item = '__IDENTIFIER__'
            $credential = $null
            try {
                if (__USE_CREDENTIAL__) {
                    $u = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::In.ReadLine()))
                    $p = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::In.ReadLine()))
                    $s = ConvertTo-SecureString $p -AsPlainText -Force
                    $credential = [PSCredential]::new($u, $s)
                    $p = $null; $u = $null
                }
                $invoke = @{
                    ComputerName = $target
                    Authentication = 'Negotiate'
                    ArgumentList = @($item)
                    ErrorAction = 'Stop'
                    ScriptBlock = {
                        param($item)
                        __ACTION__
                        [pscustomobject]@{ ComputerName = $env:COMPUTERNAME; Operation = '__OPERATION__'; Identifier = $item; Result = 'Success' } | ConvertTo-Json -Compress
                    }
                }
                if ($credential) { $invoke.Credential = $credential }
                Invoke-Command @invoke
            } catch {
                [Console]::Error.WriteLine('AURIX_REMOTE_ACTION: ' + $_.Exception.Message)
                exit 23
            } finally {
                if ($credential -and $credential.Password) { $credential.Password.Dispose() }
                $credential = $null
            }
            """
            .Replace("__TARGET__", host, StringComparison.Ordinal)
            .Replace("__OPERATION__", operation, StringComparison.Ordinal)
            .Replace("__IDENTIFIER__", identifier, StringComparison.Ordinal)
            .Replace("__ACTION__", action, StringComparison.Ordinal)
            .Replace("__USE_CREDENTIAL__", credential is null ? "$false" : "$true", StringComparison.Ordinal);

        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershell)) throw new InvalidOperationException("Windows PowerShell 5.1 não foi encontrado.");
        var directory = Path.Combine(Path.GetTempPath(), "AURIX", "RemoteActions");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"aurix-action-{Guid.NewGuid():N}.ps1");
        await File.WriteAllTextAsync(path, script, new UTF8Encoding(true), cancellationToken);
        var startInfo = new ProcessStartInfo { FileName = powershell, WorkingDirectory = Path.GetDirectoryName(powershell)!,
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            RedirectStandardInput = credential is not null, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        startInfo.ArgumentList.Add("-NoLogo"); startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive"); startInfo.ArgumentList.Add("-File"); startInfo.ArgumentList.Add(path);
        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start()) throw new InvalidOperationException("Não foi possível iniciar o PowerShell.");
            if (credential is not null) { credential.WriteTo(process.StandardInput); process.StandardInput.Close(); }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(90));
            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var output = await outputTask; var error = await errorTask;
            if (process.ExitCode != 0)
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "A operação remota foi recusada." : error.Trim());
            return output.Trim();
        }
        catch { try { if (!process.HasExited) process.Kill(true); } catch { } throw; }
        finally { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    }
}
