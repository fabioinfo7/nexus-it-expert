using System.Net;
using System.Text;
using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class PortableOllamaModelManagerTests
{
    [Theory]
    [InlineData("llama3.2:3b", true)]
    [InlineData("qwen2.5:1.5b", true)]
    [InlineData("namespace/model:tag", true)]
    [InlineData("", false)]
    [InlineData("../outside", false)]
    [InlineData("https://example.com/model", false)]
    [InlineData("model name", false)]
    public void IsValidModelName_RejectsUnsafeIdentifiers(string name, bool expected) =>
        Assert.Equal(expected, PortableOllamaModelManager.IsValidModelName(name));

    [Fact]
    public async Task PullModelAsync_ReportsProgressAndRequiresSuccess()
    {
        const string payload = "{\"status\":\"downloading\",\"digest\":\"sha256:test\",\"total\":100,\"completed\":25}\n" +
                               "{\"status\":\"success\"}\n";
        var handler = new StubHandler(payload);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/") };
        var manager = new PortableOllamaModelManager(http);
        var updates = new List<OllamaPullProgress>();

        await manager.PullModelAsync("llama3.2:3b", new InlineProgress<OllamaPullProgress>(updates.Add));

        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("http://127.0.0.1:11434/api/pull", handler.RequestUri);
        Assert.Contains("\\"stream\\":true", handler.RequestBody);
        Assert.Contains(updates, x => x.Percent == 25);
        Assert.Contains(updates, x => x.Status == "success");
    }

    [Fact]
    public async Task PullModelAsync_RejectsInvalidNameBeforeRequest()
    {
        var handler = new StubHandler("{\"status\":\"success\"}\n");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/") };
        var manager = new PortableOllamaModelManager(http);

        await Assert.ThrowsAsync<ArgumentException>(() => manager.PullModelAsync("../outside"));
        Assert.Null(handler.Method);
    }

    [Fact]
    public async Task PullModelAsync_RejectsStreamWithoutSuccess()
    {
        var handler = new StubHandler("{\"status\":\"downloading\",\"total\":100,\"completed\":20}\n");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/") };
        var manager = new PortableOllamaModelManager(http);

        await Assert.ThrowsAsync<InvalidDataException>(() => manager.PullModelAsync("llama3.2:3b"));
    }

    [Fact]
    public async Task PullModelWithRetryAsync_RetriesAfterConnectionDropAndCompletes()
    {
        var handler = new RetryHandler();
        using var http = new HttpClient(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/") };
        var manager = new PortableOllamaModelManager(http);
        var updates = new List<OllamaPullProgress>();

        await manager.PullModelWithRetryAsync(
            "llama3.2:3b",
            new InlineProgress<OllamaPullProgress>(updates.Add),
            initialRetryDelay: TimeSpan.Zero);

        Assert.Equal(2, handler.Attempts);
        Assert.Contains(updates, x => x.Status.Contains("Tentando retomar", StringComparison.Ordinal));
        Assert.Contains(updates, x => x.Status == "success");
    }

    private sealed class RetryHandler : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            if (Attempts == 1)
                throw new HttpRequestException("Conexão interrompida durante o download.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":\"success\"}\n", Encoding.UTF8, "application/x-ndjson")
            });
        }
    }

    private sealed class StubHandler(string body) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }
        public string? RequestUri { get; private set; }
        public string RequestBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            RequestUri = request.RequestUri?.ToString();
            RequestBody = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/x-ndjson")
            });
        }
    }

    private sealed class InlineProgress<T>(Action<T> callback) : IProgress<T>
    {
        public void Report(T value) => callback(value);
    }
}
