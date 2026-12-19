using Nexus.DesktopAgent.Services.Remote;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RemoteEndpointProbeTests
{
    [Theory]
    [InlineData("pc-financeiro")]
    [InlineData("pc01.corp.example")]
    [InlineData("192.0.2.10")]
    [InlineData("2001:db8::10")]
    public void NormalizeAndValidateTarget_AcceptsHostnamesAndIps(string target)
    {
        Assert.Equal(target, RemoteEndpointProbe.NormalizeAndValidateTarget(target));
    }

    [Theory]
    [InlineData("N06-1VZWQ23-D")]
    [InlineData("PC-FINANCEIRO")]
    [InlineData("pc01.corp.example")]
    [InlineData("pc-01.subdominio.corp.example")]
    public void NormalizeAndValidateTarget_AcceptsSingleLabelNetBiosAndDnsNames(string target)
    {
        Assert.Equal(target, RemoteEndpointProbe.NormalizeAndValidateTarget(target));
    }

    [Theory]
    [InlineData("https://pc01")]
    [InlineData("pc01:5985")]
    [InlineData("pc01/path")]
    [InlineData("user@pc01")]
    [InlineData("-pc01")]
    [InlineData("pc01-")]
    [InlineData("pc..example")]
    public void NormalizeAndValidateTarget_RejectsMalformedComputerNames(string target)
    {
        Assert.Throws<ArgumentException>(() => RemoteEndpointProbe.NormalizeAndValidateTarget(target));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("https://pc01")]
    [InlineData("pc01/path")]
    [InlineData("user@pc01")]
    [InlineData("pc 01")]
    public void NormalizeAndValidateTarget_RejectsUrlsPathsAndCredentials(string target)
    {
        Assert.Throws<ArgumentException>(() => RemoteEndpointProbe.NormalizeAndValidateTarget(target));
    }

    [Fact]
    public void RemoteManagementPorts_CoverWinRmAndWmi()
    {
        Assert.Equal(5986, RemoteEndpointProbe.WinRmHttpsPort);
        Assert.Equal(5985, RemoteEndpointProbe.WinRmHttpPort);
        Assert.Equal(135, RemoteEndpointProbe.RpcEndpointMapperPort);
    }
}
