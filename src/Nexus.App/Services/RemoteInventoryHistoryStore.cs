using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Nexus.DesktopAgent.Services.Remote;

namespace Nexus.App.Services;

/// <summary>Explicitly saved, per-target remote inventory snapshots. Files remain local to this application.</summary>
public sealed class RemoteInventoryHistoryStore
{
    private const int MaxSnapshotsPerTarget = 20;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string root = Path.Combine(AppContext.BaseDirectory, "Reports", "RemoteHistory");

    private sealed record Snapshot(string Target, DateTimeOffset CollectedAt, JsonElement Inventory);

    public string Save(RemoteInventoryResult result)
    {
        var directory = GetTargetDirectory(result.Target);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"{result.CollectedAt:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
        var snapshot = new Snapshot(result.Target, result.CollectedAt, result.Inventory.Clone());
        File.WriteAllText(path, JsonSerializer.Serialize(snapshot, Options), new UTF8Encoding(false));
        foreach (var old in Directory.EnumerateFiles(directory, "*.json")
                     .OrderByDescending(File.GetLastWriteTimeUtc).Skip(MaxSnapshotsPerTarget))
        {
            try { File.Delete(old); } catch (IOException) { }
        }
        return path;
    }

    public RemoteInventoryResult? GetLatest(string target)
    {
        var directory = GetTargetDirectory(target);
        if (!Directory.Exists(directory)) return null;
        foreach (var path in Directory.EnumerateFiles(directory, "*.json").OrderByDescending(File.GetLastWriteTimeUtc))
        {
            try
            {
                var item = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path));
                if (item is not null && string.Equals(item.Target, target, StringComparison.OrdinalIgnoreCase))
                    return new RemoteInventoryResult(item.Target, item.CollectedAt, item.Inventory.Clone());
            }
            catch (JsonException) { }
            catch (IOException) { }
        }
        return null;
    }

    public static string BuildComparison(RemoteInventoryResult previous, RemoteInventoryResult current)
    {
        if (!string.Equals(previous.Target, current.Target, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("As coletas pertencem a computadores diferentes.");
        static string ReadChild(JsonElement root, string property, string child)
        {
            if (!root.TryGetProperty(property, out var node) || node.ValueKind != JsonValueKind.Object ||
                !node.TryGetProperty(child, out var value)) return "não informado";
            return value.ToString();
        }
        static string ReadRoot(JsonElement root, string property) =>
            root.TryGetProperty(property, out var value) ? value.ToString() : "não informado";
        static int Count(JsonElement root, string property) =>
            root.TryGetProperty(property, out var node) && node.ValueKind == JsonValueKind.Array ? node.GetArrayLength() : 0;

        var lines = new List<string>
        {
            $"Computador: {current.Target}",
            $"Coleta anterior: {previous.CollectedAt:dd/MM/yyyy HH:mm:ss}",
            $"Coleta atual: {current.CollectedAt:dd/MM/yyyy HH:mm:ss}",
            $"Windows build: {ReadChild(previous.Inventory, "OperatingSystem", "BuildNumber")} → {ReadChild(current.Inventory, "OperatingSystem", "BuildNumber")}",
            $"RAM instalada (bytes): {ReadRoot(previous.Inventory, "TotalPhysicalMemoryBytes")} → {ReadRoot(current.Inventory, "TotalPhysicalMemoryBytes")}",
            $"Processadores: {Count(previous.Inventory, "Processors")} → {Count(current.Inventory, "Processors")}",
            $"Discos: {Count(previous.Inventory, "LogicalDisks")} → {Count(current.Inventory, "LogicalDisks")}",
            $"Interfaces de rede: {Count(previous.Inventory, "NetworkAdapters")} → {Count(current.Inventory, "NetworkAdapters")}",
            $"Serviços listados: {Count(previous.Inventory, "Services")} → {Count(current.Inventory, "Services")}",
            $"Programas instalados listados: {Count(previous.Inventory, "InstalledPrograms")} → {Count(current.Inventory, "InstalledPrograms")}",
            $"Processos capturados: {Count(previous.Inventory, "Processes")} → {Count(current.Inventory, "Processes")}",
            "",
            "Comparação resumida de campos e contagens; não representa auditoria completa de alterações."
        };
        return string.Join(Environment.NewLine, lines);
    }

    private string GetTargetDirectory(string target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Length > 253)
            throw new ArgumentException("Nome do destino inválido.", nameof(target));
        var normalized = target.Trim().ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
        return Path.Combine(root, hash);
    }
}
