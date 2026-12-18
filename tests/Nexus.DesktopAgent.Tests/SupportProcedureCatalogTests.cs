using Nexus.DesktopAgent.Services.Support;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class SupportProcedureCatalogTests
{
    private readonly SupportProcedureCatalog _catalog = new();

    [Fact]
    public void ListAll_ContainsInitialSupportAreas()
    {
        var procedures = _catalog.ListAll();
        Assert.Equal(7, procedures.Count);
        Assert.Contains(procedures, x => x.Id == "outlook-wont-start");
        Assert.Contains(procedures, x => x.Id == "network-connectivity");
        Assert.Contains(procedures, x => x.Id == "service-start-failure");
    }

    [Fact]
    public void FindMatches_ReturnsOutlookGuideForOutlookSymptom()
    {
        var matches = _catalog.FindMatches("Meu Outlook não inicia e fecha sozinho.");
        Assert.NotEmpty(matches);
        Assert.Equal("outlook-wont-start", matches[0].Procedure.Id);
        Assert.NotEmpty(matches[0].Procedure.ClarifyingQuestions);
        Assert.NotEmpty(matches[0].Procedure.ReadOnlyChecks);
        Assert.NotEmpty(matches[0].Procedure.EvidenceToCollect);
    }

    [Fact]
    public void FindMatches_NormalizesAccentsForNetworkTerms()
    {
        var matches = _catalog.FindMatches("Estou sem conexão de Wi-Fi e internet.");
        Assert.Contains(matches, x => x.Procedure.Id == "network-connectivity");
    }

    [Fact]
    public void FindMatches_DoesNotReturnUnrelatedProcedure()
    {
        var matches = _catalog.FindMatches("Meu Outlook não abre.");
        Assert.DoesNotContain(matches, x => x.Procedure.Id == "dns-resolution");
    }

    [Fact]
    public void FindMatches_ReturnsEmptyForUnknownSymptom()
    {
        Assert.Empty(_catalog.FindMatches("Preciso de ajuda com um assunto desconhecido."));
    }

    [Fact]
    public void FindMatches_RejectsEmptyDescription()
    {
        Assert.Throws<ArgumentException>(() => _catalog.FindMatches(" "));
    }

    [Fact]
    public void FindMatches_RejectsOverlongDescription()
    {
        Assert.Throws<ArgumentException>(() => _catalog.FindMatches(new string('a', 2_001)));
    }

    [Fact]
    public void FindMatches_RejectsInvalidResultLimit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _catalog.FindMatches("Outlook", 0));
    }
}
