using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Nexus.DesktopAgent.Services.Remote;

public sealed record RemoteInventoryResult(
    string Target,
    DateTimeOffset CollectedAt,
    JsonElement Inventory);

/// <summary>
/// Collects a constrained, read-only inventory through WinRM HTTPS/HTTP or WMI/DCOM.
/// Optional credentials are short-lived and are never persisted.
/// </summary>
public static class RemoteInventoryClient
{
    private const int MaxOutputCharacters = 2_000_000;
    private const int DefaultTimeoutSeconds = 180;

    public static async Task<RemoteInventoryResult> CollectAsync(
        string target,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default,
        RemoteConnectionCredential? credential = null)
    {
        var host = RemoteEndpointProbe.NormalizeAndValidateTarget(target);
        var executable = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(executable))
            throw new InvalidOperationException("Windows PowerShell 5.1 não foi encontrado neste computador.");

        // A long -EncodedCommand can exceed Windows' 32,767-character process command-line limit.
        // Execute a temporary script file and keep the process command line short and safely quoted.
        var script = BuildReadOnlyScript(host, credential is not null);
        var scriptDirectory = Path.Combine(Path.GetTempPath(), "AURIX", "RemoteInventory");
        Directory.CreateDirectory(scriptDirectory);
        var scriptPath = Path.Combine(scriptDirectory, $"aurix-remote-{Guid.NewGuid():N}.ps1");
        await File.WriteAllTextAsync(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken);
        var start = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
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
        deadline.CancelAfter(timeout ?? TimeSpan.FromSeconds(DefaultTimeoutSeconds));

        try
        {
            if (!process.Start())
                throw new InvalidOperationException("Não foi possível iniciar o Windows PowerShell.");
            if (credential is not null) credential.WriteTo(process.StandardInput);
            if (start.RedirectStandardInput) process.StandardInput.Close();

            var stdoutTask = ReadBoundedAsync(process.StandardOutput, MaxOutputCharacters, deadline.Token);
            var stderrTask = ReadBoundedAsync(process.StandardError, 16_000, deadline.Token);
            await process.WaitForExitAsync(deadline.Token);

            var stdout = await stdoutTask;
            var stderr = await stderrTask;

            if (process.ExitCode != 0)
            {
                var detail = string.IsNullOrWhiteSpace(stderr) ? "A sessão remota foi recusada ou falhou." : Truncate(stderr.Trim(), 1200);
                throw new InvalidOperationException($"Falha no inventário remoto (código {process.ExitCode}): {detail}");
            }

            if (string.IsNullOrWhiteSpace(stdout))
                throw new InvalidOperationException("O computador remoto não retornou dados de inventário.");

            using var document = JsonDocument.Parse(stdout);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("O computador remoto retornou um formato de inventário inesperado.");

            return new RemoteInventoryResult(host, DateTimeOffset.Now, document.RootElement.Clone());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw new TimeoutException($"O inventário remoto excedeu {timeout ?? TimeSpan.FromSeconds(DefaultTimeoutSeconds)}.");
        }
        catch
        {
            TryKill(process);
            throw;
        }
        finally
        {
            try { if (File.Exists(scriptPath)) File.Delete(scriptPath); }
            catch { /* Best-effort cleanup of the short-lived query script. */ }
        }
    }

    public static string BuildReadOnlyScript(string host, bool useAlternateCredential = false)
    {
        const string winRmQuery = """
            $os = Get-CimInstance -ClassName Win32_OperatingSystem -ErrorAction Stop
            $computer = Get-CimInstance -ClassName Win32_ComputerSystem -ErrorAction Stop
            $processors = @(Get-CimInstance -ClassName Win32_Processor -ErrorAction Stop | Select-Object Name, NumberOfCores, NumberOfLogicalProcessors)
            $disks = @(Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DriveType=3" -ErrorAction Stop | Select-Object DeviceID, VolumeName, Size, FreeSpace)
            $network = @(Get-CimInstance -ClassName Win32_NetworkAdapterConfiguration -Filter "IPEnabled=True" -ErrorAction Stop | Select-Object Description, MACAddress, IPAddress, IPSubnet, DefaultIPGateway, DNSServerSearchOrder)
            $services = @(Get-CimInstance -ClassName Win32_Service -ErrorAction Stop | Where-Object { $_.StartMode -eq 'Auto' -or $_.State -ne 'Running' } | Select-Object -First 150 Name, DisplayName, State, StartMode)
            $processes = @(Get-Process -ErrorAction Stop | Sort-Object WorkingSet64 -Descending | Select-Object -First 50 ProcessName, Id, CPU, WorkingSet64)
            $recentEvents = @(foreach ($logName in @('System', 'Application')) {
                Get-WinEvent -FilterHashtable @{ LogName = $logName; Level = 1,2,3; StartTime = (Get-Date).AddDays(-7) } -MaxEvents 75 -ErrorAction SilentlyContinue |
                    Select-Object @{Name='LogName';Expression={$logName}}, TimeCreated, Id, LevelDisplayName, ProviderName,
                        @{Name='Message';Expression={ if ($_.Message) { $_.Message.Substring(0, [Math]::Min($_.Message.Length, 1800)) } else { '' } }}
            })
            $uninstallPaths = @(
                'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*',
                'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
                'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*'
            )
            $softwareItems = foreach ($path in $uninstallPaths) {
                Get-ItemProperty -Path $path -ErrorAction SilentlyContinue |
                    Where-Object { $_.DisplayName } |
                    Select-Object @{Name='Name';Expression={$_.DisplayName}}, DisplayVersion, Publisher
            }
            $software = @($softwareItems | Sort-Object Name -Unique | Select-Object -First 300)
            [pscustomobject]@{
                ComputerName = $env:COMPUTERNAME
                Domain = $computer.Domain
                PartOfDomain = $computer.PartOfDomain
                Manufacturer = $computer.Manufacturer
                Model = $computer.Model
                UserName = $computer.UserName
                OperatingSystem = [pscustomobject]@{
                    Caption = $os.Caption
                    Version = $os.Version
                    BuildNumber = $os.BuildNumber
                    Architecture = $os.OSArchitecture
                    LastBootUpTime = $os.LastBootUpTime
                }
                TotalPhysicalMemoryBytes = $computer.TotalPhysicalMemory
                Processors = $processors
                LogicalDisks = $disks
                NetworkAdapters = $network
                Services = $services
                Processes = $processes
                RecentEvents = $recentEvents
                InstalledPrograms = $software
            }
            """;

        const string dcomQuery = """
            $os = Get-CimInstance -CimSession $cimSession -ClassName Win32_OperatingSystem -ErrorAction Stop
            $computer = Get-CimInstance -CimSession $cimSession -ClassName Win32_ComputerSystem -ErrorAction Stop
            $processors = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_Processor -ErrorAction Stop | Select-Object Name, NumberOfCores, NumberOfLogicalProcessors)
            $disks = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_LogicalDisk -Filter "DriveType=3" -ErrorAction Stop | Select-Object DeviceID, VolumeName, Size, FreeSpace)
            $network = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_NetworkAdapterConfiguration -Filter "IPEnabled=True" -ErrorAction Stop | Select-Object Description, MACAddress, IPAddress, IPSubnet, DefaultIPGateway, DNSServerSearchOrder)
            $services = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_Service -ErrorAction Stop | Where-Object { $_.StartMode -eq 'Auto' -or $_.State -ne 'Running' } | Select-Object -First 150 Name, DisplayName, State, StartMode)
            $processes = @(Get-CimInstance -CimSession $cimSession -ClassName Win32_Process -ErrorAction Stop |
                Sort-Object WorkingSetSize -Descending | Select-Object -First 50
                    @{Name='ProcessName';Expression={$_.Name}},
                    @{Name='Id';Expression={$_.ProcessId}},
                    @{Name='CPU';Expression={$null}},
                    @{Name='WorkingSet64';Expression={$_.WorkingSetSize}})
            $recentEvents = @()
            try {
                $recentEvents = @(foreach ($logName in @('System', 'Application')) {
                    Get-WinEvent -ComputerName $target -FilterHashtable @{ LogName = $logName; Level = 1,2,3; StartTime = (Get-Date).AddDays(-7) } -MaxEvents 75 -ErrorAction SilentlyContinue |
                        Select-Object @{Name='LogName';Expression={$logName}}, TimeCreated, Id, LevelDisplayName, ProviderName,
                            @{Name='Message';Expression={ if ($_.Message) { $_.Message.Substring(0, [Math]::Min($_.Message.Length, 1800)) } else { '' } }}
                })
            } catch { $recentEvents = @() }
            [pscustomobject]@{
                ComputerName = $computer.Name
                Domain = $computer.Domain
                PartOfDomain = $computer.PartOfDomain
                Manufacturer = $computer.Manufacturer
                Model = $computer.Model
                UserName = $computer.UserName
                OperatingSystem = [pscustomobject]@{
                    Caption = $os.Caption
                    Version = $os.Version
                    BuildNumber = $os.BuildNumber
                    Architecture = $os.OSArchitecture
                    LastBootUpTime = $os.LastBootUpTime
                }
                TotalPhysicalMemoryBytes = $computer.TotalPhysicalMemory
                Processors = $processors
                LogicalDisks = $disks
                NetworkAdapters = $network
                Services = $services
                Processes = $processes
                RecentEvents = $recentEvents
                InstalledPrograms = @()
            }
            """;

        return RemotePowerShellTransport.BuildReadOnlyScript(host, useAlternateCredential, winRmQuery, dcomQuery, 8);
    }

    private static async Task<string> ReadBoundedAsync(
        StreamReader reader,
        int maxCharacters,
        CancellationToken cancellationToken)
    {
        var buffer = new char[8192];
        var output = new StringBuilder(Math.Min(maxCharacters, 32_768));
        while (true)
        {
            var count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (count == 0) break;
            if (output.Length + count > maxCharacters)
                throw new InvalidOperationException($"A saída do PowerShell excedeu o limite de segurança de {maxCharacters:N0} caracteres.");
            output.Append(buffer, 0, count);
        }
        return output.ToString();
    }

    private static string Truncate(string value, int limit) =>
        value.Length <= limit ? value : value[..limit] + "…";

    private static void TryKill(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }
}
