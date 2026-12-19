using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace Nexus.App.Services;

public sealed class SecurityAuditStore
{
    private readonly object sync = new();
    private readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = false };

    public string AuditFilePath { get; } = Path.Combine(
        AppContext.BaseDirectory, "Data", "Audit", "security-audit.jsonl");

    public OperatorIdentity GetCurrentIdentity()
    {
        var displayName = $"{Environment.UserDomainName}\\{Environment.UserName}";
        string? sid = null;
        if (OperatingSystem.IsWindows())
        {
            try { sid = WindowsIdentity.GetCurrent().User?.Value; }
            catch { /* Identity remains visibly unavailable; do not fabricate a SID. */ }
        }
        return new OperatorIdentity(displayName, sid);
    }

    public void RecordRequest(string operationId, string operationTitle, string targetId, string impact, string sessionId)
    {
        Require(operationId, nameof(operationId), 80);
        Require(operationTitle, nameof(operationTitle), 160);
        Require(targetId, nameof(targetId), 256);
        Require(impact, nameof(impact), 1200);
        Require(sessionId, nameof(sessionId), 64);

        var identity = GetCurrentIdentity();
        var entry = new SecurityAuditEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, "AuthorizationRequested",
            operationId, operationTitle, targetId, identity.DisplayName, identity.Sid,
            Environment.MachineName, sessionId, impact, "NotApproved_ExecutionBlocked");

        var directory = Path.GetDirectoryName(AuditFilePath)
            ?? throw new InvalidOperationException("Diretório de auditoria inválido.");
        lock (sync)
        {
            Directory.CreateDirectory(directory);
            var line = JsonSerializer.Serialize(entry, jsonOptions) + Environment.NewLine;
            using var stream = new FileStream(AuditFilePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            var bytes = Encoding.UTF8.GetBytes(line);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }

    public void RecordExecution(string operationId, string operationTitle, string targetId, string result, bool succeeded)
    {
        Require(operationId, nameof(operationId), 80);
        Require(operationTitle, nameof(operationTitle), 160);
        Require(targetId, nameof(targetId), 256);
        if (result is null || result.Length > 1200) result = result?[..1200] ?? string.Empty;
        var identity = GetCurrentIdentity();
        var entry = new SecurityAuditEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow,
            succeeded ? "RemoteActionSucceeded" : "RemoteActionFailed",
            operationId, operationTitle, targetId, identity.DisplayName, identity.Sid,
            Environment.MachineName, Guid.NewGuid().ToString("N"), result,
            succeeded ? "Completed" : "Failed");
        var directory = Path.GetDirectoryName(AuditFilePath)
            ?? throw new InvalidOperationException("Diretório de auditoria inválido.");
        lock (sync)
        {
            Directory.CreateDirectory(directory);
            var line = JsonSerializer.Serialize(entry, jsonOptions) + Environment.NewLine;
            using var stream = new FileStream(AuditFilePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            var bytes = Encoding.UTF8.GetBytes(line);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }

    private static void Require(string value, string name, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
            throw new ArgumentException($"Campo {name} inválido.", name);
    }
}

public sealed record OperatorIdentity(string DisplayName, string? Sid);

public sealed record SecurityAuditEntry(
    string EventId, DateTimeOffset TimestampUtc, string EventType, string OperationId,
    string OperationTitle, string TargetId, string ActorDisplayName, string? ActorSid,
    string ComputerName, string SessionId, string ImpactSummary, string Status);
