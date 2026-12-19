using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services.Support;

public sealed record ApplicationFailurePattern(
    string Category, string Severity, int Count, DateTimeOffset FirstSeen,
    DateTimeOffset LastSeen, IReadOnlyList<long> EventIds, IReadOnlyList<string> Sources);

/// <summary>Groups known Windows failure signatures using event metadata only; message bodies are never inspected.</summary>
public static class ApplicationFailureAnalyzer
{
    private static readonly HashSet<long> ApplicationEventIds = [1000, 1001, 1002, 1026];
    private static readonly HashSet<long> ServiceEventIds = [7000, 7001, 7009, 7011, 7023, 7024, 7031, 7034];
    private static readonly HashSet<long> StorageEventIds = [7, 11, 51, 55, 98, 129, 153, 154];

    public static IReadOnlyList<ApplicationFailurePattern> Analyze(IEnumerable<EventLogRecordInfo> events, int maxInputEvents = 2000)
    {
        ArgumentNullException.ThrowIfNull(events);
        if (maxInputEvents is < 1 or > 10000) throw new ArgumentOutOfRangeException(nameof(maxInputEvents));

        return events.Take(maxInputEvents)
            .Select(item => (Event: item, Category: Classify(item)))
            .Where(item => item.Category is not null)
            .GroupBy(item => item.Category!, StringComparer.Ordinal)
            .Select(group =>
            {
                var rows = group.Select(x => x.Event).ToArray();
                var category = group.Key;
                return new ApplicationFailurePattern(
                    category,
                    category.Contains("armazenamento", StringComparison.OrdinalIgnoreCase) ? "High" : "Warning",
                    rows.Length, rows.Min(x => x.TimeGenerated), rows.Max(x => x.TimeGenerated),
                    rows.Select(x => x.EventId).Distinct().Order().ToArray(),
                    rows.Select(x => x.Source).Where(x => !string.IsNullOrWhiteSpace(x))
                        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).Take(8).ToArray());
            })
            .OrderByDescending(x => x.LastSeen)
            .ToArray();
    }

    private static string? Classify(EventLogRecordInfo item)
    {
        var source = item.Source ?? string.Empty;
        if (ApplicationEventIds.Contains(item.EventId) || Contains(source, "application error", "windows error reporting", "application hang", ".net runtime"))
            return Contains(source, "outlook", "office") ? "Falha de Outlook/Office" : "Falha de aplicativo";
        if (ServiceEventIds.Contains(item.EventId) || Contains(source, "service control manager"))
            return "Falha de serviço do Windows";
        if (StorageEventIds.Contains(item.EventId) || Contains(source, "disk", "ntfs", "storahci", "stornvme", "storport"))
            return "Possível problema de armazenamento";
        return null;
    }

    private static bool Contains(string value, params string[] terms) =>
        terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));
}
