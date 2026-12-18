using Nexus.DesktopAgent.Services.Security;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class LocalAgentPipeServerTests
{
    [Fact]
    public void AcceptsOnlyStatusRequest()
    {
        Assert.True(LocalAgentPipeServer.TryParseRequest("""{"command":"status"}""", out var request));
        Assert.Equal("status", request!.Command);
    }

    [Theory]
    [InlineData("""{"command":"execute"}""")]
    [InlineData("""{"command":"status","toolId":"restart_service"}""")]
    [InlineData("""{"command":"status","args":{}}""")]
    [InlineData("""{"command":"status"} trailing""")]
    [InlineData("""[]""")]
    [InlineData("")]
    [InlineData(null)]
    public void RejectsUnknownOrMalformedRequests(string? input)
    {
        Assert.False(LocalAgentPipeServer.TryParseRequest(input, out _));
    }

    [Fact]
    public void RejectsOversizedRequest()
    {
        var input = "{\"command\":\"status\",\"padding\":\"" + new string('x', LocalAgentPipeServer.MaxRequestBytes) + "\"}";
        Assert.False(LocalAgentPipeServer.TryParseRequest(input, out _));
    }
}