using System.Text.Json;
using Nexus.DesktopAgent.Services.AI;
using Nexus.DesktopAgent.Services.Tools;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class AiTaskOrchestratorTests
{
    [Fact]
    public async Task RunAsync_ExecutesRegisteredReadOnlyTool()
    {
        const string response = """{"summary":"Verificar o computador","needsClarification":false,"clarifyingQuestion":null,"steps":[{"description":"Coletar inventário","toolId":"collect_local_inventory","expectedResult":"Resumo do inventário"}],"safetyNote":"Somente leitura."}""";
        var tool = new FakeTool("collect_local_inventory", ToolRiskLevel.ReadOnly);
        var orchestrator = CreateOrchestrator(response, tool);

        var result = await orchestrator.RunAsync("Verifique meu computador");

        Assert.Single(result.Executions);
        Assert.Equal("EXECUTED", result.Executions[0].Status);
        Assert.Equal(1, tool.ExecutionCount);
    }

    [Fact]
    public async Task RunAsync_DoesNotExecuteWhenClarificationIsRequired()
    {
        const string response = """{"summary":"Preciso de detalhes","needsClarification":true,"clarifyingQuestion":"Qual aplicativo apresenta erro?","steps":[],"safetyNote":"Nenhuma coleta."}""";
        var tool = new FakeTool("collect_local_inventory", ToolRiskLevel.ReadOnly);
        var result = await CreateOrchestrator(response, tool).RunAsync("Está com erro");

        Assert.Empty(result.Executions);
        Assert.Equal(0, tool.ExecutionCount);
    }

    [Fact]
    public async Task RunAsync_BlocksToolsThatNeedApproval()
    {
        const string response = """{"summary":"Plano","needsClarification":false,"clarifyingQuestion":null,"steps":[{"description":"Coleta que exige autorização nesta configuração","toolId":"collect_local_inventory","expectedResult":"Bloqueada"}],"safetyNote":"Exige autorização."}""";
        var tool = new FakeTool("collect_local_inventory", ToolRiskLevel.RequiresApproval);
        var result = await CreateOrchestrator(response, tool).RunAsync("Faça a alteração");

        Assert.Equal("BLOCKED_BY_POLICY", Assert.Single(result.Executions).Status);
        Assert.Equal(0, tool.ExecutionCount);
    }

    [Fact]
    public async Task RunAsync_DoesNotInventEventArguments()
    {
        const string response = """{"summary":"Analisar evento","needsClarification":false,"clarifyingQuestion":null,"steps":[{"description":"Estruturar evento","toolId":"explain_windows_event","expectedResult":"Evento estruturado"}],"safetyNote":"Sem inferir dados."}""";
        var tool = new FakeTool("explain_windows_event", ToolRiskLevel.ReadOnly);
        var result = await CreateOrchestrator(response, tool).RunAsync("Analise o evento");

        Assert.Equal("INPUT_REQUIRED", Assert.Single(result.Executions).Status);
        Assert.Equal(0, tool.ExecutionCount);
    }

    private static AiTaskOrchestrator CreateOrchestrator(string response, params ITool[] tools) =>
        new(new AiTaskPlanner(new FakeChatClient(response)), new ToolRegistry(tools));

    private sealed class FakeChatClient(string response) : IAiChatClient
    {
        public Task<AiChatResponse> ChatAsync(
            IReadOnlyList<AiChatMessage> messages,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new AiChatResponse("test-model", response, true));
    }

    private sealed class FakeTool(string id, ToolRiskLevel risk) : NexusToolBase
    {
        public int ExecutionCount { get; private set; }
        public override ToolDefinition Definition { get; } =
            new(id, "Ferramenta de teste", "Ferramenta controlada para testes.", risk, 5);

        public override void ValidateArguments(JsonElement arguments) => RequireObjectWithOnly(arguments);

        public override Task<ToolResult> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
        {
            ExecutionCount++;
            return Task.FromResult(new ToolResult(true, Definition.Id, "Execução simulada."));
        }
    }
}
