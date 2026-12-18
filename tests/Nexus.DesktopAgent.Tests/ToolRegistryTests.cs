using System.Text.Json;
using Nexus.DesktopAgent.Services.Tools;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class ToolRegistryTests
{
    [Fact]
    public async Task UnknownToolIsRejected()
    {
        var registry = new ToolRegistry([]);
        using var doc = JsonDocument.Parse("{}");
        var result = await registry.ExecuteAsync(new ToolRequest("run_powershell", doc.RootElement));
        Assert.False(result.Success);
        Assert.Equal("TOOL_NOT_FOUND", result.ErrorCode);
    }

    [Fact]
    public async Task ExtraArgumentsAreRejectedBeforeExecution()
    {
        var tool = new FakeTool();
        var audit = new InMemoryToolAuditSink();
        var registry = new ToolRegistry([tool], audit);
        using var doc = JsonDocument.Parse("""{"command":"whoami"}""");
        var result = await registry.ExecuteAsync(new ToolRequest(tool.Definition.Id, doc.RootElement));
        Assert.False(result.Success);
        Assert.Equal("INVALID_ARGUMENTS", result.ErrorCode);
        Assert.Equal(0, tool.ExecutionCount);
        Assert.Single(audit.Entries);
    }

    [Fact]
    public async Task AuditDoesNotStoreArguments()
    {
        var tool = new FakeTool();
        var audit = new InMemoryToolAuditSink();
        var registry = new ToolRegistry([tool], audit);
        using var doc = JsonDocument.Parse("""{"value":"sensitive-user-text"}""");
        var result = await registry.ExecuteAsync(new ToolRequest(tool.Definition.Id, doc.RootElement));
        Assert.True(result.Success);
        Assert.DoesNotContain("sensitive-user-text", JsonSerializer.Serialize(audit.Entries));
    }

    [Fact]
    public async Task TimeoutIsReported()
    {
        var tool = new FakeTool(TimeSpan.FromSeconds(2), 1);
        var registry = new ToolRegistry([tool]);
        using var doc = JsonDocument.Parse("""{"value":"test"}""");
        var result = await registry.ExecuteAsync(new ToolRequest(tool.Definition.Id, doc.RootElement));
        Assert.False(result.Success);
        Assert.Equal("TIMEOUT", result.ErrorCode);
    }

    [Fact]
    public async Task CallerCancellationIsReported()
    {
        var tool = new FakeTool(TimeSpan.FromSeconds(2), 10);
        var registry = new ToolRegistry([tool]);
        using var doc = JsonDocument.Parse("""{"value":"test"}""");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var result = await registry.ExecuteAsync(new ToolRequest(tool.Definition.Id, doc.RootElement), cts.Token);
        Assert.False(result.Success);
        Assert.Equal("CANCELLED", result.ErrorCode);
    }

    [Fact]
    public async Task RequiresApprovalToolIsBlockedAndAudited()
    {
        var tool = new FakeTool(risk: ToolRiskLevel.RequiresApproval);
        var audit = new InMemoryToolAuditSink();
        var registry = new ToolRegistry([tool], audit);
        using var doc = JsonDocument.Parse("""{"value":"safe"}""");
        var result = await registry.ExecuteAsync(new ToolRequest(tool.Definition.Id, doc.RootElement));

        Assert.False(result.Success);
        Assert.Equal("APPROVAL_GATE_NOT_IMPLEMENTED", result.ErrorCode);
        Assert.Equal(0, tool.ExecutionCount);
        Assert.Single(audit.Entries);
    }

    [Fact]
    public void DuplicateIdsAreRejected() =>
        Assert.Throws<ArgumentException>(() => new ToolRegistry([new FakeTool(), new FakeTool()]));

    private sealed class FakeTool(TimeSpan? delay = null, int timeout = 5, ToolRiskLevel risk = ToolRiskLevel.ReadOnly) : NexusToolBase
    {
        public int ExecutionCount { get; private set; }
        public override ToolDefinition Definition { get; } =
            new("test_tool", "Teste", "Ferramenta de teste", risk, timeout);

        public override void ValidateArguments(JsonElement args)
        {
            RequireObjectWithOnly(args, "value");
            _ = RequiredString(args, "value", 100);
        }

        public override async Task<ToolResult> ExecuteAsync(JsonElement args, CancellationToken cancellationToken)
        {
            ExecutionCount++;
            if (delay is not null)
                await Task.Delay(delay.Value, cancellationToken);
            return new(true, Definition.Id, "OK");
        }
    }
}
