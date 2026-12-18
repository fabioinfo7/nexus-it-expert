using System.Text.Json;
using Nexus.DesktopAgent.Services.Tools;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class ToolRegistryApprovalTests
{
    [Fact]
    public async Task RequiresApprovalToolRunsOnlyWithMatchingGrant()
    {
        var gate = new ApprovalGate();
        var tool = new ApprovalTool();
        var registry = new ToolRegistry([tool], approvalGate: gate);
        using var args = JsonDocument.Parse("""{"setting":"enabled"}""");
        var scope = ApprovalScope.Create(tool.Definition.Id, "PC-01", args.RootElement, "session-1", "operator-1");
        var challenge = gate.CreateChallenge(scope);
        var grant = gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode)!;

        var result = await registry.ExecuteAsync(new ToolRequest(
            tool.Definition.Id, args.RootElement, grant.ApprovalId, "PC-01", "session-1", "operator-1"));

        Assert.True(result.Success);
        Assert.Equal(1, tool.ExecutionCount);
    }

    [Fact]
    public async Task RequiresApprovalToolIsDeniedWhenGrantIsMissing()
    {
        var tool = new ApprovalTool();
        var registry = new ToolRegistry([tool]);
        using var args = JsonDocument.Parse("""{"setting":"enabled"}""");

        var result = await registry.ExecuteAsync(new ToolRequest(tool.Definition.Id, args.RootElement));

        Assert.False(result.Success);
        Assert.Equal("APPROVAL_REQUIRED", result.ErrorCode);
        Assert.Equal(0, tool.ExecutionCount);
    }

    [Fact]
    public async Task RequiresApprovalToolIsDeniedWhenGrantTargetsAnotherComputer()
    {
        var gate = new ApprovalGate();
        var tool = new ApprovalTool();
        var registry = new ToolRegistry([tool], approvalGate: gate);
        using var args = JsonDocument.Parse("""{"setting":"enabled"}""");
        var scope = ApprovalScope.Create(tool.Definition.Id, "PC-01", args.RootElement, "session-1", "operator-1");
        var challenge = gate.CreateChallenge(scope);
        var grant = gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode)!;

        var result = await registry.ExecuteAsync(new ToolRequest(
            tool.Definition.Id, args.RootElement, grant.ApprovalId, "PC-02", "session-1", "operator-1"));

        Assert.False(result.Success);
        Assert.Equal("APPROVAL_SCOPE_MISMATCH", result.ErrorCode);
        Assert.Equal(0, tool.ExecutionCount);
    }

    [Fact]
    public async Task RestrictedToolCannotBeApproved()
    {
        var tool = new ApprovalTool(ToolRiskLevel.Restricted);
        var gate = new ApprovalGate();
        var registry = new ToolRegistry([tool], approvalGate: gate);
        using var args = JsonDocument.Parse("""{"setting":"enabled"}""");
        var scope = ApprovalScope.Create(tool.Definition.Id, "PC-01", args.RootElement, "session-1", "operator-1");
        var challenge = gate.CreateChallenge(scope);
        var grant = gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode)!;

        var result = await registry.ExecuteAsync(new ToolRequest(
            tool.Definition.Id, args.RootElement, grant.ApprovalId, "PC-01", "session-1", "operator-1"));

        Assert.False(result.Success);
        Assert.Equal("RESTRICTED_OPERATION", result.ErrorCode);
        Assert.Equal(0, tool.ExecutionCount);
    }

    private sealed class ApprovalTool(ToolRiskLevel risk = ToolRiskLevel.RequiresApproval) : NexusToolBase
    {
        public int ExecutionCount { get; private set; }
        public override ToolDefinition Definition { get; } =
            new("change_setting", "Alterar configuração", "Ferramenta simulada para testes.", risk, 5);

        public override void ValidateArguments(JsonElement arguments) => RequireObjectWithOnly(arguments, "setting");

        public override Task<ToolResult> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
        {
            ExecutionCount++;
            return Task.FromResult(new ToolResult(true, Definition.Id, "Simulado."));
        }
    }
}
