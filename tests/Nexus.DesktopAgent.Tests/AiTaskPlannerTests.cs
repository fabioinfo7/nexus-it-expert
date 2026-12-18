using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class AiTaskPlannerTests
{
    [Fact]
    public async Task CreatePlan_UsesOnlyRequestAndReturnsValidatedReadOnlyPlan()
    {
        const string json = """{"summary":"Investigar Outlook","needsClarification":false,"clarifyingQuestion":null,"steps":[{"description":"Coletar inventário","toolId":"collect_local_inventory","expectedResult":"Relatório local"}],"safetyNote":"Nenhuma alteração será feita."}""";
        var fake = new FakeChatClient(json);
        var planner = new AiTaskPlanner(fake);

        var plan = await planner.CreatePlanAsync("Meu Outlook não abre");

        Assert.Equal("Investigar Outlook", plan.Summary);
        Assert.Single(plan.Steps);
        Assert.Equal("collect_local_inventory", plan.Steps[0].ToolId);
        Assert.Equal("system", fake.Messages[0].Role);
        Assert.Equal("Meu Outlook não abre", fake.Messages[1].Content);
    }

    [Fact]
    public void ParseAndValidate_RejectsUnknownToolId()
    {
        const string json = """{"summary":"Plano","needsClarification":false,"clarifyingQuestion":null,"steps":[{"description":"Executar comando","toolId":"run_powershell","expectedResult":"Concluído"}],"safetyNote":"Seguro"}""";
        Assert.Throws<InvalidOperationException>(() => AiTaskPlanner.ParseAndValidate(json));
    }

    [Fact]
    public void ParseAndValidate_RequiresQuestionWhenClarificationIsNeeded()
    {
        const string json = """{"summary":"Preciso de detalhes","needsClarification":true,"clarifyingQuestion":null,"steps":[],"safetyNote":"Sem ações"}""";
        Assert.Throws<InvalidOperationException>(() => AiTaskPlanner.ParseAndValidate(json));
    }

    [Fact]
    public async Task CreatePlan_RejectsEmptyRequestBeforeCallingModel()
    {
        var fake = new FakeChatClient("{}");
        var planner = new AiTaskPlanner(fake);
        await Assert.ThrowsAsync<ArgumentException>(() => planner.CreatePlanAsync(" "));
        Assert.Empty(fake.Messages);
    }

    private sealed class FakeChatClient(string response) : IAiChatClient
    {
        public IReadOnlyList<AiChatMessage> Messages { get; private set; } = [];
        public Task<AiChatResponse> ChatAsync(IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken = default)
        {
            Messages = messages;
            return Task.FromResult(new AiChatResponse("test-model", response, true));
        }
    }
}
