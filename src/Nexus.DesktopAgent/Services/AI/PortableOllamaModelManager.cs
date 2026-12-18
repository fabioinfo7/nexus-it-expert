using System.Net.Http.Json;
using System.Text.Json;

namespace Nexus.DesktopAgent.Services.AI;

public sealed record OllamaPullProgress(
    string Status,
    long? TotalBytes,
    long? CompletedBytes,
    string? Digest)
{
    public double? Percent => TotalBytes is > 0 && CompletedBytes is not null
        ? Math.Clamp(CompletedBytes.Value * 100d / TotalBytes.Value, 0d, 100d)
        : null;
}

/// <summary>
/// Downloads models through the NEXUS-owned loopback Ollama runtime.
/// The runtime's OLLAMA_MODELS path determines where model files are stored.
/// </summary>
public sealed class PortableOllamaModelManager
{
    private readonly HttpClient _http;

    public PortableOllamaModelManager(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (httpClient.BaseAddress is null || !httpClient.BaseAddress.IsLoopback ||
            httpClient.BaseAddress.Scheme != Uri.UriSchemeHttp)
            throw new ArgumentException("O gerenciador aceita somente o endpoint HTTP loopback do runtime portátil.", nameof(httpClient));
        _http = httpClient;
    }

    public static bool IsValidModelName(string? modelName)
    {
        if (string.IsNullOrWhiteSpace(modelName) || modelName.Length > 128 ||
            modelName.Contains("..", StringComparison.Ordinal) ||
            modelName.Contains("://", StringComparison.Ordinal))
            return false;

        return modelName.All(c => char.IsAsciiLetterOrDigit(c) ||
            c is '_' or '-' or '.' or ':' or '/');
    }

    public async Task PullModelAsync(
        string modelName,
        IProgress<OllamaPullProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsValidModelName(modelName))
            throw new ArgumentException("Nome de modelo inválido. Informe um identificador Ollama, sem URL ou caminho.", nameof(modelName));

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/pull")
        {
            Content = JsonContent.Create(new PullRequest(modelName, false))
        };
        using var response = await _http.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);
        var receivedFinalStatus = false;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(line)) continue;

            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.TryGetProperty("error", out var error))
                throw new InvalidOperationException($"Ollama não conseguiu baixar o modelo: {error.GetString() ?? "erro não especificado"}");

            var status = root.TryGetProperty("status", out var statusElement)
                ? statusElement.GetString() ?? "Em andamento"
                : "Em andamento";
            var total = ReadInt64(root, "total");
            var completed = ReadInt64(root, "completed");
            var digest = root.TryGetProperty("digest", out var digestElement)
                ? digestElement.GetString()
                : null;

            progress?.Report(new OllamaPullProgress(status, total, completed, digest));
            if (string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
                receivedFinalStatus = true;
        }

        if (!receivedFinalStatus)
            throw new InvalidDataException("A conexão terminou antes de o Ollama confirmar a conclusão do download.");
    }

    private static long? ReadInt64(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetInt64(out var number)
            ? number
            : null;

    private sealed record PullRequest(string Name, bool Stream);
}
