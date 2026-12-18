using System.IO;
using System.Text;
using System.Text.Json;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.App.Services;

/// <summary>Stores the latest explicit TCP endpoint probe per remote computer. No credentials are stored.</summary>
public sealed class RemoteComputerStatusStore
{
    private readonly string filePath = Path.Combine(AppContext.BaseDirectory, "Reports", "RemoteComputerStatus.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public sealed record ComputerStatus(string Target, bool TcpReachable, DateTimeOffset CheckedAt, string Message);

    public IReadOnlyList<ComputerStatus> GetAll()
    {
        if (!File.Exists(filePath)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<ComputerStatus>>(File.ReadAllText(filePath))?
                .Where(x => !string.IsNullOrWhiteSpace(x.Target))
                .OrderBy(x => x.Target, StringComparer.OrdinalIgnoreCase).ToArray() ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    public ComputerStatus? Get(string target) => GetAll().FirstOrDefault(x =>
        string.Equals(x.Target, target, StringComparison.OrdinalIgnoreCase));

    public void Save(string target, bool tcpReachable, string message)
    {
        var normalized = RemoteEndpointProbe.NormalizeAndValidateTarget(target);
        var entries = GetAll().Where(x => !string.Equals(x.Target, normalized, StringComparison.OrdinalIgnoreCase)).ToList();
        var safeMessage = string.IsNullOrWhiteSpace(message) ? "Sem detalhes fornecidos." : message.Length > 500 ? message[..500] : message;
        entries.Add(new ComputerStatus(normalized, tcpReachable, DateTimeOffset.UtcNow, safeMessage));
        var directory = Path.GetDirectoryName(filePath)!;
        Directory.CreateDirectory(directory);
        var temporary = filePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(entries, Options), new UTF8Encoding(false));
        File.Move(temporary, filePath, true);
    }
}
