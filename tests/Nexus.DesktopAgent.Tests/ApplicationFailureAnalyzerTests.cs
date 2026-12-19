using Nexus.DesktopAgent.Models;
using Nexus.DesktopAgent.Services.Support;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class ApplicationFailureAnalyzerTests
{
    [Fact]
    public void Analyze_GroupsKnownApplicationEventsWithoutReadingMessageBodies()
    {
        var events = new[]
        {
            Event("Application", 1000, "Application Error", "private user path"),
            Event("Application", 1001, "Windows Error Reporting", "private exception"),
            Event("Application", 1026, ".NET Runtime", "sensitive text")
        };
        var pattern = Assert.Single(ApplicationFailureAnalyzer.Analyze(events));
        Assert.Equal("Falha de aplicativo", pattern.Category);
        Assert.Equal(3, pattern.Count);
        Assert.Equal(new long[] { 1000, 1001, 1026 }, pattern.EventIds);
    }

    [Fact]
    public void Analyze_DistinguishesOfficeServiceAndStorageSignals()
    {
        var result = ApplicationFailureAnalyzer.Analyze(new[]
        {
            Event("Application", 1000, "OUTLOOK", ""),
            Event("System", 7031, "Service Control Manager", ""),
            Event("System", 129, "storahci", "")
        });
        Assert.Contains(result, x => x.Category == "Falha de Outlook/Office");
        Assert.Contains(result, x => x.Category == "Falha de serviço do Windows");
        Assert.Contains(result, x => x.Category == "Possível problema de armazenamento" && x.Severity == "High");
    }

    [Fact]
    public void Analyze_IgnoresUnrelatedEventsAndBoundsInput()
    {
        var result = ApplicationFailureAnalyzer.Analyze(new[]
        {
            Event("Application", 4000, "Unrelated Provider", ""),
            Event("System", 7031, "Service Control Manager", "")
        }, maxInputEvents: 1);
        Assert.Empty(result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10001)]
    public void Analyze_RejectsUnsafeInputLimit(int limit) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ApplicationFailureAnalyzer.Analyze(Array.Empty<EventLogRecordInfo>(), limit));

    private static EventLogRecordInfo Event(string log, long id, string source, string message) =>
        new(log, DateTimeOffset.UtcNow, "Error", id, source, message);
}
