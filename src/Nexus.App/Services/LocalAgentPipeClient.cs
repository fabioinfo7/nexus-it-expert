using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Nexus.App.Services;

public sealed record AgentPipeStatusResponse(bool Success, string Protocol, string AgentVersion, string Mode, string Message);

/// <summary>Queries the local agent's status only. This is not process identity or code-integrity authentication.</summary>
public static class LocalAgentPipeClient
{
    private const string PipeName = "NexusAgent-v1";
    private const int MaxResponseBytes = 4096;

    public static async Task<AgentPipeStatusResponse> CheckStatusAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));

        await using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            await pipe.ConnectAsync(timeout.Token);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
            await writer.WriteLineAsync("{\"command\":\"status\"}".AsMemory(), timeout.Token);
            var line = await reader.ReadLineAsync(timeout.Token);
            if (string.IsNullOrWhiteSpace(line))
                throw new IOException("O agente encerrou a conexão sem responder.");
            if (Encoding.UTF8.GetByteCount(line) > MaxResponseBytes)
                throw new InvalidDataException("Resposta do agente excede o limite permitido.");

            var response = JsonSerializer.Deserialize<AgentPipeStatusResponse>(line);
            if (response is null || response.Protocol != "1" || string.IsNullOrWhiteSpace(response.AgentVersion) ||
                response.Mode != "ReadOnly" || string.IsNullOrWhiteSpace(response.Message))
                throw new InvalidDataException("Resposta do agente inválida ou incompatível.");

            return response;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("O agente local não respondeu dentro do prazo.");
        }
    }
}
