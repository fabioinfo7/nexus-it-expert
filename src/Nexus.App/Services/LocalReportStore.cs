using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using Nexus.DesktopAgent.Models;

namespace Nexus.App.Services;

public sealed class LocalReportStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string historyDirectory = Path.Combine(AppContext.BaseDirectory, "Reports", "History");
    private readonly string exportDirectory = Path.Combine(AppContext.BaseDirectory, "Reports", "Exports");

    public string SaveSnapshot(InventoryReport report)
    {
        Directory.CreateDirectory(historyDirectory);
        var path = Path.Combine(historyDirectory, $"nexus-{report.CollectedAt:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(report, JsonOptions), new UTF8Encoding(false));
        PruneHistory(30);
        return path;
    }

    public IReadOnlyList<StoredReport> GetHistory()
    {
        if (!Directory.Exists(historyDirectory)) return [];
        var items = new List<StoredReport>();
        foreach (var path in Directory.EnumerateFiles(historyDirectory, "nexus-*.json"))
        {
            try
            {
                var report = JsonSerializer.Deserialize<InventoryReport>(File.ReadAllText(path));
                if (report is not null)
                    items.Add(new StoredReport(path, report.CollectedAt, report.Computer.Name, report.Findings.Count, report.OperatingSystem.Caption));
            }
            catch { /* Um relatório incompleto não deve impedir a leitura dos demais. */ }
        }
        return items.OrderByDescending(x => x.CollectedAt).ToArray();
    }

    public InventoryReport? Load(string path)
    {
        if (!File.Exists(path)) return null;
        return JsonSerializer.Deserialize<InventoryReport>(File.ReadAllText(path));
    }

    public string ExportJson(InventoryReport report, string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(report, JsonOptions), new UTF8Encoding(false));
        return path;
    }

    public string ExportHtml(InventoryReport report, string path)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "Não informado");
        var findings = string.Join(Environment.NewLine, report.Findings.Select(f =>
            $"<article><h3>{E(f.Title)} <small>{E(f.Severity)}</small></h3><p>{E(f.Details)}</p><p><b>Recomendação:</b> {E(f.Recommendation)}</p><p><b>Confiança:</b> {E(f.Confidence)}</p><ul>{string.Join("", (f.Evidence ?? []).Select(e => $"<li>{E(e)}</li>"))}</ul></article>"));
        var html = $$"""
<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>NEXUS — Relatório técnico</title>
<style>
body{font:15px Segoe UI,Arial,sans-serif;background:#f3f6fa;color:#172338;margin:0;padding:32px}
main{max-width:1050px;margin:auto;background:white;padding:36px;border-radius:16px;box-shadow:0 8px 30px #17233812}
h1{color:#087da4}h2{margin-top:32px;border-bottom:1px solid #dce4ed;padding-bottom:8px}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:12px}
.card,article{border:1px solid #dce4ed;border-radius:10px;padding:16px;margin:12px 0;overflow-wrap:anywhere}
small,.muted{color:#607086}li{margin:6px 0}footer{margin-top:32px;color:#607086;font-size:12px}
</style></head><body><main>
<h1>NEXUS IT EXPERT — Relatório técnico</h1><p class="muted">Coletado em {{E(report.CollectedAt.ToString("yyyy-MM-dd HH:mm:ss zzz"))}}</p>
<div class="grid"><div class="card"><b>Computador</b><p>{{E(report.Computer.Name)}}</p></div><div class="card"><b>Sistema</b><p>{{E(report.OperatingSystem.Caption)}} • {{E(report.OperatingSystem.Version)}}</p></div><div class="card"><b>Processos</b><p>{{report.Processes.Count}}</p></div><div class="card"><b>Achados</b><p>{{report.Findings.Count}}</p></div></div>
<h2>Diagnóstico e evidências</h2>{{(findings.Length == 0 ? "<p>Nenhum achado registrado nesta coleta.</p>" : findings)}}
<h2>Resumo do inventário</h2><ul><li>Processadores lógicos: {{report.Computer.LogicalProcessors}}</li><li>Memória física: {{(report.Computer.TotalPhysicalMemoryBytes is ulong ram ? $"{ram / 1073741824d:F1} GB" : "Não informado")}}</li><li>Discos: {{report.Disks.Count}}</li><li>Interfaces de rede: {{report.NetworkAdapters.Count}}</li><li>Serviços: {{report.Services.Count}}</li><li>Programas instalados: {{report.InstalledPrograms.Count}}</li><li>Drivers: {{report.Drivers.Count}}</li><li>Eventos recentes: {{report.RecentEvents.Count}}</li></ul>
<footer>Gerado localmente pela NEXUS. Revise informações de identificação, caminhos, eventos e evidências antes de compartilhar. Este relatório não representa autorização para executar reparos.</footer>
</main></body></html>
""";
        File.WriteAllText(path, html, new UTF8Encoding(false));
        return path;
    }

    private void PruneHistory(int keep)
    {
        var files = new DirectoryInfo(historyDirectory).GetFiles("nexus-*.json").OrderByDescending(x => x.LastWriteTimeUtc).ToArray();
        foreach (var file in files.Skip(keep))
        {
            try { file.Delete(); } catch { /* A limpeza é best-effort. */ }
        }
    }
}

public sealed record StoredReport(string Path, DateTimeOffset CollectedAt, string ComputerName, int FindingCount, string OperatingSystem);
