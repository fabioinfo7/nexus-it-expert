using Nexus.DesktopAgent.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class WindowsHardwareInventoryScannerTests
{
    [Fact]
    public void CollectDrivers_ReturnsStableSortedEntries()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var drivers = new WindowsHardwareInventoryScanner().CollectDrivers();

        Assert.NotNull(drivers);
        Assert.Equal(
            drivers.Select(x => x.DeviceName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase),
            drivers.Select(x => x.DeviceName));
        Assert.All(drivers, driver => Assert.False(string.IsNullOrWhiteSpace(driver.DeviceName)));
    }

    [Fact]
    public void CollectInstalledUpdates_ReturnsEntriesWithHotFixIds()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var updates = new WindowsHardwareInventoryScanner().CollectInstalledUpdates();

        Assert.NotNull(updates);
        Assert.All(updates, update => Assert.False(string.IsNullOrWhiteSpace(update.HotFixId)));
    }
}
