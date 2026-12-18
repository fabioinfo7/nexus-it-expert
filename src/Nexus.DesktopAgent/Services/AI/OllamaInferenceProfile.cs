namespace Nexus.DesktopAgent.Services.AI;

/// <summary>Conservative inference settings derived from detected hardware. Ollama retains automatic GPU offload.</summary>
public sealed record OllamaInferenceProfile(int ContextTokens, int CpuThreads, string PerformanceMode, string GpuStrategy, string Rationale)
{
    public static OllamaInferenceProfile SafeDefault { get; } =
        new(4096, Math.Clamp(Environment.ProcessorCount, 1, 4), "Equilibrado", "Automático pelo Ollama",
            "Configuração padrão conservadora; a distribuição do trabalho entre CPU e GPU fica a cargo do runtime.");

    public static OllamaInferenceProfile Create(AiHardwareProfile hardware)
    {
        ArgumentNullException.ThrowIfNull(hardware);
        var ramGb = hardware.TotalMemoryGb;
        var threads = Math.Clamp(hardware.LogicalProcessors, 1, 8);
        if (ramGb < 8)
            return new OllamaInferenceProfile(2048, Math.Min(threads, 2), "Econômico", "Automático pelo Ollama",
                "Pouca RAM detectada: contexto reduzido e limite de threads para preservar recursos do Windows.");
        if (ramGb < 16)
            return new OllamaInferenceProfile(4096, Math.Min(threads, 4), "Equilibrado", "Automático pelo Ollama",
                "Memória intermediária: contexto moderado e até quatro threads para equilibrar resposta e uso do computador.");
        return new OllamaInferenceProfile(8192, Math.Min(threads, 8), "Desempenho", "Automático pelo Ollama",
            "Memória suficiente para contexto maior; o runtime decide automaticamente o offload compatível para GPU.");
    }

    public void Validate()
    {
        if (ContextTokens is < 512 or > 16384)
            throw new ArgumentOutOfRangeException(nameof(ContextTokens), "O contexto deve ficar entre 512 e 16.384 tokens.");
        if (CpuThreads is < 1 or > 32)
            throw new ArgumentOutOfRangeException(nameof(CpuThreads), "O número de threads deve ficar entre 1 e 32.");
        if (string.IsNullOrWhiteSpace(PerformanceMode) || string.IsNullOrWhiteSpace(GpuStrategy) || string.IsNullOrWhiteSpace(Rationale))
            throw new ArgumentException("O perfil de inferência precisa conter modo, estratégia de GPU e justificativa.");
    }
}
