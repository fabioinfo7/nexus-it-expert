using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class WindowsAiHardwareScannerTests
{
    [Fact]
    public void Recommend_AlwaysIncludesCompactModel()
    {
        var profile = new AiHardwareProfile("CPU", 4, 4L * 1024 * 1024 * 1024, [], "64-bit");
        var recommendations = WindowsAiHardwareScanner.Recommend(profile);
        Assert.Contains(recommendations, x => x.Model == "llama3.2:1b");
        Assert.DoesNotContain(recommendations, x => x.Model == "qwen2.5:7b");
    }

    [Fact]
    public void Recommend_OffersBalancedModelWhenRamAllows()
    {
        var profile = new AiHardwareProfile("CPU", 8, 16L * 1024 * 1024 * 1024, [], "64-bit");
        var recommendations = WindowsAiHardwareScanner.Recommend(profile);
        Assert.Contains(recommendations, x => x.Model == "qwen2.5:3b");
    }

    [Fact]
    public void Recommend_DoesNotAssumeGpuMemoryWhenUnknown()
    {
        var profile = new AiHardwareProfile("CPU", 8, 16L * 1024 * 1024 * 1024,
            [new AiGpuInfo("GPU", null, null)], "64-bit");
        Assert.DoesNotContain(WindowsAiHardwareScanner.Recommend(profile), x => x.Model == "qwen2.5:7b");
    }

    [Fact]
    public void Recommend_OffersAdvancedModelOnlyWithAtLeastFourGbVram()
    {
        var profile = new AiHardwareProfile("CPU", 8, 16L * 1024 * 1024 * 1024,
            [new AiGpuInfo("GPU", 4L * 1024 * 1024 * 1024, "driver")], "64-bit");
        Assert.Contains(WindowsAiHardwareScanner.Recommend(profile), x => x.Model == "qwen2.5:7b");
    }

    [Fact]
    public void Recommend_DoesNotOfferAdvancedModelWithInsufficientVram()
    {
        var profile = new AiHardwareProfile("CPU", 8, 16L * 1024 * 1024 * 1024,
            [new AiGpuInfo("GPU", 3L * 1024 * 1024 * 1024, "driver")], "64-bit");
        Assert.DoesNotContain(WindowsAiHardwareScanner.Recommend(profile), x => x.Model == "qwen2.5:7b");
    }
}
