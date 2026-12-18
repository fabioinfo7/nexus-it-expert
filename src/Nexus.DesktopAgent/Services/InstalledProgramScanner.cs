using Microsoft.Win32;
using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

/// <summary>
/// Enumerates conventional Windows uninstall registry entries without invoking uninstall commands.
/// Hidden system components and entries without a display name are excluded.
/// </summary>
public sealed class InstalledProgramScanner
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public IReadOnlyList<InstalledProgramInfo> Collect()
    {
        var results = new Dictionary<string, InstalledProgramInfo>(StringComparer.OrdinalIgnoreCase);
        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry64, "Todos os usuários", results);
        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry32, "Todos os usuários (32 bits)", results);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry64, "Usuário atual", results);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry32, "Usuário atual (32 bits)", results);

        return results.Values
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Version, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void ReadHive(
        RegistryHive hive,
        RegistryView view,
        string scope,
        IDictionary<string, InstalledProgramInfo> results)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstallKey = baseKey.OpenSubKey(UninstallPath, writable: false);
            if (uninstallKey is null)
                return;

            foreach (var subKeyName in uninstallKey.GetSubKeyNames())
            {
                try
                {
                    using var entry = uninstallKey.OpenSubKey(subKeyName, writable: false);
                    if (entry is null || Convert.ToInt32(entry.GetValue("SystemComponent", 0)) == 1)
                        continue;

                    var name = entry.GetValue("DisplayName") as string;
                    if (string.IsNullOrWhiteSpace(name))
                        continue;

                    var registryPath = $@"{hive}\{UninstallPath}\{subKeyName}";
                    var identity = $"{registryPath}|{name}|{entry.GetValue("DisplayVersion")}";
                    results.TryAdd(identity, new InstalledProgramInfo(
                        name.Trim(),
                        entry.GetValue("DisplayVersion") as string,
                        entry.GetValue("Publisher") as string,
                        entry.GetValue("InstallDate") as string,
                        entry.GetValue("InstallLocation") as string,
                        scope,
                        registryPath));
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or FormatException or OverflowException)
                {
                    // Uma entrada malformada ou inacessível não interrompe as demais.
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // A ausência de acesso a uma visão do Registro não interrompe as outras.
        }
    }
}
