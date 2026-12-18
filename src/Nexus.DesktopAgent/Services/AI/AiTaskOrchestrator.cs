using System.Text.Json;
using Nexus.DesktopAgent.Services.Tools;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record AiStepExecution(
    string Description,
    string? ToolId,
    string Status,
    string Message,
    ToolResult? Result = null);

public sealed record AiTaskExecutionResult(
    AiTaskPlan Plan,
    IReadOnlyList<AiStepExecution> Executions);

/// <summary>
/// Bridges validated AI plans to explicitly registered, read-only tools.
/// No model-generated arguments or shell commands are executed.
/// </summary>
public sealed class AiTaskOrchestrator(AiTaskPlanner planner, ToolRegistry tools)
{
    private static readonly HashSet<string> NoArgumentReadOnlyTools = new(StringComparer.Ordinal)
    {
        "collect_local_inventory",
        "inspect_diagnostic_findings"
    };

    public async Task<AiTaskExecutionResult> RunAsync(
        string userRequest,
        CancellationToken cancellationToken = default)
    {
        var plan = await planner.CreatePlanAsync(userRequest, cancellationToken);
        if (plan.NeedsClarification)
            return new AiTaskExecutionResult(plan, []);

        var results = new List<AiStepExecution>();
        var registered = tools.ListTools().ToDictionary(x => x.Id, StringComparer.Ordinal);

        foreach (var step in plan.Steps)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (step.ToolId is null)
            {
                results.Add(new(step.Description, null, "PLAN_ONLY",
                    "Etapa explicativa; nenhuma ferramenta foi executada."));
                continue;
            }

            if (!registered.TryGetValue(step.ToolId, out var definition))
            {
                results.Add(new(step.Description, step.ToolId, "NOT_REGISTERED",
                    "A ferramenta não está registrada neste agente."));
                continue;
            }

            if (definition.RiskLevel != ToolRiskLevel.ReadOnly)
            {
                results.Add(new(step.Description, step.ToolId, "BLOCKED_BY_POLICY",
                    "A ferramenta não é somente leitura. A execução permanece bloqueada nesta versão."));
                continue;
            }

            if (!NoArgumentReadOnlyTools.Contains(step.ToolId))
            {
                results.Add(new(step.Description, step.ToolId, "INPUT_REQUIRED",
                    "Esta ferramenta exige dados estruturados fornecidos pelo usuário; eles não serão inventados pela IA."));
                continue;
            }

            using var arguments = JsonDocument.Parse("{}");
            var toolResult = await tools.ExecuteAsync(
                new ToolRequest(step.ToolId, arguments.RootElement.Clone()),
                cancellationToken);

            results.Add(new(step.Description, step.ToolId,
                toolResult.Success ? "EXECUTED" : "FAILED",
                toolResult.Message, toolResult));
        }

        return new AiTaskExecutionResult(plan, results);
    }
}
