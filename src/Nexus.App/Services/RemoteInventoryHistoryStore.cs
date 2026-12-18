using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.App.Services;

/// <summary>Stores explicitly saved remote inventory snapshots locally, partitioned by target.</summary>
public sealed class RemoteInventoryHistoryStore
{
    private readonly string root = Path.Combine(AppContext.BaseDirectory, "Reports", "RemoteHistory");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Save(RemoteInventoryResult inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        var directory = GetTargetDirectory(inventory.Target);
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"{inventory.CollectedAt.UtcDateTime:yyyyMMddTHHmmssfffZ}.json");
        File.WriteAllText(file, JsonSerializer.Serialize(inventory, Options), new UTF8Encoding(false));
        var files = new DirectoryInfo(directory).GetFiles("*.json")
            .OrderByDescending(x => x.LastWriteTimeUtc).Skip(20).ToArray();
        foreach (var old in files) old.Delete();
        return file;
    }

    public RemoteInventoryResult? GetLatest(string target) => GetSnapshots(target).FirstOrDefault();

    public RemoteInventoryResult? GetLatestBefore(string target, DateTimeOffset collectedAt) =>
        GetSnapshots(target).FirstOrDefault(x => x.CollectedAt < collectedAt);

    public IReadOnlyList<RemoteInventoryResult> GetHistory(string target) => GetSnapshots(target);

    private IReadOnlyList<RemoteInventoryResult> GetSnapshots(string target)
    {
        var directory = GetTargetDirectory(target);
        if (!Directory.Exists(directory)) return [];
        var snapshots = new List<RemoteInventoryResult>();
        foreach (var file in Directory.GetFiles(directory, "*.json"))
        {
            try
            {
                var value = JsonSerializer.Deserialize<RemoteInventoryResult>(File.ReadAllText(file));
                if (value is not null && string.Equals(value.Target, target, StringComparison.OrdinalIgnoreCase))
                    snapshots.Add(value);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        }
        return snapshots.OrderByDescending(x => x.CollectedAt).ToArray();
    }

    private string GetTargetDirectory(string target)
    {
        var normalized = RemoteEndpointProbe.NormalizeAndValidateTarget(target).ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        return Path.Combine(root, hash);
    }

    public static string BuildComparison(RemoteInventoryResult previous, RemoteInventoryResult current)
    {
        var a = previous.Inventory;
        var b = current.Inventory;
        var lines = new List<string>
        {
            $"Comparação de {current.Target}",
            $"Anterior: {previous.CollectedAt:dd/MM/yyyy HH:mm:ss}  |  Atual: {current.CollectedAt:dd/MM/yyyy HH:mm:ss}",
            $"Windows: {Read(a, "OperatingSystem", "BuildNumber")} → {Read(b, "OperatingSystem", "BuildNumber")}",
            $"RAM: {Read(a, "TotalPhysicalMemoryBytes")} → {Read(b, "TotalPhysicalMemoryBytes")} bytes",
            $"Processadores: {Count(a, "Processors")} → {Count(b, "Processors")}",
            $"Discos: {Count(a, "LogicalDisks")} → {Count(b, "LogicalDisks")}",
            $"Adaptadores: {Count(a, "NetworkAdapters")} → {Count(b, "NetworkAdapters")}",
            $"Serviços: {Count(a, "Services")} → {Count(b, "Services")}",
            $"Programas: {Count(a, "InstalledPrograms")} → {Count(b, "InstalledPrograms")}",
            $"Processos: {Count(a, "Processes")} → {Count(b, "Processes")}",
            $"Eventos críticos/erros/avisos (7 dias): {Count(a, "RecentEvents")} → {Count(b, "RecentEvents")}",
            "Resumo de contagens e campos selecionados; não substitui auditoria detalhada."
        };
        return string.Join(Environment.NewLine, lines);
    }

    private static string Read(JsonElement root, params string[] path)
    {
        var current = root;
        foreach (var part in path)
        {
            if (current.ValueKind != JsonValueKind.Object ||
                !current.TryGetProperty(part, out current)) return "não informado";
        }
        return current.ValueKind == JsonValueKind.String ? current.GetString() ?? "não informado" : current.ToString();
    }

    private static int Count(JsonElement root, string property) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.Array ? value.GetArrayLength() : 0;
}
