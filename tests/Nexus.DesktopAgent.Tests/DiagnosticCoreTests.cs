using Nexus.DesktopAgent.Models;
using Nexus.DesktopAgent.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class DiagnosticCoreTests
{
    private readonly DiagnosticCore _core = new();

    [Fact]
    public void Analyze_DetectsRepeatedErrorsWithEvidenceAndConfidence()
    {
        var events = Enumerable.Range(0, 3)
            .Select(i => new EventLogRecordInfo(
                "System", DateTimeOffset.Now.AddMinutes(-i), "Error", 1001, "ExampleSource", $"Failure {i}"))
            .ToArray();

        var findings = _core.Analyze([], [], [], events);

        var finding = Assert.Single(findings);
        Assert.Equal("EVENT-REPEATED-ERROR", finding.Code);
        Assert.Equal("Warning", finding.Severity);
        Assert.Equal("Medium", finding.Confidence);
        Assert.Equal(3, finding.Evidence?.Count);
    }

    [Fact]
    public void Analyze_DoesNotFlagSingleEventOrWarningsAsRepeatedErrors()
    {
        var events = new[]
        {
            new EventLogRecordInfo("System", DateTimeOffset.Now, "Error", 10, "Source", "One"),
            new EventLogRecordInfo("System", DateTimeOffset.Now, "Warning", 10, "Source", "Two")
        };

        Assert.Empty(_core.Analyze([], [], [], events));
    }

    [Fact]
    public void Analyze_FlagsUnsignedDriverAsLowConfidenceWarning()
    {
        var driver = new DriverInfo("Device", "Vendor", "1.0", null, "oem1.inf", false, @"PCI\VEN_1234");

        var findings = _core.Analyze([], [], [driver], []);

        var finding = Assert.Single(findings);
        Assert.Equal("DRIVER-UNSIGNED", finding.Code);
        Assert.Equal("Low", finding.Confidence);
    }

    [Fact]
    public void Analyze_FlagsMissingTaskDefinitionWithoutClaimingCorruption()
    {
        var task = new ScheduledTaskInfo(@"\Vendor\Task", "task-id", false);

        var findings = _core.Analyze([], [task], [], []);

        var finding = Assert.Single(findings);
        Assert.Equal("TASK-DEFINITION-FILE-MISSING", finding.Code);
        Assert.Contains("cache pode estar desatualizado", finding.Details);
    }

    [Fact]
    public void Analyze_FlagsMissingExplicitStartupExecutable()
    {
        var entry = new StartupEntryInfo(
            "MissingApp",
            @"""C:\NEXUS_TEST_NONEXISTENT\missing.exe"" --silent",
            "Usuário atual",
            @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run");

        var findings = _core.Analyze([entry], [], [], []);

        var finding = Assert.Single(findings);
        Assert.Equal("STARTUP-EXECUTABLE-MISSING", finding.Code);
        Assert.Equal("Medium", finding.Confidence);
    }

    [Fact]
    public void Analyze_IgnoresCommandsWithoutAnUnambiguousAbsoluteExecutable()
    {
        var entry = new StartupEntryInfo(
            "ShellCommand",
            "cmd.exe /c start app",
            "Usuário atual",
            @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run");

        Assert.Empty(_core.Analyze([entry], [], [], []));
    }

    [Fact]
    public void Analyze_CorrelatesRecentServiceControlManagerFailureWithStoppedAutomaticService()
    {
        var service = new ServiceInfo(
            "NexusExampleSvc", "NEXUS Example Service", null, null,
            "Automatic", "Stopped", @"HKLM\SYSTEM\CurrentControlSet\Services\NexusExampleSvc");
        var eventRecord = new EventLogRecordInfo(
            "System", DateTimeOffset.Now.AddMinutes(-10), "Error", 7000,
            "Service Control Manager",
            "The NEXUS Example Service service failed to start due to the following error.");

        var findings = _core.Analyze([], [], [], [eventRecord], [service]);

        var finding = Assert.Single(findings);
        Assert.Equal("SERVICE-START-FAILURE-CORRELATED", finding.Code);
        Assert.Equal("Medium", finding.Confidence);
        Assert.Contains(finding.Evidence!, x => x.Contains("7000"));
    }

    [Fact]
    public void Analyze_DoesNotInferServiceFailureFromStoppedStatusAlone()
    {
        var service = new ServiceInfo(
            "NexusExampleSvc", "NEXUS Example Service", null, null,
            "Automatic", "Stopped", @"HKLM\SYSTEM\CurrentControlSet\Services\NexusExampleSvc");

        Assert.Empty(_core.Analyze([], [], [], [], [service]));
    }

    [Fact]
    public void Analyze_DoesNotCorrelateOldOrUnrelatedServiceEvents()
    {
        var service = new ServiceInfo(
            "NexusExampleSvc", "NEXUS Example Service", null, null,
            "Automatic", "Stopped", @"HKLM\SYSTEM\CurrentControlSet\Services\NexusExampleSvc");
        var oldEvent = new EventLogRecordInfo(
            "System", DateTimeOffset.Now.AddDays(-2), "Error", 7000,
            "Service Control Manager", "NEXUS Example Service failed to start.");
        var unrelatedEvent = new EventLogRecordInfo(
            "System", DateTimeOffset.Now.AddMinutes(-5), "Error", 7000,
            "Service Control Manager", "Another service failed to start.");

        Assert.Empty(_core.Analyze([], [], [], [oldEvent, unrelatedEvent], [service]));
    }
}
