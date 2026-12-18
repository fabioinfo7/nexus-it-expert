using Nexus.DesktopAgent.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class ScheduledTaskScannerTests
{
    [Fact]
    public void Collect_ReturnsBoundedSortedTaskPaths()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var tasks = new ScheduledTaskScanner().Collect();

        Assert.NotNull(tasks);
        Assert.True(tasks.Count <= 2000);
        Assert.Equal(
            tasks.Select(x => x.TaskPath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase),
            tasks.Select(x => x.TaskPath));
        Assert.All(tasks, task => Assert.StartsWith("\\", task.TaskPath));
    }
}
