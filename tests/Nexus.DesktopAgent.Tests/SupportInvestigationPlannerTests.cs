using Nexus.DesktopAgent.Services;
using Nexus.DesktopAgent.Services.Support;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class SupportInvestigationPlannerTests
{
    [Fact]
    public void CreatePlan_ProducesNotRunPrechecksAndEvidenceRequests()
    {
        var plan = new SupportInvestigationPlanner().CreatePlan("Meu Outlook não abre.");

        Assert.NotNull(plan);
        Assert.Equal("outlook-wont-start", plan.ProcedureId);
        Assert.Equal("PlanOnly", plan.ExecutionStatus);
        Assert.NotEmpty(plan.ClarifyingQuestions);
        Assert.NotEmpty(plan.EvidenceRequests);
        Assert.All(plan.Prechecks, check => Assert.Equal("NotRun", check.Status));
        Assert.All(plan.Prechecks, check => Assert.True(check.RequiredBeforeAnyRepair));
    }

    [Fact]
    public void CreatePlan_ReturnsNullForUnknownSymptom()
    {
        Assert.Null(new SupportInvestigationPlanner().CreatePlan("Sintoma que não existe no catálogo."));
    }

    [Fact]
    public void CreatePlan_DoesNotClaimChecksWereExecuted()
    {
        var plan = new SupportInvestigationPlanner().CreatePlan("Estou sem internet no Wi-Fi.");

        Assert.NotNull(plan);
        Assert.Contains(plan.SafetyNotes, note => note.Contains("não executa", StringComparison.OrdinalIgnoreCase));
        Assert.All(plan.Prechecks, check => Assert.Equal("NotRun", check.Status));
    }
}

public sealed class SupportEvidenceCollectorTests
{
    [Fact]
    public void Collect_RejectsUnknownProcedureBeforeScanningMachine()
    {
        var collector = new SupportEvidenceCollector(new SystemInventoryService());

        Assert.Throws<ArgumentException>(() => collector.Collect("unknown-procedure"));
    }
}
