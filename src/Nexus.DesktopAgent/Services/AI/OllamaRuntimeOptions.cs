namespace Nexus.DesktopAgent.Services.AI;

/// <summary>Configuration for a local Ollama endpoint. Remote hosts are intentionally rejected.</summary>
public sealed record OllamaRuntimeOptions
{
    public Uri BaseAddress { get; init; } = new("http://127.0.0.1:11434/");
    public string Model { get; init; } = string.Empty;
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(90);

    public void Validate()
    {
        if (BaseAddress is null ||
            !string.Equals(BaseAddress.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
            !BaseAddress.IsLoopback ||
            !string.IsNullOrEmpty(BaseAddress.UserInfo) ||
            BaseAddress.AbsolutePath != "/")
            throw new ArgumentException(
                "O endpoint Ollama deve ser HTTP local (localhost/loopback), sem credenciais ou caminho adicional.",
                nameof(BaseAddress));

        if (RequestTimeout < TimeSpan.FromSeconds(5) || RequestTimeout > TimeSpan.FromMinutes(10))
            throw new ArgumentOutOfRangeException(
                nameof(RequestTimeout), "O timeout deve estar entre 5 segundos e 10 minutos.");

        if (!string.IsNullOrWhiteSpace(Model) && (Model.Length > 128 || Model.Any(char.IsControl)))
            throw new ArgumentException("O nome do modelo é inválido.", nameof(Model));
    }
}
