using System.Net;
using System.Text;
using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class OllamaRuntimeClientTests
{
    [Fact]
    public async Task CheckAvailability_ReturnsModelsFromLocalRuntime()
    {
        var handler = new StubHandler(_ => Task.FromResult(Json(
            """{"models":[{"name":"qwen2.5:3b","size":2100000000}]}""")));
        using var http = new HttpClient(handler);
        using var client = new OllamaRuntimeClient(http, new OllamaRuntimeOptions());

        var status = await client.CheckAvailabilityAsync();

        Assert.True(status.IsAvailable);
        Assert.Single(status.Models);
        Assert.Equal("qwen2.5:3b", status.Models[0].Name);
    }

    [Fact]
    public async Task CheckAvailability_ReportsRuntimeUnavailableWithoutThrowing()
    {
        var handler = new StubHandler(_ => throw new HttpRequestException("connection refused"));
        using var http = new HttpClient(handler);
        using var client = new OllamaRuntimeClient(http, new OllamaRuntimeOptions());

        var status = await client.CheckAvailabilityAsync();

        Assert.False(status.IsAvailable);
        Assert.Empty(status.Models);
    }

    [Fact]
    public async Task Chat_SendsOnlyExplicitMessagesAndDisablesStreaming()
    {
        string? requestBody = null;
        var handler = new StubHandler(async request =>
        {
            requestBody = await request.Content!.ReadAsStringAsync();
            return Json("""{"model":"qwen2.5:3b","message":{"role":"assistant","content":"Olá!"},"done":true}""");
        });
        using var http = new HttpClient(handler);
        using var client = new OllamaRuntimeClient(http, new OllamaRuntimeOptions { Model = "qwen2.5:3b" });

        var result = await client.ChatAsync([new AiChatMessage("user", "Olá")]);

        Assert.Equal("Olá!", result.Content);
        using var document = System.Text.Json.JsonDocument.Parse(requestBody!);
        var root = document.RootElement;
        Assert.False(root.GetProperty("stream").GetBoolean());
        Assert.Equal("Olá", root.GetProperty("messages")[0].GetProperty("content").GetString());
        Assert.False(root.TryGetProperty("tools", out _));
        Assert.Equal(4096, root.GetProperty("options").GetProperty("num_ctx").GetInt32());
        Assert.True(root.GetProperty("options").GetProperty("num_thread").GetInt32() > 0);
    }

    [Fact]
    public async Task Chat_RequiresConfiguredModel()
    {
        using var http = new HttpClient(new StubHandler(_ => Task.FromResult(Json("{}"))));
        using var client = new OllamaRuntimeClient(http, new OllamaRuntimeOptions());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.ChatAsync([new AiChatMessage("user", "Olá")]));
    }

    [Fact]
    public async Task Chat_UsesHardwareAwareInferenceProfile()
    {
        string? requestBody = null;
        var handler = new StubHandler(async request =>
        {
            requestBody = await request.Content!.ReadAsStringAsync();
            return Json("""{"model":"qwen2.5:3b","message":{"role":"assistant","content":"Ok"},"done":true}""");
        });
        using var http = new HttpClient(handler);
        var hardware = new AiHardwareProfile("CPU", 4, 8L * 1024 * 1024 * 1024, [], "64-bit");
        var profile = OllamaInferenceProfile.Create(hardware);
        using var client = new OllamaRuntimeClient(http, new OllamaRuntimeOptions { Model = "qwen2.5:3b" }, profile);

        await client.ChatAsync([new AiChatMessage("user", "Teste")]);

        using var document = System.Text.Json.JsonDocument.Parse(requestBody!);
        var options = document.RootElement.GetProperty("options");
        Assert.Equal(4096, options.GetProperty("num_ctx").GetInt32());
        Assert.Equal(4, options.GetProperty("num_thread").GetInt32());
    }

    [Fact]
    public void Options_DefaultRequestTimeoutAllowsSlowLocalModels()
    {
        var options = new OllamaRuntimeOptions();
        Assert.Equal(TimeSpan.FromMinutes(5), options.RequestTimeout);
    }

    [Fact]
    public void Options_RejectRemoteEndpoint()
    {
        var options = new OllamaRuntimeOptions { BaseAddress = new Uri("http://example.com:11434/") };
        Assert.Throws<ArgumentException>(() => options.Validate());
    }

    [Theory]
    [InlineData("tool", "execute something")]
    [InlineData("user", "")]
    public async Task Chat_RejectsUnsupportedOrEmptyMessages(string role, string content)
    {
        using var http = new HttpClient(new StubHandler(_ => Task.FromResult(Json("{}"))));
        using var client = new OllamaRuntimeClient(http, new OllamaRuntimeOptions { Model = "qwen2.5:3b" });

        await Assert.ThrowsAsync<ArgumentException>(
            () => client.ChatAsync([new AiChatMessage(role, content)]));
    }

    private static HttpResponseMessage Json(string content) =>
        new(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => responder(request);
    }
}
