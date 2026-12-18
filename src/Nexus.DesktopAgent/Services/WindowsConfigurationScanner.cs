using System.ComponentModel;
using System.ServiceProcess;
using Microsoft.Win32;
using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

/// <summary>
/// Reads service definitions and Run/RunOnce registry entries. It never writes to the registry
/// and does not execute commands found in startup entries.
/// </summary>
public sealed class WindowsConfigurationScanner
{
    private const string ServicesPath = @"SYSTEM\CurrentControlSet\Services";
    private static readonly string[] StartupSubKeys =
    [
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce"
    ];

    public IReadOnlyList<ServiceInfo> CollectServices()
    {
        var runtimeStates = CollectRuntimeServiceStates();
        var results = new List<ServiceInfo>();
        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var services = baseKey.OpenSubKey(ServicesPath, writable: false);
        if (services is null)
            return results;

        foreach (var serviceName in services.GetSubKeyNames())
        {
            try
            {
                using var service = services.OpenSubKey(serviceName, writable: false);
                if (service is null)
                    continue;

                var start = service.GetValue("Start") is int startValue ? startValue : -1;
                results.Add(new ServiceInfo(
                    serviceName,
                    service.GetValue("DisplayName") as string,
                    service.GetValue("ImagePath") as string,
                    service.GetValue("ObjectName") as string,
                    DescribeStartupType(start),
                    runtimeStates.TryGetValue(serviceName, out var state) ? state : "Unknown",
                    $@"HKLM\{ServicesPath}\{serviceName}"));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                // Uma entrada inacessível não deve interromper o inventário inteiro.
            }
        }

        return results.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public IReadOnlyList<StartupEntryInfo> CollectStartupEntries()
    {
        var results = new List<StartupEntryInfo>();
        ReadStartupEntries(RegistryHive.LocalMachine, RegistryView.Registry64, "Todos os usuários", results);
        ReadStartupEntries(RegistryHive.CurrentUser, RegistryView.Default, "Usuário atual", results);
        return results.OrderBy(x => x.Scope, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static Dictionary<string, string> CollectRuntimeServiceStates()
    {
        var states = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var service in ServiceController.GetServices())
            {
                using (service)
                {
                    try
                    {
                        states[service.ServiceName] = service.Status.ToString();
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.ServiceProcess.TimeoutException)
                    {
                        states[service.ServiceName] = "Unknown";
                    }
                }
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or UnauthorizedAccessException)
        {
            // Estado em execução pode ficar Unknown; a leitura das definições continua.
        }

        return states;
    }

    private static void ReadStartupEntries(
        RegistryHive hive,
        RegistryView view,
        string scope,
        ICollection<StartupEntryInfo> results)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            foreach (var subKeyPath in StartupSubKeys)
            {
                using var runKey = baseKey.OpenSubKey(subKeyPath, writable: false);
                if (runKey is null)
                    continue;

                foreach (var valueName in runKey.GetValueNames())
                {
                    try
                    {
                        var command = runKey.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames)?.ToString();
                        if (string.IsNullOrWhiteSpace(command))
                            continue;

                        results.Add(new StartupEntryInfo(
                            valueName,
                            command,
                            scope,
                            $"{hive}\\{subKeyPath}"));
                    }
                    catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
                    {
                        // Ignora apenas o valor inacessível.
                    }
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // Mantém as demais fontes de inventário disponíveis.
        }
    }

    private static string DescribeStartupType(int value) => value switch
    {
        0 => "Boot",
        1 => "System",
        2 => "Automatic",
        3 => "Manual",
        4 => "Disabled",
        _ => "Unknown"
    };
}
