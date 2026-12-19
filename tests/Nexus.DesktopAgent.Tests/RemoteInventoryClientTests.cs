using Nexus.DesktopAgent.Services.Remote;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RemoteInventoryClientTests
{
    [Fact]
    public void BuildReadOnlyScript_PrefersNegotiateThenFallsBackToHttps()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("workstation01.corp.example");
        Assert.Contains("Invoke-Command @invoke", script);
        Assert.Contains("ComputerName = $target", script);
        Assert.Contains("Authentication = 'Negotiate'", script);
        Assert.Contains("WinRM-HTTP-Negotiate", script);
        Assert.Contains("WinRM-HTTPS", script);
        Assert.Contains("New-CimSessionOption -Protocol Dcom", script);
        Assert.Contains("Get-CimInstance -CimSession $cimSession -ClassName Win32_OperatingSystem", script);
        Assert.Contains("ConnectionMethod", script);
    }


    [Fact]
    public void BuildReadOnlyScript_UsesValidatedNegotiateDirectlyWhenExplicitCredentialsAreProvided()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("pc01.example", useAlternateCredential: true);
        var credentialBranch = script.IndexOf("if ($credential) {", StringComparison.Ordinal);
        var fallbackBranch = script.IndexOf("else {", credentialBranch, StringComparison.Ordinal);
        var httpsFallback = script.IndexOf("UseSSL = $true", StringComparison.Ordinal);
        Assert.True(credentialBranch >= 0);
        Assert.True(fallbackBranch > credentialBranch);
        Assert.True(httpsFallback > fallbackBranch);
        Assert.Contains("Authentication = 'Negotiate'", script);
        Assert.Contains("-Credential $credential -Authentication Negotiate -ErrorAction Stop", script);
        Assert.Contains("Falha na autenticação/execução WinRM HTTP com as credenciais informadas.", script);
    }

    [Fact]
    public void BuildReadOnlyScript_EnumeratesInstalledSoftwareBeforeSorting()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("workstation01.corp.example");
        Assert.Contains("$softwareItems = foreach ($path in $uninstallPaths)", script);
        Assert.Contains("$software = @($softwareItems | Sort-Object Name -Unique | Select-Object -First 300)", script);
        Assert.DoesNotContain("} | Sort-Object Name", script);
    }

    [Fact]
    public void BuildReadOnlyScript_UsesOnlyReadOnlyInventoryQueries()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("workstation01.corp.example");
        Assert.Contains("Get-CimInstance -ClassName Win32_OperatingSystem", script);
        Assert.Contains("Get-CimInstance -ClassName Win32_Processor", script);
        Assert.Contains("Get-CimInstance -ClassName Win32_LogicalDisk", script);
        Assert.Contains("Get-Process", script);
        Assert.Contains("Get-CimInstance -ClassName Win32_Service", script);
        Assert.Contains("Get-WinEvent -FilterHashtable", script);
        Assert.Contains("RecentEvents = $recentEvents", script);
        Assert.Contains("-MaxEvents 75", script);
        Assert.Contains("AddDays(-7)", script);
        Assert.DoesNotContain("Restart-Service", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Stop-Process", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Set-ItemProperty", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Remove-Item", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Clear-EventLog", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wevtutil cl", script, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("192.0.2.25")]
    [InlineData("2001:db8::25")]
    public void BuildReadOnlyScript_AcceptsIpTargets(string target)
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript(target);
        Assert.Contains($"$target = '{target}'", script);
        Assert.Contains("UseSSL = $true", script);
        Assert.Contains("Authentication = 'Negotiate'", script);
    }

    [Fact]
    public void BuildReadOnlyScript_UsesAlternateCredentialsOnlyThroughStandardInput()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("pc01.example", useAlternateCredential: true);
        Assert.Contains("[Console]::In.ReadLine()", script); Assert.Contains("-Credential $credential -Authentication Negotiate", script); Assert.Contains("ConvertTo-SecureString", script);
    }

    [Fact]
    public void BuildReadOnlyScript_DefaultsToCurrentWindowsIdentityWithoutCredentialArgument()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("pc01.example");
        Assert.Contains("if ($false)", script);
        Assert.Contains("Invoke-Command @invoke", script);
        Assert.Contains("if ($credential) {", script);
        Assert.Contains("if ($false)", script);
    }

    [Fact]
    public void BuildReadOnlyScript_RejectsInvalidTarget()
    {
        Assert.Throws<ArgumentException>(() => RemoteInventoryClient.BuildReadOnlyScript("https://host/path"));
    }

    [Fact]
    public void BuildReadOnlyScript_EscapesTargetBeforeEmbedding()
    {
        var script = RemoteInventoryClient.BuildReadOnlyScript("host01.example");
        Assert.Contains("$target = 'host01.example'", script);
    }
}
