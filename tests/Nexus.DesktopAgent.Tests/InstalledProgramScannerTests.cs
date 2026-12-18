using Nexus.DesktopAgent.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class InstalledProgramScannerTests
{
    [Fact]
    public void Collect_ReturnsStableSortedEntriesWithRequiredFields()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var programs = new InstalledProgramScanner().Collect();

        Assert.NotNull(programs);
        Assert.Equal(
            programs.Select(x => x.Name).OrderBy(x => x, StringComparer.OrdinalIgnoreCase),
            programs.Select(x => x.Name));
        Assert.All(programs, program =>
        {
            Assert.False(string.IsNullOrWhiteSpace(program.Name));
            Assert.False(string.IsNullOrWhiteSpace(program.Scope));
            Assert.False(string.IsNullOrWhiteSpace(program.RegistryKeyPath));
        });
    }
}
