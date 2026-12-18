using Nexus.DesktopAgent.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class WindowsConfigurationScannerTests
{
    [Fact]
    public void CollectServices_ReturnsEntriesInStableNameOrder()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var services = new WindowsConfigurationScanner().CollectServices();

        Assert.NotNull(services);
        Assert.Equal(
            services.Select(x => x.Name).OrderBy(x => x, StringComparer.OrdinalIgnoreCase),
            services.Select(x => x.Name));
        Assert.All(services, service =>
        {
            Assert.False(string.IsNullOrWhiteSpace(service.Name));
            Assert.False(string.IsNullOrWhiteSpace(service.StartupType));
            Assert.False(string.IsNullOrWhiteSpace(service.RuntimeStatus));
        });
    }

    [Fact]
    public void CollectStartupEntries_ReturnsOnlyDescriptiveData()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var entries = new WindowsConfigurationScanner().CollectStartupEntries();

        Assert.NotNull(entries);
        Assert.All(entries, entry =>
        {
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.Command));
            Assert.False(string.IsNullOrWhiteSpace(entry.Scope));
        });
    }

    [Fact]
    public void CollectRecentWarningsAndErrors_ReturnsBoundedRecentSample()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var events = new WindowsEventLogScanner().CollectRecentWarningsAndErrors();

        Assert.NotNull(events);
        Assert.True(events.Count <= 150);
        Assert.All(events, item =>
        {
            Assert.Contains(item.LogName, new[] { "System", "Application" });
            Assert.Contains(item.EntryType, new[] { "Warning", "Error" });
            Assert.True(item.TimeGenerated <= DateTimeOffset.Now.AddMinutes(1));
        });
    }
}
