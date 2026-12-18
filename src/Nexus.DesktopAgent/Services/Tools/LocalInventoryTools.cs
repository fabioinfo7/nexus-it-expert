using System.Text.Json;
namespace Nexus.DesktopAgent.Services.Tools;
public sealed class CollectLocalInventoryTool(SystemInventoryService inventoryService):NexusToolBase {
 public override ToolDefinition Definition {get;}=new("collect_local_inventory","Coletar inventário local","Coleta informações locais do Windows em modo somente leitura.",ToolRiskLevel.ReadOnly,120);
 public override void ValidateArguments(JsonElement args)=>RequireObjectWithOnly(args);
 public override Task<ToolResult> ExecuteAsync(JsonElement args,CancellationToken cancellationToken) {
  cancellationToken.ThrowIfCancellationRequested(); var r=inventoryService.Collect(); cancellationToken.ThrowIfCancellationRequested();
  var data=new {r.Product,r.Version,r.CollectedAt,r.Computer,r.OperatingSystem,DiskCount=r.Disks.Count,NetworkAdapterCount=r.NetworkAdapters.Count,ProcessCount=r.Processes.Count,ServiceCount=r.Services.Count,InstalledProgramCount=r.InstalledPrograms.Count,DriverCount=r.Drivers.Count,InstalledUpdateCount=r.InstalledUpdates.Count,ScheduledTaskCount=r.ScheduledTasks.Count,RecentEventCount=r.RecentEvents.Count,FindingCount=r.Findings.Count,Findings=r.Findings};
  return Task.FromResult(new ToolResult(true,Definition.Id,"Inventário local coletado. Nenhuma configuração foi alterada.",data));
 }
}
public sealed class InspectDiagnosticFindingsTool(SystemInventoryService inventoryService):NexusToolBase {
 public override ToolDefinition Definition {get;}=new("inspect_diagnostic_findings","Consultar achados diagnósticos","Coleta local e retorna achados com evidências e confiança.",ToolRiskLevel.ReadOnly,120);
 public override void ValidateArguments(JsonElement args)=>RequireObjectWithOnly(args);
 public override Task<ToolResult> ExecuteAsync(JsonElement args,CancellationToken cancellationToken) {
  cancellationToken.ThrowIfCancellationRequested(); var r=inventoryService.Collect(); cancellationToken.ThrowIfCancellationRequested();
  return Task.FromResult(new ToolResult(true,Definition.Id,$"Foram encontrados {r.Findings.Count} achados. São hipóteses baseadas nas evidências, não confirmação de causa.",r.Findings));
 }
}
public sealed class ExplainWindowsEventTool:NexusToolBase {
 public override ToolDefinition Definition {get;}=new("explain_windows_event","Estruturar evento do Windows","Valida e estrutura um evento fornecido; não consulta nem altera o Event Viewer.",ToolRiskLevel.ReadOnly,10);
 public override void ValidateArguments(JsonElement args) {
  RequireObjectWithOnly(args,"logName","source","eventId","message");
  _=RequiredString(args,"logName",100); _=RequiredString(args,"source",200); _=RequiredString(args,"message",8000);
  if(!args.TryGetProperty("eventId",out var id)||!id.TryGetInt64(out _)) throw new ToolValidationException("O parâmetro 'eventId' deve ser inteiro.");
 }
 public override Task<ToolResult> ExecuteAsync(JsonElement args,CancellationToken cancellationToken) {
  cancellationToken.ThrowIfCancellationRequested();
  var data=new {LogName=RequiredString(args,"logName",100),Source=RequiredString(args,"source",200),EventId=args.GetProperty("eventId").GetInt64(),Message=RequiredString(args,"message",8000),InterpretationStatus="NotInterpreted",Note="Os campos foram estruturados; esta ferramenta não determina causa."};
  return Task.FromResult(new ToolResult(true,Definition.Id,"Evento recebido e estruturado. A interpretação técnica depende de contexto.",data));
 }
}
