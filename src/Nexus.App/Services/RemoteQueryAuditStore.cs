using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.App.Services;

/// <summary>
/// Durable, append-only audit trail for explicit remote read-only queries.
/// Never stores credentials, command output, process arguments, or service account names.
/// </summary>
public sealed class RemoteQueryAuditStore
{
    private readonly object sync = new();
    private readonly string filePath;

    public RemoteQueryAuditStore(string? auditFilePath = null)
    {
        filePath = auditFilePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NEXUS", "Audit", "remote-query-audit.jsonl");
    }

    public string AuditFilePath => filePath;

    public void Record(
        string target,
        string operation,
        bool succeeded,
        int? serviceCount = null,
        int? processCount = null,
        string? failureCode = null)
    {
        var normalizedTarget = RemoteEndpointProbe.NormalizeAndValidateTarget(target);
        if (string.IsNullOrWhiteSpace(operation) || operation.Length > 80 ||
            operation.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_' && c != '-'))
            throw new ArgumentException("Identificador de operação inválido.", nameof(operation));
        if (serviceCount is < 0 || processCount is < 0)
            throw new ArgumentOutOfRangeException(nameof(serviceCount));
        if (failureCode is not null &&
            (failureCode.Length > 40 || failureCode.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')))
            throw new ArgumentException("Código de falha inválido.", nameof(failureCode));
        if (succeeded && failureCode is not null)
            throw new ArgumentException("Uma consulta concluída não pode conter código de falha.");

        string? sid = null;
        if (OperatingSystem.IsWindows())
        {
            try { sid = WindowsIdentity.GetCurrent().User?.Value; }
            catch { /* Keep unavailable identity explicit. */ }
        }

        var entry = new RemoteQueryAuditEntry(
            Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow,
            normalizedTarget, operation,
            $"{Environment.UserDomainName}\\{Environment.UserName}", sid,
            Environment.MachineName, succeeded ? "success" : "failure",
            serviceCount, processCount, failureCode);

        var directory = Path.GetDirectoryName(filePath)
            ?? throw new InvalidOperationException("Diretório de auditoria inválido.");
        lock (sync)
        {
            Directory.CreateDirectory(directory);
            var line = JsonSerializer.Serialize(entry) + Environment.NewLine;
            using var stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
            var bytes = Encoding.UTF8.GetBytes(line);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
    }
}

public sealed record RemoteQueryAuditEntry(
    string EventId,
    DateTimeOffset TimestampUtc,
    string Target,
    string Operation,
    string Actor,
    string? ActorSid,
    string ClientComputer,
    string Outcome,
    int? ServiceCount,
    int? ProcessCount,
    string? FailureCode);
