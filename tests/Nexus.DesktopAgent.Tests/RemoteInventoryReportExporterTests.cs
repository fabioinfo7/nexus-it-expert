using Xunit;
using System.Text;
using System.Text.Json;
using Nexus.App.Services;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.DesktopAgent.Tests;

public sealed class RemoteInventoryReportExporterTests
{
    private static RemoteInventoryResult Sample(string target = "PC-TEST") =>
        new(target, DateTimeOffset.Parse("2026-12-18T10:30:00Z"),
            JsonDocument.Parse("""
            {
              "ComputerName":"PC-TEST",
              "OperatingSystem":{"Caption":"Windows 11","BuildNumber":"26100"},
              "TotalPhysicalMemoryBytes":17179869184,
              "Processors":[{"Name":"CPU 1"}],
              "LogicalDisks":[{"DeviceID":"C:"}],
              "NetworkAdapters":[],
              "Services":[{"Name":"Spooler"}],
              "InstalledPrograms":[{"Name":"App"}],
              "Processes":[]
            }
            """).RootElement.Clone());

    [Fact]
    public void ExportJson_WritesUtf8JsonWithInventory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "NexusTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "report.json");
        try
        {
            var actual = RemoteInventoryReportExporter.Export(Sample(), path, "JSON");
            var bytes = File.ReadAllBytes(actual);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            using var document = JsonDocument.Parse(File.ReadAllText(actual));
            Assert.Equal("PC-TEST", document.RootElement.GetProperty("Target").GetString());
            Assert.Equal("Windows 11", document.RootElement.GetProperty("Inventory").GetProperty("OperatingSystem").GetProperty("Caption").GetString());
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Fact]
    public void ExportHtml_EncodesUntrustedInventoryTextAndIncludesPrivacyNotice()
    {
        var directory = Path.Combine(Path.GetTempPath(), "NexusTests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "report.html");
        try
        {
            var actual = RemoteInventoryReportExporter.Export(Sample("<script>alert(1)</script>"), path, "html");
            var html = File.ReadAllText(actual, Encoding.UTF8);
            Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
            Assert.DoesNotContain("<script>alert(1)</script>", html);
            Assert.Contains("Revise e remova informações sensíveis", html);
            Assert.Contains("Windows 11", html);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Fact]
    public void Export_RejectsUnsupportedFormat()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RemoteInventoryReportExporter.Export(Sample(), Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".csv"), "csv"));
    }

    [Fact]
    public void Export_RejectsNullReport()
    {
        Assert.Throws<ArgumentNullException>(() =>
            RemoteInventoryReportExporter.Export(null!, Path.Combine(Path.GetTempPath(), "unused.json"), "json"));
    }

    [Fact]
    public void BuildComparison_ReportsSnapshotCountsAndBuildChanges()
    {
        var previous = Sample();
        var current = Sample();
        var comparison = RemoteInventoryHistoryStore.BuildComparison(previous, current);
        Assert.Contains("Windows: 26100 → 26100", comparison);
        Assert.Contains("Processadores: 1 → 1", comparison);
        Assert.Contains("Programas: 1 → 1", comparison);
    }
}