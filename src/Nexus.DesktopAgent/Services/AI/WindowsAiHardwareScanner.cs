using System.Management;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record AiGpuInfo(string Name, long? DedicatedMemoryBytes, string? DriverVersion);
public sealed record AiHardwareProfile(
    string CpuName,
    int LogicalProcessors,
    long TotalMemoryBytes,
    IReadOnlyList<AiGpuInfo> Gpus,
    string Architecture)
{
    public double TotalMemoryGb => TotalMemoryBytes / 1073741824d;
}

public sealed record AiModelRecommendation(string Model, string Profile, string Reason);

/// <summary>Read-only local hardware detection for sizing local language models.</summary>
public sealed class WindowsAiHardwareScanner
{
    public AiHardwareProfile Collect()
    {
        var cpu = "CPU não identificado";
        var logical = Environment.ProcessorCount;
        var memory = 0L;
        var gpus = new List<AiGpuInfo>();

        if (OperatingSystem.IsWindows())
        {
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfLogicalProcessors FROM Win32_Processor");
                using var results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        cpu = ReadString(item, "Name") ?? cpu;
                        logical = ReadInt(item, "NumberOfLogicalProcessors") ?? logical;
                        break;
                    }
                }
            }
            catch (Exception ex) when (IsWmiException(ex)) { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
                using var results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        memory = ReadLong(item, "TotalPhysicalMemory") ?? 0;
                        break;
                    }
                }
            }
            catch (Exception ex) when (IsWmiException(ex)) { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM, DriverVersion FROM Win32_VideoController");
                using var results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        var name = ReadString(item, "Name");
                        if (string.IsNullOrWhiteSpace(name)) continue;
                        var bytes = ReadLong(item, "AdapterRAM");
                        // Win32_VideoController.AdapterRAM is a 32-bit field and can overflow.
                        if (bytes is <= 0 or > 4294967295L) bytes = null;
                        gpus.Add(new AiGpuInfo(name, bytes, ReadString(item, "DriverVersion")));
                    }
                }
            }
            catch (Exception ex) when (IsWmiException(ex)) { }
        }

        return new AiHardwareProfile(cpu, Math.Max(1, logical), memory, gpus, Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit");
    }

    public static IReadOnlyList<AiModelRecommendation> Recommend(AiHardwareProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var ram = profile.TotalMemoryGb;
        var vram = profile.Gpus.Where(x => x.DedicatedMemoryBytes.HasValue)
            .Select(x => x.DedicatedMemoryBytes!.Value / 1073741824d).DefaultIfEmpty(0).Max();
        var result = new List<AiModelRecommendation>
        {
            new("llama3.2:1b", "Leve", "Modelo compacto; opção inicial para máquinas com pouca memória.")
        };

        if (ram >= 8)
            result.Add(new AiModelRecommendation("qwen2.5:3b", "Equilibrado", "Boa opção inicial para uso geral; desempenho depende da CPU e da memória disponível."));
        if (ram >= 16 && (vram >= 4 || vram == 0))
            result.Add(new AiModelRecommendation("qwen2.5:7b", "Avançado", "Pode funcionar quantizado, com uso de RAM/VRAM e velocidade variáveis; teste antes de definir como padrão."));
        if (ram < 8)
            result[0] = result[0] with { Reason = "Recomendação conservadora: priorize modelos 1B e contexto reduzido." };
        return result;
    }

    private static string? ReadString(ManagementBaseObject item, string name)
    {
        try { return item[name]?.ToString()?.Trim(); }
        catch (ManagementException) { return null; }
    }

    private static long? ReadLong(ManagementBaseObject item, string name)
    {
        try { var value = item[name]; return value is null ? null : Convert.ToInt64(value); }
        catch (Exception ex) when (ex is ManagementException or FormatException or InvalidCastException or OverflowException) { return null; }
    }

    private static int? ReadInt(ManagementBaseObject item, string name)
    {
        try { var value = item[name]; return value is null ? null : Convert.ToInt32(value); }
        catch (Exception ex) when (ex is ManagementException or FormatException or InvalidCastException or OverflowException) { return null; }
    }

    private static bool IsWmiException(Exception ex) => ex is ManagementException or UnauthorizedAccessException
        or System.Security.SecurityException or System.Runtime.InteropServices.COMException or InvalidOperationException;
}
