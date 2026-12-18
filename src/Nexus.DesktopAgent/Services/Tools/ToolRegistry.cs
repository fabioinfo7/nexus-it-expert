namespace Nexus.DesktopAgent.Services.Tools;

/// <summary>Executa ferramentas cadastradas e bloqueia riscos que ainda não possuem fluxo de aprovação.</summary>
public sealed class ToolRegistry
{
    private readonly IReadOnlyDictionary<string, ITool> tools;
    private readonly IToolAuditSink audit;

    public ToolRegistry(IEnumerable<ITool> registeredTools, IToolAuditSink? auditSink = null)
    {
        var map = new Dictionary<string, ITool>(StringComparer.Ordinal);
        foreach (var tool in registeredTools)
        {
            var id = tool.Definition.Id;
            if (string.IsNullOrWhiteSpace(id) || !map.TryAdd(id, tool))
                throw new ArgumentException($"Identificador vazio ou duplicado: '{id}'.");
            if (tool.Definition.TimeoutSeconds is < 1 or > 300)
                throw new ArgumentException($"Timeout inválido: {id}.");
        }

        tools = map;
        audit = auditSink ?? new InMemoryToolAuditSink();
    }

    public IReadOnlyList<ToolDefinition> ListTools() =>
        tools.Values.Select(x => x.Definition).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();

    public async Task<ToolResult> ExecuteAsync(
        ToolRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!tools.TryGetValue(request.ToolId, out var tool))
            return new(false, request.ToolId, "Ferramenta não cadastrada.", ErrorCode: "TOOL_NOT_FOUND");

        var started = DateTimeOffset.UtcNow;
        var success = false;
        string? errorCode = null;

        try
        {
            if (tool.Definition.RiskLevel != ToolRiskLevel.ReadOnly)
            {
                errorCode = "APPROVAL_GATE_NOT_IMPLEMENTED";
                return new(false, request.ToolId,
                    "Execução bloqueada: esta ferramenta exige um fluxo de aprovação ainda não disponível.",
                    ErrorCode: errorCode);
            }

            tool.ValidateArguments(request.Arguments);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(tool.Definition.TimeoutSeconds));
            var result = await tool.ExecuteAsync(request.Arguments, timeout.Token);
            success = result.Success;
            errorCode = result.ErrorCode;
            return result;
        }
        catch (ToolValidationException ex)
        {
            errorCode = "INVALID_ARGUMENTS";
            return new(false, request.ToolId, ex.Message, ErrorCode: errorCode);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            errorCode = "CANCELLED";
            return new(false, request.ToolId, "Execução cancelada pelo solicitante.", ErrorCode: errorCode);
        }
        catch (OperationCanceledException)
        {
            errorCode = "TIMEOUT";
            return new(false, request.ToolId, "A ferramenta excedeu o tempo limite.", ErrorCode: errorCode);
        }
        catch (Exception)
        {
            errorCode = "TOOL_EXECUTION_FAILED";
            return new(false, request.ToolId, "A ferramenta falhou; detalhes internos não foram expostos.", ErrorCode: errorCode);
        }
        finally
        {
            audit.Record(new ToolAuditEntry(started, DateTimeOffset.UtcNow, request.ToolId, success, errorCode));
        }
    }
}
