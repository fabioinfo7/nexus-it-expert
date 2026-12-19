using Nexus.DesktopAgent.Services.Support;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class FailureCorrelationAnalyzerTests
{
    [Fact]
    public void Analyze_ProducesCautiousHypothesisForOutlookFailure()
    {
        var result = FailureCorrelationAnalyzer.Analyze([
            Pattern("Falha de Outlook/Office", DateTimeOffset.Parse("2026-12-18T10:00:00Z"), DateTimeOffset.Parse("2026-12-18T10:01:00Z"))
        ]);
        var cause = Assert.Single(result);
        Assert.Equal("OUTLOOK_APP_FAILURE", cause.Code);
        Assert.Equal("Baixa", cause.Priority);
        Assert.Equal("Medium", cause.Confidence);
        Assert.Contains("suplementos", cause.Recommendation, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Analyze_CorrelatesAppAndServiceOnlyWhenTemporallyClose()
    {
        var close = FailureCorrelationAnalyzer.Analyze([
            Pattern("Falha de aplicativo", DateTimeOffset.Parse("2026-12-18T10:00:00Z"), DateTimeOffset.Parse("2026-12-18T10:01:00Z")),
            Pattern("Falha de serviço do Windows", DateTimeOffset.Parse("2026-12-18T10:12:00Z"), DateTimeOffset.Parse("2026-12-18T10:13:00Z"))
        ]);
        Assert.Contains(close, x => x.Code == "APP_SERVICE_TIME_CORRELATION" && x.Confidence == "Low");
        Assert.Contains("não prova", close.Single(x => x.Code == "APP_SERVICE_TIME_CORRELATION").Explanation,
            StringComparison.OrdinalIgnoreCase);

        var distant = FailureCorrelationAnalyzer.Analyze([
            Pattern("Falha de aplicativo", DateTimeOffset.Parse("2026-12-18T10:00:00Z"), DateTimeOffset.Parse("2026-12-18T10:01:00Z")),
            Pattern("Falha de serviço do Windows", DateTimeOffset.Parse("2026-12-18T11:00:00Z"), DateTimeOffset.Parse("2026-12-18T11:01:00Z"))
        ]);
        Assert.DoesNotContain(distant, x => x.Code == "APP_SERVICE_TIME_CORRELATION");
    }

    [Fact]
    public void Analyze_ReturnsEmptyForNoPatterns()
    {
        Assert.Empty(FailureCorrelationAnalyzer.Analyze([]));
    }

    private static ApplicationFailurePattern Pattern(string category, DateTimeOffset first, DateTimeOffset last) =>
        new(category, "Warning", 2, first, last, [1000, 1001], ["Test Provider"]);
}
