using System.Management;
using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

/// <summary>
/// Reads Plug and Play signed-driver metadata and installed hotfix entries through WMI.
/// No driver, update, or device configuration is changed.
/// </summary>
public sealed class WindowsHardwareInventoryScanner
{
    public IReadOnlyList<DriverInfo> CollectDrivers()
    {
        var results = new List<DriverInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceName, Manufacturer, DriverVersion, DriverDate, InfName, IsSigned, DeviceID FROM Win32_PnPSignedDriver");
            using var collection = searcher.Get();
            foreach (ManagementObject item in collection)
            {
                using (item)
                {
                    results.Add(new DriverInfo(
                        ReadString(item, "DeviceName") ?? "(dispositivo sem nome)",
                        ReadString(item, "Manufacturer"),
                        ReadString(item, "DriverVersion"),
                        NormalizeWmiDate(ReadString(item, "DriverDate")),
                        ReadString(item, "InfName"),
                        ReadBoolean(item, "IsSigned"),
                        ReadString(item, "DeviceID")));
                }
            }
        }
        catch (Exception ex) when (IsInventoryAccessException(ex))
        {
            // WMI pode estar desabilitado, indisponível ou negar acesso; os outros scanners continuam.
        }

        return results
            .OrderBy(x => x.DeviceName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.DriverVersion, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public IReadOnlyList<WindowsUpdateInfo> CollectInstalledUpdates()
    {
        var results = new List<WindowsUpdateInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT HotFixID, Description, InstalledOn, InstalledBy, Caption FROM Win32_QuickFixEngineering");
            using var collection = searcher.Get();
            foreach (ManagementObject item in collection)
            {
                using (item)
                {
                    var hotFixId = ReadString(item, "HotFixID");
                    if (string.IsNullOrWhiteSpace(hotFixId))
                        continue;

                    results.Add(new WindowsUpdateInfo(
                        hotFixId,
                        ReadString(item, "Description"),
                        ReadString(item, "InstalledOn"),
                        ReadString(item, "InstalledBy"),
                        ReadString(item, "Caption")));
                }
            }
        }
        catch (Exception ex) when (IsInventoryAccessException(ex))
        {
            // Win32_QuickFixEngineering não representa todos os tipos de atualização do Windows.
        }

        return results
            .OrderByDescending(x => x.InstalledOn, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.HotFixId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string? ReadString(ManagementBaseObject item, string propertyName)
    {
        try
        {
            return item[propertyName]?.ToString();
        }
        catch (ManagementException)
        {
            return null;
        }
    }

    private static bool? ReadBoolean(ManagementBaseObject item, string propertyName)
    {
        try
        {
            var value = item[propertyName];
            return value is null ? null : Convert.ToBoolean(value);
        }
        catch (Exception ex) when (ex is ManagementException or FormatException or InvalidCastException)
        {
            return null;
        }
    }

    private static string? NormalizeWmiDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        try
        {
            return ManagementDateTimeConverter.ToDateTime(value).ToString("yyyy-MM-dd");
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException)
        {
            return value;
        }
    }

    private static bool IsInventoryAccessException(Exception ex) =>
        ex is ManagementException or UnauthorizedAccessException or System.Security.SecurityException
            or System.Runtime.InteropServices.COMException or InvalidOperationException;
}
