using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Nexus.DesktopAgent.Services.Security;

public sealed record AgentPipeRequest(string Command);
public sealed record AgentPipeResponse(bool Success, string Protocol, string AgentVersion, string Mode, string Message);

/// <summary>Current-user-only local IPC. Protocol v1 exposes status only; no commands or repairs.</summary>
public sealed class LocalAgentPipeServer
{
    public const string PipeName = "NexusAgent-v1";
    public const int MaxRequestBytes = 4096;

    public static bool TryParseRequest(string? line, out AgentPipeRequest? request)
    {
        request = null;
        if (string.IsNullOrWhiteSpace(line) || Encoding.UTF8.GetByteCount(line) > MaxRequestBytes) return false;
        try
        {
            using var document = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;

            var properties = root.EnumerateObject().ToArray();
            if (properties.Length != 1 || properties[0].Name != "command" ||
                properties[0].Value.ValueKind != JsonValueKind.String ||
                properties[0].Value.GetString() != "status") return false;

            request = new AgentPipeRequest("status");
            return true;
        }
        catch (JsonException) { return false; }
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            await pipe.WaitForConnectionAsync(cancellationToken);
            using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };
            var line = await reader.ReadLineAsync(cancellationToken);
            var valid = TryParseRequest(line, out _);
            var response = valid
                ? new AgentPipeResponse(true, "1", "1.7.0", "ReadOnly", "Canal local CurrentUserOnly ativo. Nenhuma operação de alteração está exposta.")
                : new AgentPipeResponse(false, "1", "1.7.0", "ReadOnly", "Solicitação inválida ou não permitida.");
            await writer.WriteLineAsync(JsonSerializer.Serialize(response));
        }
    }
}
