using Nexus.DesktopAgent.Services.Remote;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RemoteSystemDetailsClientTests
{
    [Fact]
    public void BuildReadOnlyScript_PrefersWinRmNegotiateAndFallsBackToHttps()
    {
        var script = RemoteSystemDetailsClient.BuildReadOnlyScript("pc01.example");
        Assert.Contains("Invoke-Command @invoke", script);
        Assert.Contains("ComputerName = $target", script);
        Assert.Contains("Authentication = 'Negotiate'", script);
        Assert.Contains("WinRM-HTTP-Negotiate", script);
        Assert.Contains("WinRM-HTTPS", script);
        Assert.Contains("New-CimSessionOption -Protocol Dcom", script);
        Assert.Contains("Get-CimInstance -CimSession $cimSession -ClassName Win32_Service", script);
        Assert.Contains("ConnectionMethod", script);
    }

    [Fact]
    public void BuildReadOnlyScript_CollectsAllServicesAndCapsProcesses()
    {
        var script = RemoteSystemDetailsClient.BuildReadOnlyScript("pc01.example");
        Assert.Contains("Get-CimInstance -ClassName Win32_Service", script);
        Assert.Contains("Get-Process", script);
        Assert.Contains("-First 500", script);
        Assert.Contains("StartMode", script);
        Assert.Contains("WorkingSet64", script);
    }

    [Fact]
    public void BuildReadOnlyScript_ContainsNoMutationCommands()
    {
        var script = RemoteSystemDetailsClient.BuildReadOnlyScript("pc01.example");
        Assert.DoesNotContain("Restart-Service", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stop-Process", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Set-Service", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Remove-Item", script, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("192.0.2.25")]
    [InlineData("2001:db8::25")]
    public void BuildReadOnlyScript_AcceptsIpTargets(string target)
    {
        var script = RemoteSystemDetailsClient.BuildReadOnlyScript(target);
        Assert.Contains($"$target = '{target}'", script);
        Assert.Contains("UseSSL = $true", script);
        Assert.Contains("Authentication = 'Negotiate'", script);
    }

    [Fact]
    public void BuildReadOnlyScript_UsesAlternateCredentialsOnlyThroughStandardInput()
    {
        var script = RemoteSystemDetailsClient.BuildReadOnlyScript("pc01.example", useAlternateCredential: true);
        Assert.Contains("[Console]::In.ReadLine()", script); Assert.Contains("-Credential $credential -Authentication Negotiate -ErrorAction Stop", script); Assert.Contains("ConvertTo-SecureString", script);
    }

    [Fact]
    public void BuildReadOnlyScript_RejectsInvalidTarget()
    {
        Assert.Throws<ArgumentException>(() => RemoteSystemDetailsClient.BuildReadOnlyScript("https://pc01/path"));
    }
}
