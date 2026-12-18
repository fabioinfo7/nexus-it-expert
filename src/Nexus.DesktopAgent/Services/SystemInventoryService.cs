using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

public sealed class SystemInventoryService
{
    public InventoryReport Collect()
    {
        var disks = CollectDisks();
        var findings = AnalyzeDisks(disks);
        var configurationScanner = new WindowsConfigurationScanner();
        var eventScanner = new WindowsEventLogScanner();
        var programScanner = new InstalledProgramScanner();
        var hardwareScanner = new WindowsHardwareInventoryScanner();
        var taskScanner = new ScheduledTaskScanner();

        var startupEntries = configurationScanner.CollectStartupEntries();
        var services = configurationScanner.CollectServices();
        var drivers = hardwareScanner.CollectDrivers();
        var updates = hardwareScanner.CollectInstalledUpdates();
        var scheduledTasks = taskScanner.Collect();
        var recentEvents = eventScanner.CollectRecentWarningsAndErrors();
        var diagnosticFindings = new DiagnosticCore().Analyze(
            startupEntries, scheduledTasks, drivers, recentEvents, services);

        return new InventoryReport(
            Product: "NEXUS IT EXPERT",
            Version: "0.4.0-dev",
            CollectedAt: DateTimeOffset.Now,
            Computer: CollectComputerInfo(),
            OperatingSystem: CollectOperatingSystemInfo(),
            Disks: disks,
            NetworkAdapters: CollectNetworkAdapters(),
            Processes: CollectProcesses(),
            Services: services,
            StartupEntries: startupEntries,
            InstalledPrograms: programScanner.Collect(),
            Drivers: drivers,
            InstalledUpdates: updates,
            ScheduledTasks: scheduledTasks,
            RecentEvents: recentEvents,
            Findings: findings.Concat(diagnosticFindings).ToArray());
    }

    private static ComputerInfo CollectComputerInfo()
    {
        var memory = GetMemoryStatus();
        return new ComputerInfo(
            Name: Environment.MachineName,
            UserName: Environment.UserName,
            MachineArchitecture: RuntimeInformation.OSArchitecture.ToString(),
            LogicalProcessors: Environment.ProcessorCount,
            UptimeSeconds: (long)Environment.TickCount64 / 1000,
            CpuName: ReadCpuName(),
            TotalPhysicalMemoryBytes: memory?.TotalPhysicalBytes);
    }

    private static OperatingSystemInfo CollectOperatingSystemInfo()
    {
        var caption = "Windows";
        var version = Environment.OSVersion.Version.ToString();

        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", writable: false);
            var productName = key?.GetValue("ProductName") as string;
            var displayVersion = key?.GetValue("DisplayVersion") as string;
            var build = key?.GetValue("CurrentBuildNumber") as string;

            if (!string.IsNullOrWhiteSpace(productName))
                caption = productName;
            if (!string.IsNullOrWhiteSpace(displayVersion))
                version = $"{displayVersion} (build {build ?? "desconhecido"})";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // Mantém os valores de fallback; inventário não deve falhar por uma chave inacessível.
        }

        return new OperatingSystemInfo(
            caption,
            version,
            RuntimeInformation.OSArchitecture.ToString(),
            RuntimeInformation.FrameworkDescription);
    }

    private static List<DiskInfo> CollectDisks()
    {
        var result = new List<DiskInfo>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;

                var total = drive.TotalSize;
                var available = drive.AvailableFreeSpace;
                result.Add(new DiskInfo(
                    drive.Name,
                    drive.DriveFormat,
                    total,
                    available,
                    total > 0 ? Math.Round(available * 100d / total, 1) : null));
            }
            catch (IOException)
            {
                // Unidade pode ser removível ou desconectada durante a coleta.
            }
            catch (UnauthorizedAccessException)
            {
                // Unidade sem permissão de leitura: ignorada e não tratada como falha global.
            }
        }

        return result;
    }

    private static List<NetworkAdapterInfo> CollectNetworkAdapters()
    {
        var result = new List<NetworkAdapterInfo>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                var addresses = adapter.GetIPProperties().UnicastAddresses
                    .Where(x => x.Address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6)
                    .Select(x => x.Address.ToString())
                    .ToArray();

                result.Add(new NetworkAdapterInfo(
                    adapter.Name,
                    adapter.Description,
                    adapter.OperationalStatus.ToString(),
                    addresses));
            }
            catch (NetworkInformationException)
            {
                result.Add(new NetworkAdapterInfo(adapter.Name, adapter.Description, "Indisponível", []));
            }
        }

        return result;
    }

    private static List<ProcessInfo> CollectProcesses()
    {
        var result = new List<ProcessInfo>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                result.Add(new ProcessInfo(process.Id, process.ProcessName, process.WorkingSet64));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Processo pode terminar ou negar acesso durante a enumeração.
            }
            finally
            {
                process.Dispose();
            }
        }

        return result.OrderByDescending(x => x.WorkingSetBytes).Take(200).ToList();
    }

    private static List<DiagnosticFinding> AnalyzeDisks(IEnumerable<DiskInfo> disks)
    {
        var findings = new List<DiagnosticFinding>();
        foreach (var disk in disks)
        {
            if (disk.FreePercentage is null)
                continue;

            if (disk.FreePercentage < 5)
            {
                findings.Add(new DiagnosticFinding(
                    "DISK-CRITICAL-LOW-SPACE",
                    "Critical",
                    $"Espaço livre muito baixo em {disk.Name}",
                    $"A unidade possui {disk.FreePercentage}% de espaço disponível.",
                    "Revise o uso do armazenamento e faça backup antes de remover qualquer arquivo.",
                    [$"Unidade: {disk.Name}", $"Espaço livre: {disk.FreePercentage}%"],
                    "High"));
            }
            else if (disk.FreePercentage < 15)
            {
                findings.Add(new DiagnosticFinding(
                    "DISK-LOW-SPACE",
                    "Warning",
                    $"Pouco espaço livre em {disk.Name}",
                    $"A unidade possui {disk.FreePercentage}% de espaço disponível.",
                    "Investigue arquivos grandes e considere liberar espaço com segurança.",
                    [$"Unidade: {disk.Name}", $"Espaço livre: {disk.FreePercentage}%"],
                    "High"));
            }
        }

        if (findings.Count == 0)
        {
            findings.Add(new DiagnosticFinding(
                "DISK-SPACE-OK",
                "Info",
                "Nenhum alerta de espaço em disco",
                "As unidades examinadas possuem pelo menos 15% de espaço livre.",
                "Continue monitorando o armazenamento.",
                null,
                "High"));
        }

        return findings;
    }

    private static string? ReadCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", writable: false);
            return key?.GetValue("ProcessorNameString") as string;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return null;
        }
    }

    private static MemoryStatus? GetMemoryStatus()
    {
        try
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            return GlobalMemoryStatusEx(ref status) ? status : null;
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysicalBytes;
        public ulong AvailablePhysicalBytes;
        public ulong TotalPageFileBytes;
        public ulong AvailablePageFileBytes;
        public ulong TotalVirtualBytes;
        public ulong AvailableVirtualBytes;
        public ulong AvailableExtendedVirtualBytes;
    }
}
