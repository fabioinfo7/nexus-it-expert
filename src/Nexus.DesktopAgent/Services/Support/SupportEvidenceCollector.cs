using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services.Support;

public sealed record SupportEvidenceItem(
    string Key,
    string Description,
    IReadOnlyList<string> Values);

public sealed record SupportEvidenceReport(
    string ProcedureId,
    string ProcedureTitle,
    DateTimeOffset CollectedAt,
    string Scope,
    IReadOnlyList<SupportEvidenceItem> Evidence,
    IReadOnlyList<string> Limitations);

/// <summary>
/// Selects a small, procedure-specific subset of a local read-only inventory.
/// Event message bodies, computer name and user name are intentionally excluded.
/// </summary>
public sealed class SupportEvidenceCollector(SystemInventoryService inventoryService)
{
    private static readonly IReadOnlyDictionary<string, string> SupportedProcedures =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["windows-slow"] = "Windows lento ou com travamentos",
            ["outlook-wont-start"] = "Outlook não inicia ou fecha sozinho",
            ["app-wont-start"] = "Programa não abre ou apresenta erro",
            ["network-connectivity"] = "Computador sem conexão de rede",
            ["dns-resolution"] = "Falha de resolução DNS",
            ["system-file-integrity"] = "Suspeita de arquivos de sistema corrompidos",
            ["service-start-failure"] = "Serviço do Windows não inicia"
        };

    public SupportEvidenceReport Collect(string procedureId)
    {
        if (string.IsNullOrWhiteSpace(procedureId) ||
            !SupportedProcedures.TryGetValue(procedureId, out var title))
            throw new ArgumentException("Identificador de procedimento não reconhecido.", nameof(procedureId));

        var report = inventoryService.Collect();
        var evidence = procedureId switch
        {
            "windows-slow" => CollectPerformance(report),
            "outlook-wont-start" => CollectOutlook(report),
            "app-wont-start" => CollectApplication(report),
            "network-connectivity" => CollectNetwork(report),
            "dns-resolution" => CollectDns(report),
            "system-file-integrity" => CollectIntegrity(report),
            "service-start-failure" => CollectServices(report),
            _ => throw new ArgumentException("Procedimento não suportado.", nameof(procedureId))
        };

        return new SupportEvidenceReport(
            procedureId,
            title,
            DateTimeOffset.UtcNow,
            "Local computer; read-only; selected fields only",
            evidence,
            [
                "A coleta usa scanners locais existentes e pode depender das permissões do usuário.",
                "Mensagens completas de eventos, nome do computador e nome do usuário não são incluídos.",
                "Endereços IP locais podem aparecer na evidência de rede; revise antes de compartilhar.",
                "A coleta não envia dados, não grava arquivos e não altera configurações.",
                "Ausência de evidência não prova ausência de falha."
            ]);
    }

    private static IReadOnlyList<SupportEvidenceItem> CollectPerformance(InventoryReport r) =>
    [
        Item("operating-system", "Versão e arquitetura do Windows",
            [$"{r.OperatingSystem.Caption}; versão {r.OperatingSystem.Version}; {r.OperatingSystem.Architecture}"]),
        Item("memory", "Memória física total",
            [r.Computer.TotalPhysicalMemoryBytes is ulong bytes ? $"{bytes / 1024d / 1024d / 1024d:F1} GiB" : "Não disponível"]),
        Item("disks", "Espaço livre por unidade",
            r.Disks.Select(x => $"{x.Name}: {FormatBytes(x.AvailableBytes)} livres de {FormatBytes(x.TotalBytes)} ({x.FreePercentage?.ToString("F1") ?? "n/d"}%)").ToArray()),
        Item("top-processes", "Até dez processos com maior memória de trabalho",
            r.Processes.OrderByDescending(x => x.WorkingSetBytes).Take(10)
                .Select(x => $"{x.Name} (PID {x.Id}): {FormatBytes(x.WorkingSetBytes)}").ToArray())
    ];

    private static IReadOnlyList<SupportEvidenceItem> CollectOutlook(InventoryReport r) =>
    [
        Item("outlook-installation", "Instalações identificadas relacionadas ao Outlook ou Office",
            r.InstalledPrograms.Where(x => ContainsAny(x.Name, "outlook", "microsoft 365", "office"))
                .Select(x => $"{x.Name}; versão {x.Version ?? "n/d"}; publicador {x.Publisher ?? "n/d"}").ToArray()),
        Item("related-events", "Metadados de eventos recentes relacionados ao Outlook/Office (sem mensagem)",
            EventMetadata(r.RecentEvents.Where(x => ContainsAny(x.Source, "outlook", "office")))),
        Item("probable-causes", "Hipóteses de diagnóstico e próximas verificações",
            FailureCorrelationAnalyzer.Analyze(ApplicationFailureAnalyzer.Analyze(r.RecentEvents))
                .Select(x => $"{x.Title} [{x.Confidence}]: {x.Explanation} Recomendação: {x.Recommendation}").ToArray())
    ];

    private static IReadOnlyList<SupportEvidenceItem> CollectApplication(InventoryReport r) =>
    [
        Item("operating-system", "Versão e arquitetura do Windows",
            [$"{r.OperatingSystem.Caption}; versão {r.OperatingSystem.Version}; {r.OperatingSystem.Architecture}"]),
        Item("application-failure-events", "Metadados de falhas recentes de aplicativos (sem mensagem)",
            EventMetadata(r.RecentEvents.Where(x => ContainsAny(x.Source, "application error", "windows error reporting", "application hang")))),
        Item("failure-patterns", "Padrões de falha identificados por provedor e ID de evento (indícios, não diagnóstico)",
            ApplicationFailureAnalyzer.Analyze(r.RecentEvents)
                .Select(x => $"{x.Category}: {x.Count} evento(s); IDs {string.Join(",", x.EventIds)}; primeiro {x.FirstSeen:O}; último {x.LastSeen:O}; origens {string.Join(", ", x.Sources)}")
                .ToArray()),
        Item("probable-causes", "Hipóteses explicáveis e recomendações (não confirmam causalidade)",
            FailureCorrelationAnalyzer.Analyze(ApplicationFailureAnalyzer.Analyze(r.RecentEvents))
                .Select(x => $"{x.Title} [{x.Confidence}]: {x.Explanation} Recomendação: {x.Recommendation}")
                .ToArray())
    ];

    private static IReadOnlyList<SupportEvidenceItem> CollectNetwork(InventoryReport r) =>
    [
        Item("network-adapters", "Estado e endereços dos adaptadores de rede",
            r.NetworkAdapters.Select(x => $"{x.Name} ({x.Description}): {x.Status}; endereços: {string.Join(", ", x.Addresses)}").ToArray()),
        Item("network-events", "Metadados de eventos recentes de rede (sem mensagem)",
            EventMetadata(r.RecentEvents.Where(x => ContainsAny(x.Source, "dhcp", "tcpip", "network", "ndis", "wlan"))))
    ];

    private static IReadOnlyList<SupportEvidenceItem> CollectDns(InventoryReport r) =>
    [
        Item("network-adapters", "Estado e endereços dos adaptadores (servidores DNS não são coletados por este scanner)",
            r.NetworkAdapters.Select(x => $"{x.Name}: {x.Status}; endereços: {string.Join(", ", x.Addresses)}").ToArray()),
        Item("dns-events", "Metadados de eventos recentes de DNS (sem mensagem)",
            EventMetadata(r.RecentEvents.Where(x => ContainsAny(x.Source, "dns", "dns client"))))
    ];

    private static IReadOnlyList<SupportEvidenceItem> CollectIntegrity(InventoryReport r) =>
    [
        Item("operating-system", "Edição e build do Windows",
            [$"{r.OperatingSystem.Caption}; versão/build {r.OperatingSystem.Version}"]),
        Item("disks", "Espaço livre por unidade",
            r.Disks.Select(x => $"{x.Name}: {FormatBytes(x.AvailableBytes)} livres de {FormatBytes(x.TotalBytes)}").ToArray()),
        Item("recent-updates", "Até dez hotfixes identificados",
            r.InstalledUpdates.Take(10).Select(x => $"{x.HotFixId}; instalado em {x.InstalledOn ?? "n/d"}").ToArray())
    ];

    private static IReadOnlyList<SupportEvidenceItem> CollectServices(InventoryReport r) =>
    [
        Item("stopped-automatic-services", "Serviços automáticos atualmente parados",
            r.Services.Where(x => string.Equals(x.StartupType, "Automatic", StringComparison.OrdinalIgnoreCase) &&
                                  string.Equals(x.RuntimeStatus, "Stopped", StringComparison.OrdinalIgnoreCase))
                .Take(50).Select(x => $"{x.Name} ({x.DisplayName ?? x.Name})").ToArray()),
        Item("service-control-events", "Metadados recentes do Service Control Manager (sem mensagem)",
            EventMetadata(r.RecentEvents.Where(x => ContainsAny(x.Source, "service control manager")))),
        Item("probable-causes", "Hipóteses de diagnóstico e próximas verificações",
            FailureCorrelationAnalyzer.Analyze(ApplicationFailureAnalyzer.Analyze(r.RecentEvents))
                .Select(x => $"{x.Title} [{x.Confidence}]: {x.Explanation} Recomendação: {x.Recommendation}").ToArray())
    ];

    private static SupportEvidenceItem Item(string key, string description, IReadOnlyList<string> values) =>
        new(key, description, values.Count == 0 ? ["Nenhum dado correspondente encontrado na coleta."] : values);

    private static IReadOnlyList<string> EventMetadata(IEnumerable<EventLogRecordInfo> events) =>
        events.OrderByDescending(x => x.TimeGenerated).Take(20)
            .Select(x => $"{x.TimeGenerated:O}; {x.LogName}; {x.Source}; ID {x.EventId}; {x.EntryType}").ToArray();

    private static bool ContainsAny(string? value, params string[] terms) =>
        !string.IsNullOrWhiteSpace(value) && terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static string FormatBytes(long bytes) =>
        $"{bytes / 1024d / 1024d / 1024d:F1} GiB";
}
