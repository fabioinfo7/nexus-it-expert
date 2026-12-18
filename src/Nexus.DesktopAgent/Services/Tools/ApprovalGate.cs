using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Nexus.DesktopAgent.Services.Tools;

public sealed record ApprovalScope(
    string ToolId,
    string TargetId,
    string ArgumentsSha256,
    string SessionId,
    string ActorId)
{
    public static ApprovalScope Create(
        string toolId, string targetId, JsonElement arguments, string sessionId, string actorId)
    {
        Require(toolId, nameof(toolId));
        Require(targetId, nameof(targetId));
        Require(sessionId, nameof(sessionId));
        Require(actorId, nameof(actorId));
        if (arguments.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Os argumentos da operação devem ser um objeto JSON.", nameof(arguments));

        var canonical = Canonicalize(arguments);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        return new ApprovalScope(toolId, targetId, hash, sessionId, actorId);
    }

    private static void Require(string value, string name)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 256)
            throw new ArgumentException($"O campo {name} é obrigatório e deve ter até 256 caracteres.", name);
    }

    private static string Canonicalize(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WriteCanonical(writer, element);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}

public sealed record ApprovalChallenge(
    string ChallengeId,
    string ConfirmationCode,
    DateTimeOffset ExpiresAt,
    ApprovalScope Scope);

public sealed record ApprovalGrant(
    string ApprovalId,
    DateTimeOffset ExpiresAt,
    string ToolId,
    string TargetId);

public interface IApprovalGate
{
    bool TryConsume(string approvalId, ApprovalScope requestedScope, out string errorCode);
}

/// <summary>
/// In-process, one-time consent gate. Challenge and grants are ephemeral and are never persisted.
/// The caller that presents the confirmation code must be a trusted local UI boundary.
/// </summary>
public sealed class ApprovalGate : IApprovalGate
{
    private sealed record PendingChallenge(ApprovalScope Scope, string Code, DateTimeOffset ExpiresAt, int Attempts);
    private sealed record ActiveGrant(ApprovalScope Scope, DateTimeOffset ExpiresAt);

    private readonly object sync = new();
    private readonly Dictionary<string, PendingChallenge> challenges = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ActiveGrant> grants = new(StringComparer.Ordinal);
    private readonly TimeProvider clock;

    public ApprovalGate(TimeProvider? timeProvider = null) => clock = timeProvider ?? TimeProvider.System;

    public ApprovalChallenge CreateChallenge(ApprovalScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        var now = clock.GetUtcNow();
        var id = Guid.NewGuid().ToString("N");
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var expires = now.AddMinutes(5);

        lock (sync)
        {
            PurgeExpired(now);
            challenges.Add(id, new PendingChallenge(scope, code, expires, 0));
        }

        return new ApprovalChallenge(id, code, expires, scope);
    }

    public ApprovalGrant? Approve(string challengeId, string confirmationCode, TimeSpan? validity = null)
    {
        if (string.IsNullOrWhiteSpace(challengeId) || string.IsNullOrWhiteSpace(confirmationCode))
            return null;

        var duration = validity ?? TimeSpan.FromMinutes(5);
        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromMinutes(10))
            return null;

        lock (sync)
        {
            var now = clock.GetUtcNow();
            PurgeExpired(now);
            if (!challenges.TryGetValue(challengeId, out var pending))
                return null;

            var supplied = Encoding.UTF8.GetBytes(confirmationCode);
            var expected = Encoding.UTF8.GetBytes(pending.Code);
            var valid = supplied.Length == expected.Length &&
                        CryptographicOperations.FixedTimeEquals(supplied, expected);

            if (!valid)
            {
                if (pending.Attempts + 1 >= 3)
                    challenges.Remove(challengeId);
                else
                    challenges[challengeId] = pending with { Attempts = pending.Attempts + 1 };
                return null;
            }

            challenges.Remove(challengeId);
            var approvalId = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var expires = now.Add(duration);
            grants.Add(approvalId, new ActiveGrant(pending.Scope, expires));
            return new ApprovalGrant(approvalId, expires, pending.Scope.ToolId, pending.Scope.TargetId);
        }
    }

    public bool TryConsume(string approvalId, ApprovalScope requestedScope, out string errorCode)
    {
        errorCode = "APPROVAL_INVALID";
        if (string.IsNullOrWhiteSpace(approvalId) || requestedScope is null)
            return false;

        lock (sync)
        {
            var now = clock.GetUtcNow();
            PurgeExpired(now);
            if (!grants.Remove(approvalId, out var grant))
                return false;

            if (grant.ExpiresAt <= now)
            {
                errorCode = "APPROVAL_EXPIRED";
                return false;
            }

            if (grant.Scope != requestedScope)
            {
                errorCode = "APPROVAL_SCOPE_MISMATCH";
                return false;
            }

            errorCode = string.Empty;
            return true;
        }
    }

    private void PurgeExpired(DateTimeOffset now)
    {
        foreach (var key in challenges.Where(x => x.Value.ExpiresAt <= now).Select(x => x.Key).ToArray())
            challenges.Remove(key);
        foreach (var key in grants.Where(x => x.Value.ExpiresAt <= now).Select(x => x.Key).ToArray())
            grants.Remove(key);
    }
}
