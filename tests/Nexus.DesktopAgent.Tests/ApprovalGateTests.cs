using System.Text.Json;
using Nexus.DesktopAgent.Services.Tools;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class ApprovalGateTests
{
    [Fact]
    public void ApprovalIsBoundToToolTargetArgumentsSessionAndActor()
    {
        var gate = new ApprovalGate();
        using var args = JsonDocument.Parse("""{"service":"Spooler","startup":"Manual"}""");
        var scope = ApprovalScope.Create("change_service", "PC-01", args.RootElement, "session-1", "operator-1");
        var challenge = gate.CreateChallenge(scope);
        var grant = gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode);

        Assert.NotNull(grant);
        Assert.True(gate.TryConsume(grant!.ApprovalId, scope, out var error));
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void ApprovalCannotBeReused()
    {
        var (gate, scope, grant) = CreateApprovedGrant();
        Assert.True(gate.TryConsume(grant.ApprovalId, scope, out _));
        Assert.False(gate.TryConsume(grant.ApprovalId, scope, out var error));
        Assert.Equal("APPROVAL_INVALID", error);
    }

    [Fact]
    public void ApprovalCannotBeUsedForDifferentTargetOrArguments()
    {
        var (gate, scope, grant) = CreateApprovedGrant();
        using var changed = JsonDocument.Parse("""{"service":"Spooler","startup":"Disabled"}""");
        var changedScope = ApprovalScope.Create(scope.ToolId, "PC-02", changed.RootElement, scope.SessionId, scope.ActorId);

        Assert.False(gate.TryConsume(grant.ApprovalId, changedScope, out var error));
        Assert.Equal("APPROVAL_SCOPE_MISMATCH", error);
        Assert.False(gate.TryConsume(grant.ApprovalId, scope, out _));
    }

    [Fact]
    public void WrongConfirmationCodeDoesNotIssueGrant()
    {
        var gate = new ApprovalGate();
        using var args = JsonDocument.Parse("{}");
        var challenge = gate.CreateChallenge(ApprovalScope.Create("tool", "PC", args.RootElement, "session", "actor"));

        Assert.Null(gate.Approve(challenge.ChallengeId, "000000"));
    }

    [Fact]
    public void ChallengeAllowsOnlyThreeConfirmationAttempts()
    {
        var gate = new ApprovalGate();
        using var args = JsonDocument.Parse("{}");
        var challenge = gate.CreateChallenge(ApprovalScope.Create("tool", "PC", args.RootElement, "session", "actor"));

        Assert.Null(gate.Approve(challenge.ChallengeId, "000000"));
        Assert.Null(gate.Approve(challenge.ChallengeId, "000000"));
        Assert.Null(gate.Approve(challenge.ChallengeId, "000000"));
        Assert.Null(gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode));
    }

    [Fact]
    public void ApprovalValidityCannotExceedTenMinutes()
    {
        var gate = new ApprovalGate();
        using var args = JsonDocument.Parse("{}");
        var challenge = gate.CreateChallenge(ApprovalScope.Create("tool", "PC", args.RootElement, "session", "actor"));

        Assert.Null(gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode, TimeSpan.FromMinutes(11)));
    }

    private static (ApprovalGate Gate, ApprovalScope Scope, ApprovalGrant Grant) CreateApprovedGrant()
    {
        var gate = new ApprovalGate();
        using var args = JsonDocument.Parse("""{"path":"C:\\temp\\sample.txt"}""");
        var scope = ApprovalScope.Create("delete_file", "PC-01", args.RootElement, "session-A", "operator-A");
        var challenge = gate.CreateChallenge(scope);
        var grant = gate.Approve(challenge.ChallengeId, challenge.ConfirmationCode)!;
        return (gate, scope, grant);
    }
}
