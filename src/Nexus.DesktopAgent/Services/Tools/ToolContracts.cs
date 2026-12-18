using System.Text.Json;
namespace Nexus.DesktopAgent.Services.Tools;
public enum ToolRiskLevel { ReadOnly, RequiresApproval, Restricted }
public sealed record ToolDefinition(string Id,string Name,string Description,ToolRiskLevel RiskLevel,int TimeoutSeconds);
public sealed record ToolRequest(string ToolId, JsonElement Arguments, string? ApprovalId = null, string? TargetId = null, string? SessionId = null, string? ActorId = null);
public sealed record ToolResult(bool Success,string ToolId,string Message,object? Data=null,string? ErrorCode=null);
public sealed record ToolAuditEntry(DateTimeOffset StartedAt, DateTimeOffset CompletedAt, string ToolId, bool Success, string? ErrorCode, string? TargetId = null, string? ActorId = null, string? ApprovalId = null, string AuthorizationStatus = "NotRequired");
public interface ITool { ToolDefinition Definition { get; } void ValidateArguments(JsonElement arguments); Task<ToolResult> ExecuteAsync(JsonElement arguments,CancellationToken cancellationToken); }
public interface IToolAuditSink { void Record(ToolAuditEntry entry); }
/// <summary>Auditoria em memória: registra metadados, nunca parâmetros ou resultados.</summary>
public sealed class InMemoryToolAuditSink : IToolAuditSink {
 private readonly object gate=new(); private readonly List<ToolAuditEntry> entries=[];
 public IReadOnlyList<ToolAuditEntry> Entries { get { lock(gate) return entries.ToArray(); } }
 public void Record(ToolAuditEntry entry) { lock(gate) { entries.Add(entry); if(entries.Count>500) entries.RemoveRange(0,entries.Count-500); } }
}
public abstract class NexusToolBase : ITool {
 public abstract ToolDefinition Definition { get; }
 public abstract void ValidateArguments(JsonElement arguments);
 public abstract Task<ToolResult> ExecuteAsync(JsonElement arguments,CancellationToken cancellationToken);
 protected static void RequireObjectWithOnly(JsonElement args,params string[] allowedProperties) {
  if(args.ValueKind!=JsonValueKind.Object) throw new ToolValidationException("Os parâmetros devem ser um objeto JSON.");
  var allowed=new HashSet<string>(allowedProperties,StringComparer.Ordinal);
  foreach(var p in args.EnumerateObject()) if(!allowed.Contains(p.Name)) throw new ToolValidationException($"Parâmetro não permitido: {p.Name}.");
 }
 protected static string RequiredString(JsonElement args,string name,int maxLength) {
  if(!args.TryGetProperty(name,out var p)||p.ValueKind!=JsonValueKind.String) throw new ToolValidationException($"O parâmetro '{name}' é obrigatório e deve ser texto.");
  var value=p.GetString(); if(string.IsNullOrWhiteSpace(value)||value.Length>maxLength) throw new ToolValidationException($"O parâmetro '{name}' está vazio ou excede {maxLength} caracteres.");
  return value.Trim();
 }
}
public sealed class ToolValidationException(string message):Exception(message);
