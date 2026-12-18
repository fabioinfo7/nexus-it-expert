namespace Nexus.DesktopAgent.Models;

public sealed record InventoryReport(
    string Product,
    string Version,
    DateTimeOffset CollectedAt,
    ComputerInfo Computer,
    OperatingSystemInfo OperatingSystem,
    IReadOnlyList<DiskInfo> Disks,
    IReadOnlyList<NetworkAdapterInfo> NetworkAdapters,
    IReadOnlyList<ProcessInfo> Processes,
    IReadOnlyList<ServiceInfo> Services,
    IReadOnlyList<StartupEntryInfo> StartupEntries,
    IReadOnlyList<InstalledProgramInfo> InstalledPrograms,
    IReadOnlyList<DriverInfo> Drivers,
    IReadOnlyList<WindowsUpdateInfo> InstalledUpdates,
    IReadOnlyList<ScheduledTaskInfo> ScheduledTasks,
    IReadOnlyList<EventLogRecordInfo> RecentEvents,
    IReadOnlyList<DiagnosticFinding> Findings);

public sealed record ComputerInfo(
    string Name,
    string UserName,
    string MachineArchitecture,
    int LogicalProcessors,
    long UptimeSeconds,
    string? CpuName,
    ulong? TotalPhysicalMemoryBytes);

public sealed record OperatingSystemInfo(
    string Caption,
    string Version,
    string Architecture,
    string FrameworkDescription);

public sealed record DiskInfo(
    string Name,
    string Format,
    long TotalBytes,
    long AvailableBytes,
    double? FreePercentage);

public sealed record NetworkAdapterInfo(
    string Name,
    string Description,
    string Status,
    string[] Addresses);

public sealed record ProcessInfo(
    int Id,
    string Name,
    long WorkingSetBytes);

public sealed record ServiceInfo(
    string Name,
    string? DisplayName,
    string? ImagePath,
    string? Account,
    string StartupType,
    string RuntimeStatus,
    string RegistryKeyPath);

public sealed record StartupEntryInfo(
    string Name,
    string Command,
    string Scope,
    string RegistryKeyPath);

public sealed record InstalledProgramInfo(
    string Name,
    string? Version,
    string? Publisher,
    string? InstallDate,
    string? InstallLocation,
    string Scope,
    string RegistryKeyPath);

public sealed record DriverInfo(
    string DeviceName,
    string? Manufacturer,
    string? DriverVersion,
    string? DriverDate,
    string? InfName,
    bool? IsSigned,
    string? DeviceId);

public sealed record WindowsUpdateInfo(
    string HotFixId,
    string? Description,
    string? InstalledOn,
    string? InstalledBy,
    string? Caption);

public sealed record ScheduledTaskInfo(
    string TaskPath,
    string? TaskId,
    bool DefinitionFilePresent);

public sealed record EventLogRecordInfo(
    string LogName,
    DateTimeOffset TimeGenerated,
    string EntryType,
    long EventId,
    string Source,
    string Message);

public sealed record DiagnosticFinding(
    string Code,
    string Severity,
    string Title,
    string Details,
    string Recommendation,
    IReadOnlyList<string>? Evidence = null,
    string Confidence = "Medium");
