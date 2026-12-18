using System.Text.Json;
using Nexus.App.Services;
using Xunit;

namespace Nexus.DesktopAgent.Tests;

public sealed class RemoteQueryAuditStoreTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "NexusAuditTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Record_AppendsSuccessfulQueryWithoutCollectedSensitiveContent()
    {
        var path = Path.Combine(directory, "audit.jsonl");
        var store = new RemoteQueryAuditStore(path);

        store.Record("pc01.example", "remote_services_processes_read", true, 42, 18);

        var line = File.ReadAllText(path).Trim();
        using var document = JsonDocument.Parse(line);
        var root = document.RootElement;
        Assert.Equal("pc01.example", root.GetProperty("Target").GetString());
        Assert.Equal("success", root.GetProperty("Outcome").GetString());
        Assert.Equal(42, root.GetProperty("ServiceCount").GetInt32());
        Assert.Equal(18, root.GetProperty("ProcessCount").GetInt32());
        Assert.False(root.TryGetProperty("Password", out _));
        Assert.False(root.TryGetProperty("ProcessArguments", out _));
        Assert.DoesNotContain("secret", line, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Record_AppendsFailureUsingOnlyControlledFailureCode()
    {
        var path = Path.Combine(directory, "audit.jsonl");
        var store = new RemoteQueryAuditStore(path);

        store.Record("pc01.example", "remote_services_processes_read", false, failureCode: "access_denied");

        using var document = JsonDocument.Parse(File.ReadAllText(path).Trim());
        Assert.Equal("failure", document.RootElement.GetProperty("Outcome").GetString());
        Assert.Equal("access_denied", document.RootElement.GetProperty("FailureCode").GetString());
    }

    [Fact]
    public void Record_RejectsInvalidTargetAndOperation()
    {
        var store = new RemoteQueryAuditStore(Path.Combine(directory, "audit.jsonl"));
        Assert.Throws<ArgumentException>(() => store.Record("https://pc01/path", "query", true));
        Assert.Throws<ArgumentException>(() => store.Record("pc01.example", "query;Remove-Item", true));
    }

    [Fact]
    public void Record_AppendsMultipleEntriesAsSeparateJsonLines()
    {
        var path = Path.Combine(directory, "audit.jsonl");
        var store = new RemoteQueryAuditStore(path);
        store.Record("pc01.example", "remote_services_processes_read", true, 1, 2);
        store.Record("pc02.example", "remote_services_processes_read", false, failureCode: "timeout");

        Assert.Equal(2, File.ReadAllLines(path).Length);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
