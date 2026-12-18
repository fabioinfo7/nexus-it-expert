using Microsoft.Win32;
using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

/// <summary>
/// Enumerates Task Scheduler cache paths from the registry. It does not start, stop, enable,
/// disable, edit, or delete scheduled tasks.
/// </summary>
public sealed class ScheduledTaskScanner
{
    private const string TreePath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree";
    private const int MaximumDepth = 16;
    private const int MaximumTasks = 2000;

    public IReadOnlyList<ScheduledTaskInfo> Collect()
    {
        var results = new List<ScheduledTaskInfo>();
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var tree = baseKey.OpenSubKey(TreePath, writable: false);
            if (tree is null)
                return results;

            Walk(tree, string.Empty, 0, results);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            // Acesso ao cache pode ser restrito; outros inventários continuam normalmente.
        }

        return results
            .OrderBy(x => x.TaskPath, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void Walk(RegistryKey parent, string parentPath, int depth, ICollection<ScheduledTaskInfo> results)
    {
        if (depth > MaximumDepth || results.Count >= MaximumTasks)
            return;

        foreach (var childName in parent.GetSubKeyNames())
        {
            if (results.Count >= MaximumTasks)
                return;

            try
            {
                using var child = parent.OpenSubKey(childName, writable: false);
                if (child is null)
                    continue;

                var taskPath = string.IsNullOrEmpty(parentPath)
                    ? childName
                    : $@"{parentPath}\{childName}";
                var taskId = child.GetValue("Id") as string;

                if (!string.IsNullOrWhiteSpace(taskId))
                {
                    var normalizedPath = taskPath.StartsWith("\\", StringComparison.Ordinal)
                        ? taskPath
                        : $@"\{taskPath}";
                    var taskFilePath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "System32", "Tasks",
                        normalizedPath.TrimStart('\\').Replace('\\', Path.DirectorySeparatorChar));
                    results.Add(new ScheduledTaskInfo(
                        normalizedPath,
                        taskId,
                        File.Exists(taskFilePath)));
                }

                Walk(child, taskPath, depth + 1, results);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                // Ignora apenas o nó inacessível.
            }
        }
    }
}
