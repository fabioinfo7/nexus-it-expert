using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record AiChatMessage(string Role, string Content, IReadOnlyList<string>? Images = null);
public sealed record OllamaModelInfo(string Name, long? SizeBytes);
public sealed record OllamaRuntimeStatus(bool IsAvailable, string Message, IReadOnlyList<OllamaModelInfo> Models);
public sealed record AiChatResponse(string Model, string Content, bool Done);

/// <summary>
/// Minimal client for a local Ollama runtime. It exposes chat only; no tools, shell,
/// function-calling or remote endpoint support is enabled.
/// </summary>
public sealed class OllamaRuntimeClient : IAiChatClient, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly OllamaRuntimeOptions _options;
    private readonly bool _ownsHttpClient;
    private readonly OllamaInferenceProfile _inferenceProfile;

    public OllamaRuntimeClient(OllamaRuntimeOptions? options = null)
        : this(new HttpClient(), options ?? new OllamaRuntimeOptions(), ownsHttpClient: true) { }

    public OllamaRuntimeClient(HttpClient httpClient, OllamaRuntimeOptions options)
        : this(httpClient, options, OllamaInferenceProfile.SafeDefault, ownsHttpClient: false) { }

    public OllamaRuntimeClient(HttpClient httpClient, OllamaRuntimeOptions options, OllamaInferenceProfile inferenceProfile)
        : this(httpClient, options, inferenceProfile, ownsHttpClient: false) { }

    public OllamaRuntimeClient(OllamaRuntimeOptions options, OllamaInferenceProfile inferenceProfile)
        : this(new HttpClient(), options, inferenceProfile, ownsHttpClient: true) { }

    private OllamaRuntimeClient(HttpClient httpClient, OllamaRuntimeOptions options, bool ownsHttpClient)
        : this(httpClient, options, OllamaInferenceProfile.SafeDefault, ownsHttpClient) { }

    private OllamaRuntimeClient(HttpClient httpClient, OllamaRuntimeOptions options, OllamaInferenceProfile inferenceProfile, bool ownsHttpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(inferenceProfile);
        options.Validate();
        inferenceProfile.Validate();
        _httpClient = httpClient;
        _options = options;
        _inferenceProfile = inferenceProfile;
        _ownsHttpClient = ownsHttpClient;

        if (_httpClient.BaseAddress is null)
            _httpClient.BaseAddress = options.BaseAddress;
        else if (_httpClient.BaseAddress != options.BaseAddress)
            throw new ArgumentException("A URL base do HttpClient não corresponde ao endpoint local configurado.");

        _httpClient.Timeout = options.RequestTimeout;
    }

    public async Task<OllamaRuntimeStatus> CheckAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync("api/tags", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new OllamaRuntimeStatus(false, $"Ollama respondeu com HTTP {(int)response.StatusCode}.", []);

            var payload = await response.Content.ReadFromJsonAsync<TagsResponse>(cancellationToken: cancellationToken);
            var models = payload?.Models?
                .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                .Select(x => new OllamaModelInfo(x.Name!, x.Size))
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? [];

            return new OllamaRuntimeStatus(true, "Ollama local está disponível.", models);
        }
        catch (HttpRequestException)
        {
            return new OllamaRuntimeStatus(false,
                "Não foi possível conectar ao Ollama local. Verifique se ele está instalado e em execução.", []);
        }
    }

    public async Task<IReadOnlyList<OllamaModelInfo>> GetModelsAsync(CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync("api/tags", cancellationToken);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<TagsResponse>(cancellationToken: cancellationToken);
        return payload?.Models?
            .Where(x => !string.IsNullOrWhiteSpace(x.Name))
            .Select(x => new OllamaModelInfo(x.Name!, x.Size))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];
    }

    public async Task<AiChatResponse> ChatAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Model))
            throw new InvalidOperationException("Nenhum modelo local foi configurado para a NEXUS.");
        ValidateMessages(messages);

        var request = new ChatRequest
        {
            Model = _options.Model,
            Messages = messages.Select(x => new ChatMessagePayload { Role = x.Role, Content = x.Content, Images = x.Images?.ToArray() }).ToArray(),
            Stream = false,
            Options = new InferenceOptionsPayload
            {
                NumCtx = _inferenceProfile.ContextTokens,
                NumThread = _inferenceProfile.CpuThreads
            }
        };

        using var response = await _httpClient.PostAsJsonAsync("api/chat", request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ChatResponsePayload>(cancellationToken: cancellationToken);
        var content = payload?.Message?.Content;
        if (string.IsNullOrWhiteSpace(content))
            throw new InvalidOperationException("O Ollama retornou uma resposta vazia ou em formato inesperado.");

        return new AiChatResponse(payload?.Model ?? _options.Model, content, payload?.Done ?? false);
    }

    private static void ValidateMessages(IReadOnlyList<AiChatMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        if (messages.Count is < 1 or > 64)
            throw new ArgumentException("A conversa deve conter entre 1 e 64 mensagens.", nameof(messages));

        foreach (var message in messages)
        {
            if (message is null ||
                message.Role is not ("system" or "user" or "assistant") ||
                string.IsNullOrWhiteSpace(message.Content) ||
                message.Content.Length > 64_000 || (message.Images?.Count ?? 0) > 5)
                throw new ArgumentException(
                    "Cada mensagem deve ter papel system ou assistant ou user, conteúdo entre 1 e 64.000 caracteres e no máximo 5 imagens.",
                    nameof(messages));
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _httpClient.Dispose();
    }

    private sealed class TagsResponse
    {
        [JsonPropertyName("models")]
        public List<ModelPayload>? Models { get; set; }
    }

    private sealed class ModelPayload
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
        [JsonPropertyName("size")]
        public long? Size { get; set; }
    }

    private sealed class InferenceOptionsPayload
    {
        [JsonPropertyName("num_ctx")]
        public int NumCtx { get; init; }
        [JsonPropertyName("num_thread")]
        public int NumThread { get; init; }
    }

    private sealed class ChatRequest
    {
        [JsonPropertyName("model")]
        public required string Model { get; init; }
        [JsonPropertyName("messages")]
        public required ChatMessagePayload[] Messages { get; init; }
        [JsonPropertyName("stream")]
        public bool Stream { get; init; }
        [JsonPropertyName("options")]
        public required InferenceOptionsPayload Options { get; init; }
    }

    private sealed class ChatMessagePayload
    {
        [JsonPropertyName("role")]
        public required string Role { get; init; }
        [JsonPropertyName("content")]
        public required string Content { get; init; }
        [JsonPropertyName("images")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string[]? Images { get; init; }
    }

    private sealed class ChatResponsePayload
    {
        [JsonPropertyName("model")]
        public string? Model { get; set; }
        [JsonPropertyName("message")]
        public ChatMessagePayload? Message { get; set; }
        [JsonPropertyName("done")]
        public bool? Done { get; set; }
    }
}
