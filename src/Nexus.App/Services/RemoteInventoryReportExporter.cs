using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.App.Services;

/// <summary>Exports an explicitly selected remote inventory snapshot to a local file.</summary>
public static class RemoteInventoryReportExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string Export(RemoteInventoryResult report, string path, string format)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var content = format.ToLowerInvariant() switch
        {
            "json" => JsonSerializer.Serialize(report, JsonOptions),
            "html" => BuildHtml(report),
            _ => throw new ArgumentOutOfRangeException(nameof(format), "Formato permitido: html ou json.")
        };
        File.WriteAllText(fullPath, content, new UTF8Encoding(false));
        return fullPath;
    }

    private static string BuildHtml(RemoteInventoryResult report)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "Não informado");
        var json = JsonSerializer.Serialize(report.Inventory, JsonOptions);
        var collected = report.CollectedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss zzz");
        var computer = Read(report.Inventory, "ComputerName");
        var os = Read(report.Inventory, "OperatingSystem", "Caption");
        var build = Read(report.Inventory, "OperatingSystem", "BuildNumber");
        var memory = Read(report.Inventory, "TotalPhysicalMemoryBytes");
        var processors = Count(report.Inventory, "Processors");
        var disks = Count(report.Inventory, "LogicalDisks");
        var adapters = Count(report.Inventory, "NetworkAdapters");
        var services = Count(report.Inventory, "Services");
        var programs = Count(report.Inventory, "InstalledPrograms");
        var events = Count(report.Inventory, "RecentEvents");
        return $$"""
<!doctype html>
<html lang="pt-BR"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>NEXUS — Inventário remoto {{E(report.Target)}}</title>
<style>
:root{color-scheme:light}body{margin:0;padding:32px;background:#f2f5fa;color:#172338;font:14px Segoe UI,Arial,sans-serif}main{max-width:1100px;margin:auto;background:#fff;padding:34px;border-radius:16px;box-shadow:0 8px 32px #17233814}header{border-bottom:1px solid #dce5ef;padding-bottom:20px}h1{margin:0;color:#087da4;font-size:26px}.muted{color:#64748b}.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin:22px 0}.card{border:1px solid #dce5ef;border-radius:10px;padding:14px;overflow-wrap:anywhere}.card b{display:block;color:#64748b;font-size:11px;text-transform:uppercase}.card strong{display:block;font-size:18px;margin-top:8px}h2{font-size:17px;margin-top:28px}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#101b2d;color:#d9e8f8;padding:18px;border-radius:10px;max-height:none;overflow:auto;font:12px Consolas,monospace}footer{margin-top:28px;border-top:1px solid #dce5ef;padding-top:14px;color:#64748b;font-size:12px}
</style></head><body><main><header><h1>NEXUS IT EXPERT — Inventário remoto</h1><p class="muted">Destino: {{E(report.Target)}} • Coletado em {{E(collected)}}</p></header>
<div class="grid"><div class="card"><b>Computador</b><strong>{{E(computer)}}</strong></div><div class="card"><b>Sistema operacional</b><strong>{{E(os)}}</strong><p class="muted">Build {{E(build)}}</p></div><div class="card"><b>Memória física</b><strong>{{E(memory)}} bytes</strong></div><div class="card"><b>Processadores</b><strong>{{processors}}</strong></div><div class="card"><b>Discos</b><strong>{{disks}}</strong></div><div class="card"><b>Adaptadores</b><strong>{{adapters}}</strong></div><div class="card"><b>Serviços</b><strong>{{services}}</strong></div><div class="card"><b>Programas instalados</b><strong>{{programs}}</strong></div><div class="card"><b>Eventos (7 dias)</b><strong>{{events}}</strong></div></div>
<h2>Dados completos da coleta (JSON)</h2><pre>{{E(json)}}</pre>
<footer>Relatório gerado localmente pela NEXUS a partir de uma coleta somente leitura. Pode conter nomes de computadores, domínio, usuários, endereços de rede, programas e processos. Revise e remova informações sensíveis antes de compartilhar. Nenhum dado foi enviado automaticamente.</footer>
</main></body></html>
""";
    }

    private static string Read(JsonElement root, params string[] path)
    {
        var current = root;
        foreach (var part in path)
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(part, out current)) return "Não informado";
        return current.ToString();
    }

    private static int Count(JsonElement root, string property) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.GetArrayLength() : 0;
}
