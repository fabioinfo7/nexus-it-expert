using Nexus.DesktopAgent.Services.AI;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class PortableOllamaRuntimeManagerTests
{
    [Fact]
    public void Layout_UsesOnlyApplicationDirectory()
    {
        var manager = new PortableOllamaRuntimeManager(Path.Combine(Path.GetTempPath(), "NEXUS-Portable-Test"));

        Assert.EndsWith(Path.Combine("Runtime", "Ollama", "ollama.exe"), manager.Layout.RuntimeExecutable);
        Assert.EndsWith(Path.Combine("Data", "AI", "Models"), manager.Layout.ModelsDirectory);
        Assert.StartsWith(manager.Layout.RootDirectory, manager.Layout.ModelsDirectory, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Layout_ResolvesApplicationDirectoryToAbsolutePath()
    {
        var manager = new PortableOllamaRuntimeManager("NEXUS-Test");

        Assert.True(Path.IsPathFullyQualified(manager.Layout.RootDirectory));
        Assert.StartsWith(manager.Layout.RootDirectory, manager.Layout.RuntimeExecutable, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Constructor_RejectsBlankApplicationDirectory()
    {
        Assert.Throws<ArgumentException>(() => new PortableOllamaRuntimeManager(" "));
    }
}
