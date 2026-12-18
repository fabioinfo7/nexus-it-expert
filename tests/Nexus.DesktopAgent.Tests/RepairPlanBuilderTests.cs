using System.Text.Json;
using Nexus.DesktopAgent.Services.Repairs;
using Nexus.DesktopAgent.Services.Tools;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RepairPlanBuilderTests
{
    private readonly RepairPlanBuilder builder = new();

    [Fact]
    public void RestartServiceCreatesNonExecutablePlan()
    {
        using var args = JsonDocument.Parse("""{"serviceName":"Spooler"}""");
        var plan = builder.Build(new RepairRequest("restart_service", "LOCALHOST", args.RootElement));
        Assert.Equal("DryRunOnly", plan.ExecutionMode);
        Assert.False(plan.IsExecutable);
        Assert.True(plan.RequiresExplicitApproval);
        Assert.Equal(ToolRiskLevel.RequiresApproval, plan.RiskLevel);
        Assert.All(plan.PreflightChecks, check => Assert.Equal("NotRun", check.Status));
        Assert.Contains("Spooler", plan.Title);
    }

    [Fact]
    public void UnknownOperationIsRejected()
    {
        using var args = JsonDocument.Parse("{}");
        Assert.Throws<ArgumentException>(() => builder.Build(new RepairRequest("run_powershell", "LOCALHOST", args.RootElement)));
    }

    [Fact]
    public void UnexpectedArgumentsAreRejected()
    {
        using var args = JsonDocument.Parse("""{"serviceName":"Spooler","command":"whoami"}""");
        Assert.Throws<ArgumentException>(() => builder.Build(new RepairRequest("restart_service", "LOCALHOST", args.RootElement)));
    }

    [Theory]
    [InlineData("Spooler;shutdown")]
    [InlineData("Spooler&whoami")]
    [InlineData("../Spooler")]
    public void UnsafeServiceNamesAreRejected(string name)
    {
        using var args = JsonDocument.Parse(JsonSerializer.Serialize(new { serviceName = name }));
        Assert.Throws<ArgumentException>(() => builder.Build(new RepairRequest("restart_service", "LOCALHOST", args.RootElement)));
    }

    [Fact]
    public void FlushDnsPlanDoesNotClaimPreflightWasRun()
    {
        using var args = JsonDocument.Parse("{}");
        var plan = builder.Build(new RepairRequest("flush_dns_cache", "LOCALHOST", args.RootElement));
        Assert.False(plan.IsExecutable);
        Assert.Equal("DryRunOnly", plan.ExecutionMode);
        Assert.All(plan.PreflightChecks, check => Assert.Equal("NotRun", check.Status));
    }

    [Fact]
    public void MissingTargetIsRejected()
    {
        using var args = JsonDocument.Parse("{}");
        Assert.Throws<ArgumentException>(() => builder.Build(new RepairRequest("flush_dns_cache", " ", args.RootElement)));
    }
}
