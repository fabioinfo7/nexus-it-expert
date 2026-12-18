using Nexus.DesktopAgent.Services.Remote;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RemoteSystemDetailsClientTests
{
    [Fact]
    public void BuildReadOnlyScript_UsesWinRmHttpsAndNegotiate()
    {
        var script = RemoteSystemDetailsClient.BuildReadOnlyScript("pc01.example");
        Assert.Contains("New-PSSession -ComputerName $target -UseSSL -Authentication Negotiate", script);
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

    [Fact]
    public void BuildReadOnlyScript_RejectsInvalidTarget()
    {
        Assert.Throws<ArgumentException>(() => RemoteSystemDetailsClient.BuildReadOnlyScript("https://pc01/path"));
    }
}
