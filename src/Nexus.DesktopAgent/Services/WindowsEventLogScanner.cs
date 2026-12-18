using System.Diagnostics;
using System.Security;
using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

/// <summary>
/// Reads a bounded sample of recent warning and error events. Event messages may contain
/// usernames, paths, device names or other sensitive details; reports remain local.
/// </summary>
public sealed class WindowsEventLogScanner
{
    private static readonly string[] LogNames = ["System", "Application"];
    private static readonly TimeSpan Lookback = TimeSpan.FromDays(7);
    private const int MaxEventsPerLog = 75;
    private const int MaxMessageLength = 2000;

    public IReadOnlyList<EventLogRecordInfo> CollectRecentWarningsAndErrors()
    {
        var cutoff = DateTime.Now.Subtract(Lookback);
        var results = new List<EventLogRecordInfo>();

        foreach (var logName in LogNames)
        {
            try
            {
                using var log = new EventLog(logName);
                var entries = log.Entries;
                var collected = 0;

                for (var index = entries.Count - 1; index >= 0 && collected < MaxEventsPerLog; index--)
                {
                    try
                    {
                        var entry = entries[index];
                        if (entry.TimeGenerated < cutoff)
                            break;

                        if (entry.EntryType is not (EventLogEntryType.Error or EventLogEntryType.Warning))
                            continue;

                        var message = entry.Message ?? string.Empty;
                        if (message.Length > MaxMessageLength)
                            message = message[..MaxMessageLength] + " [mensagem truncada]";

                        results.Add(new EventLogRecordInfo(
                            logName,
                            new DateTimeOffset(entry.TimeGenerated),
                            entry.EntryType.ToString(),
                            entry.InstanceId,
                            entry.Source ?? "Origem desconhecida",
                            message));
                        collected++;
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or SecurityException)
                    {
                        // Um evento que falha ao ser lido não interrompe a coleta do restante.
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or SecurityException or IOException)
            {
                // Um log indisponível não impede a leitura do outro.
            }
        }

        return results.OrderByDescending(x => x.TimeGenerated).ToArray();
    }
}
