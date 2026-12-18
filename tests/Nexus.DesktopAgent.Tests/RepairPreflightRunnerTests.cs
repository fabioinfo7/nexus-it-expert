using System.Text.Json;
using Nexus.DesktopAgent.Services.Repairs;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RepairPreflightRunnerTests
{
    private readonly RepairPreflightRunner runner = new();

    [Fact]
    public void UnknownOperationIsRejected()
    {
        using var args = JsonDocument.Parse("{}");
        Assert.Throws<ArgumentException>(() =>
            runner.Run(new RepairRequest("execute_command", "LOCALHOST", args.RootElement)));
    }

    [Fact]
    public void InvalidServiceNameIsRejectedBeforeAnySystemQuery()
    {
        using var args = JsonDocument.Parse("""{"serviceName":"Spooler&whoami"}""");
        Assert.Throws<ArgumentException>(() =>
            runner.Run(new RepairRequest("restart_service", "LOCALHOST", args.RootElement)));
    }

    [Fact]
    public void DnsPreflightReturnsTimestampedReadOnlyResults()
    {
        using var args = JsonDocument.Parse("{}");
        var report = runner.Run(new RepairRequest("flush_dns_cache", "LOCALHOST", args.RootElement));
        Assert.False(report.IsExecutable);
        Assert.NotEmpty(report.Checks);
        Assert.All(report.Checks, check =>
        {
            Assert.NotEqual(default, check.CheckedAt);
            Assert.Contains(check.Status, new[] { "Passed", "Failed", "Unknown" });
            Assert.NotEmpty(check.Evidence);
        });
    }

    [Fact]
    public void SystemFilePreflightDoesNotClaimExecution()
    {
        using var args = JsonDocument.Parse("{}");
        var report = runner.Run(new RepairRequest("repair_system_files", "LOCALHOST", args.RootElement));
        Assert.False(report.IsExecutable);
        Assert.Equal(2, report.Checks.Count);
    }
}
