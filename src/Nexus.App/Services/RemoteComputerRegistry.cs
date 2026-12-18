using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Nexus.App.Services;

/// <summary>Local registry of remote Windows computers. Does not store credentials.</summary>
public sealed class RemoteComputerRegistry
{
    private readonly string filePath = Path.Combine(AppContext.BaseDirectory, "Reports", "RemoteComputers.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public sealed record RegisteredComputer(string Target, string DisplayName, DateTimeOffset RegisteredAt);

    public IReadOnlyList<RegisteredComputer> GetAll()
    {
        if (!File.Exists(filePath)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<RegisteredComputer>>(File.ReadAllText(filePath))?
                .Where(x => !string.IsNullOrWhiteSpace(x.Target))
                .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? [];
        }
        catch (JsonException) { return []; }
        catch (IOException) { return []; }
    }

    public void Register(string target, string? displayName = null)
    {
        var normalized = NormalizeTarget(target);
        var entries = GetAll().ToList();
        var existing = entries.FindIndex(x => string.Equals(x.Target, normalized, StringComparison.OrdinalIgnoreCase));
        var item = new RegisteredComputer(normalized,
            string.IsNullOrWhiteSpace(displayName) ? normalized : displayName.Trim()[..Math.Min(displayName.Trim().Length, 80)],
            existing >= 0 ? entries[existing].RegisteredAt : DateTimeOffset.UtcNow);
        if (existing >= 0) entries[existing] = item;
        else entries.Add(item);
        Save(entries);
    }

    public bool Remove(string target)
    {
        var normalized = NormalizeTarget(target);
        var entries = GetAll().ToList();
        var removed = entries.RemoveAll(x => string.Equals(x.Target, normalized, StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed) Save(entries);
        return removed;
    }

    private static string NormalizeTarget(string target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Length > 253)
            throw new ArgumentException("Informe um nome de computador válido.", nameof(target));
        var value = target.Trim();
        if (IPAddress.TryParse(value, out _))
            return value;
        value = value.TrimEnd('.');
        if (value.Contains('/') || value.Contains('\\') || value.Contains(' ') || value.Contains(':') ||
            Uri.CheckHostName(value) != UriHostNameType.Dns)
            throw new ArgumentException("Use um nome DNS/NetBIOS ou endereço IP válido, sem protocolo, caminho ou porta.", nameof(target));
        return value;
    }

    private void Save(List<RegisteredComputer> entries)
    {
        var directory = Path.GetDirectoryName(filePath)!;
        Directory.CreateDirectory(directory);
        var temp = filePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(entries, Options), new UTF8Encoding(false));
        File.Move(temp, filePath, true);
    }
}
