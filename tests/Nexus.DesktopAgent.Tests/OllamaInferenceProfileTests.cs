using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class OllamaInferenceProfileTests
{
    [Fact]
    public void Create_UsesEconomicalProfileForLowMemorySystems()
    {
        var hardware = new AiHardwareProfile("CPU", 8, 4L * 1024 * 1024 * 1024, [], "64-bit");
        var profile = OllamaInferenceProfile.Create(hardware);
        Assert.Equal(2048, profile.ContextTokens);
        Assert.Equal(2, profile.CpuThreads);
        Assert.Equal("Econômico", profile.PerformanceMode);
    }

    [Fact]
    public void Create_UsesBalancedProfileForMidrangeMemory()
    {
        var hardware = new AiHardwareProfile("CPU", 4, 12L * 1024 * 1024 * 1024, [], "64-bit");
        var profile = OllamaInferenceProfile.Create(hardware);
        Assert.Equal(4096, profile.ContextTokens);
        Assert.Equal(4, profile.CpuThreads);
    }

    [Fact]
    public void Create_UsesLargerContextButLeavesGpuOffloadAutomatic()
    {
        var hardware = new AiHardwareProfile("CPU", 12, 32L * 1024 * 1024 * 1024,
            [new AiGpuInfo("GPU", 6L * 1024 * 1024 * 1024, "driver")], "64-bit");
        var profile = OllamaInferenceProfile.Create(hardware);
        Assert.Equal(8192, profile.ContextTokens);
        Assert.Equal(8, profile.CpuThreads);
        Assert.Equal("Automático pelo Ollama", profile.GpuStrategy);
    }

    [Fact]
    public void Validate_RejectsUnsafeContextAndThreadValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OllamaInferenceProfile(256, 4, "x", "auto", "x").Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new OllamaInferenceProfile(4096, 64, "x", "auto", "x").Validate());
    }
}
