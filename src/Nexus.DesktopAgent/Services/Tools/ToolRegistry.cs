namespace Nexus.DesktopAgent.Services.Tools;

/// <summary>Executa ferramentas cadastradas e bloqueia riscos que ainda não possuem fluxo de aprovação.</summary>
public sealed class ToolRegistry
{
    private readonly IReadOnlyDictionary<string, ITool> tools;
    private readonly IToolAuditSink audit;
    private readonly IApprovalGate? approvalGate;

    public ToolRegistry(IEnumerable<ITool> registeredTools, IToolAuditSink? auditSink = null, IApprovalGate? approvalGate = null)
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
        this.approvalGate = approvalGate;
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
        var authorizationStatus = "NotRequired";

        try
        {
            if (tool.Definition.RiskLevel == ToolRiskLevel.Restricted)
            {
                errorCode = "RESTRICTED_OPERATION";
                authorizationStatus = "Denied";
                return new(false, request.ToolId,
                    "Execução bloqueada por política: esta categoria de operação não é permitida.",
                    ErrorCode: errorCode);
            }

            tool.ValidateArguments(request.Arguments);

            if (tool.Definition.RiskLevel == ToolRiskLevel.RequiresApproval)
            {
                if (approvalGate is null || string.IsNullOrWhiteSpace(request.ApprovalId) ||
                    string.IsNullOrWhiteSpace(request.TargetId) ||
                    string.IsNullOrWhiteSpace(request.SessionId) ||
                    string.IsNullOrWhiteSpace(request.ActorId))
                {
                    errorCode = "APPROVAL_REQUIRED";
                    authorizationStatus = "Missing";
                    return new(false, request.ToolId,
                        "Execução bloqueada: falta autorização explícita válida para esta operação e alvo.",
                        ErrorCode: errorCode);
                }

                var scope = ApprovalScope.Create(
                    request.ToolId, request.TargetId, request.Arguments,
                    request.SessionId, request.ActorId);
                if (!approvalGate.TryConsume(request.ApprovalId, scope, out var denialCode))
                {
                    errorCode = denialCode;
                    authorizationStatus = "Denied";
                    return new(false, request.ToolId,
                        "Execução bloqueada: a autorização está inválida, expirada, já foi usada ou não corresponde exatamente à operação.",
                        ErrorCode: errorCode);
                }
                authorizationStatus = "ApprovedAndConsumed";
            }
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
            audit.Record(new ToolAuditEntry(started, DateTimeOffset.UtcNow, request.ToolId, success, errorCode, request.TargetId, request.ActorId, request.ApprovalId, authorizationStatus));
        }
    }
}
