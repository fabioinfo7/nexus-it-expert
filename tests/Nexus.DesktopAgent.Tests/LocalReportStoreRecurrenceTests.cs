using Nexus.App.Services;
using Nexus.DesktopAgent.Models;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class LocalReportStoreRecurrenceTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "Nexus-Recurrence-Tests", Guid.NewGuid().ToString("N"));
    private readonly LocalReportStore store;

    public LocalReportStoreRecurrenceTests()
    {
        store = new LocalReportStore(root);
    }

    [Fact]
    public void GetRecurringDiagnostics_FindsRepeatedFindingAndEventAcrossSnapshots()
    {
        store.SaveSnapshot(Report(
            DateTimeOffset.Parse("2026-12-18T10:00:00Z"),
            [new DiagnosticFinding("DISK_SPACE_LOW", "Warning", "Pouco espaço em disco", "Detalhe", "Verifique o disco")],
            [Event("System", "Disk", 153, "2026-12-18T09:59:00Z")]));
        store.SaveSnapshot(Report(
            DateTimeOffset.Parse("2026-12-18T11:00:00Z"),
            [new DiagnosticFinding("DISK_SPACE_LOW", "Warning", "Pouco espaço em disco", "Detalhe", "Verifique o disco")],
            [Event("System", "Disk", 153, "2026-12-18T10:59:00Z")]));

        var result = store.GetRecurringDiagnostics();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, x => x.Key == "DISK_SPACE_LOW" && x.SnapshotCount == 2 && x.TotalOccurrences == 2);
        Assert.Contains(result, x => x.Type == "Assinatura de evento" && x.SnapshotCount == 2 && x.TotalOccurrences == 2);
    }

    [Fact]
    public void GetRecurringDiagnostics_DoesNotMarkOneOffSignalsAsRecurring()
    {
        store.SaveSnapshot(Report(
            DateTimeOffset.Parse("2026-12-18T10:00:00Z"),
            [new DiagnosticFinding("APP_CRASH", "Warning", "Aplicativo falhou", "Detalhe", "Verifique")],
            [Event("Application", "Application Error", 1000, "2026-12-18T09:59:00Z")]));
        store.SaveSnapshot(Report(
            DateTimeOffset.Parse("2026-12-18T11:00:00Z"), [], []));

        Assert.Empty(store.GetRecurringDiagnostics());
    }

    [Fact]
    public void GetRecurringDiagnostics_RejectsSnapshotLimitOutsideSupportedRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => store.GetRecurringDiagnostics(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.GetRecurringDiagnostics(31));
    }

    private static InventoryReport Report(DateTimeOffset collectedAt,
        IReadOnlyList<DiagnosticFinding> findings, IReadOnlyList<EventLogRecordInfo> events) =>
        new("NEXUS", "1.31.0", collectedAt,
            new ComputerInfo("TEST-PC", "", "x64", 4, 100, "CPU", 8UL * 1024 * 1024 * 1024),
            new OperatingSystemInfo("Windows 11", "10.0", "64-bit", ".NET"),
            [], [], [], [], [], [], [], [], [], events, findings);

    private static EventLogRecordInfo Event(string log, string source, long id, string time) =>
        new(log, DateTimeOffset.Parse(time), "Error", id, source, "Mensagem privada que não deve ser usada.");

    public void Dispose()
    {
        try { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); } catch { }
    }
}
