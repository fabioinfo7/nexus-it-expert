using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services;

/// <summary>
/// Produces transparent, evidence-backed diagnostic hypotheses from collected inventory.
/// This component is read-only and never attempts a repair.
/// </summary>
public sealed class DiagnosticCore
{
    private const int RepeatedErrorThreshold = 3;
    private static readonly HashSet<long> ServiceControlFailureEventIds =
    [
        7000, 7001, 7009, 7011, 7023, 7024, 7031, 7034
    ];

    public IReadOnlyList<DiagnosticFinding> Analyze(
        IReadOnlyList<StartupEntryInfo> startupEntries,
        IReadOnlyList<ScheduledTaskInfo> scheduledTasks,
        IReadOnlyList<DriverInfo> drivers,
        IReadOnlyList<EventLogRecordInfo> recentEvents,
        IReadOnlyList<ServiceInfo>? services = null)
    {
        var findings = new List<DiagnosticFinding>();
        AnalyzeStartupEntries(startupEntries, findings);
        AnalyzeScheduledTasks(scheduledTasks, findings);
        AnalyzeDrivers(drivers, findings);
        AnalyzeRepeatedErrors(recentEvents, findings);
        AnalyzeServiceFailures(services ?? [], recentEvents, findings);

        return findings
            .OrderByDescending(x => SeverityRank(x.Severity))
            .ThenBy(x => x.Code, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static void AnalyzeStartupEntries(
        IEnumerable<StartupEntryInfo> entries,
        ICollection<DiagnosticFinding> findings)
    {
        foreach (var entry in entries)
        {
            if (!TryGetExplicitExecutablePath(entry.Command, out var executablePath))
                continue;

            var expandedPath = Environment.ExpandEnvironmentVariables(executablePath);
            if (File.Exists(expandedPath))
                continue;

            findings.Add(new DiagnosticFinding(
                "STARTUP-EXECUTABLE-MISSING",
                "Warning",
                $"Executável de inicialização não encontrado: {entry.Name}",
                $"A entrada de inicialização em {entry.Scope} referencia o caminho '{executablePath}', que não foi encontrado. Isso pode ser uma desinstalação incompleta, caminho removido ou unidade indisponível.",
                "Confirme se o programa ainda é necessário e se o caminho/unidade está disponível. Não remova a entrada sem identificar sua finalidade.",
                [$"{entry.RegistryKeyPath} — {entry.Name}", $"Comando registrado: {entry.Command}"],
                "Medium"));
        }
    }

    private static bool TryGetExplicitExecutablePath(string command, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(command))
            return false;

        var value = command.Trim();
        if (value.StartsWith('"'))
        {
            var closingQuote = value.IndexOf('"', 1);
            if (closingQuote <= 1)
                return false;

            path = value[1..closingQuote];
            return Path.IsPathFullyQualified(path) &&
                   (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".com", StringComparison.OrdinalIgnoreCase));
        }

        var firstToken = value.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstToken) ||
            !Path.IsPathFullyQualified(firstToken) ||
            !(firstToken.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
              firstToken.EndsWith(".com", StringComparison.OrdinalIgnoreCase)))
            return false;

        path = firstToken;
        return true;
    }

    private static void AnalyzeScheduledTasks(
        IEnumerable<ScheduledTaskInfo> tasks,
        ICollection<DiagnosticFinding> findings)
    {
        foreach (var task in tasks.Where(x => !x.DefinitionFilePresent))
        {
            findings.Add(new DiagnosticFinding(
                "TASK-DEFINITION-FILE-MISSING",
                "Warning",
                $"Arquivo de definição de tarefa não encontrado: {task.TaskPath}",
                "O cache do Agendador contém um identificador para esta tarefa, mas o arquivo correspondente não foi localizado. O cache pode estar desatualizado; isso não confirma corrupção nem falha de execução.",
                "Verifique a tarefa no Agendador de Tarefas do Windows antes de tomar qualquer ação.",
                [$"Tarefa: {task.TaskPath}", $"Identificador: {task.TaskId ?? "não informado"}"],
                "Low"));
        }
    }

    private static void AnalyzeDrivers(
        IEnumerable<DriverInfo> drivers,
        ICollection<DiagnosticFinding> findings)
    {
        foreach (var driver in drivers.Where(x => x.IsSigned == false))
        {
            findings.Add(new DiagnosticFinding(
                "DRIVER-UNSIGNED",
                "Warning",
                $"Driver sem assinatura identificada: {driver.DeviceName}",
                "O inventário WMI informou IsSigned=false. Isso merece revisão, mas não prova que o driver seja malicioso ou esteja causando um problema.",
                "Confira o fabricante, a origem, a compatibilidade e o Gerenciador de Dispositivos. Não remova nem atualize o driver automaticamente.",
                [$"Dispositivo: {driver.DeviceName}", $"Fabricante: {driver.Manufacturer ?? "não informado"}", $"Versão: {driver.DriverVersion ?? "não informada"}", $"INF: {driver.InfName ?? "não informado"}", $"ID: {driver.DeviceId ?? "não informado"}"],
                "Low"));
        }
    }

    private static void AnalyzeRepeatedErrors(
        IEnumerable<EventLogRecordInfo> events,
        ICollection<DiagnosticFinding> findings)
    {
        var groups = events
            .Where(x => string.Equals(x.EntryType, "Error", StringComparison.OrdinalIgnoreCase))
            .GroupBy(x => new { x.LogName, x.Source, x.EventId });

        foreach (var group in groups.Where(x => x.Count() >= RepeatedErrorThreshold))
        {
            var samples = group.OrderByDescending(x => x.TimeGenerated).Take(3).ToArray();
            findings.Add(new DiagnosticFinding(
                "EVENT-REPEATED-ERROR",
                "Warning",
                $"Erros recorrentes no log {group.Key.LogName}: {group.Key.Source} (ID {group.Key.EventId})",
                $"Foram encontrados {group.Count()} eventos de erro com a mesma origem e ID na amostra recente. A recorrência justifica investigação, mas não estabelece a causa do problema.",
                "Analise os detalhes e o horário dos eventos e correlacione-os com sintomas relatados e alterações recentes.",
                samples.Select(x => $"{x.TimeGenerated:O} — {x.LogName}/{x.Source} — ID {x.EventId}: {Truncate(x.Message, 240)}").ToArray(),
                "Medium"));
        }
    }

    private static void AnalyzeServiceFailures(
        IEnumerable<ServiceInfo> services,
        IReadOnlyList<EventLogRecordInfo> events,
        ICollection<DiagnosticFinding> findings)
    {
        var cutoff = DateTimeOffset.Now.AddHours(-24);

        foreach (var service in services.Where(x =>
                     string.Equals(x.StartupType, "Automatic", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(x.RuntimeStatus, "Stopped", StringComparison.OrdinalIgnoreCase)))
        {
            var serviceEvents = events
                .Where(x =>
                    string.Equals(x.LogName, "System", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.Source, "Service Control Manager", StringComparison.OrdinalIgnoreCase) &&
                    ServiceControlFailureEventIds.Contains(x.EventId) &&
                    x.TimeGenerated >= cutoff &&
                    MessageMentionsService(x.Message, service))
                .OrderByDescending(x => x.TimeGenerated)
                .Take(3)
                .ToArray();

            if (serviceEvents.Length == 0)
                continue;

            var serviceLabel = service.DisplayName ?? service.Name;
            findings.Add(new DiagnosticFinding(
                "SERVICE-START-FAILURE-CORRELATED",
                "Warning",
                $"Possível falha recente relacionada ao serviço {serviceLabel}",
                $"O serviço está configurado para inicialização automática e foi encontrado parado na coleta. Também existem eventos recentes do Service Control Manager que mencionam esse serviço. A correlação temporal e textual justifica investigação, mas não prova que o estado atual seja causado por esses eventos.",
                "Confira os detalhes dos eventos, dependências, conta de serviço e caminho do executável. Não altere nem reinicie o serviço sem avaliar o impacto.",
                new[]
                {
                    $"Serviço: {service.Name} ({serviceLabel})",
                    $"Inicialização: {service.StartupType}; estado observado: {service.RuntimeStatus}",
                    $"Registro: {service.RegistryKeyPath}"
                }.Concat(serviceEvents.Select(x =>
                    $"{x.TimeGenerated:O} — ID {x.EventId}: {Truncate(x.Message, 240)}")).ToArray(),
                "Medium"));
        }
    }

    private static bool MessageMentionsService(string message, ServiceInfo service)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        return message.Contains(service.Name, StringComparison.OrdinalIgnoreCase) ||
               (!string.IsNullOrWhiteSpace(service.DisplayName) &&
                message.Contains(service.DisplayName, StringComparison.OrdinalIgnoreCase));
    }

    private static string Truncate(string value, int maximumLength) =>
        value.Length <= maximumLength ? value : value[..maximumLength] + "…";

    private static int SeverityRank(string severity) => severity switch
    {
        "Critical" => 3,
        "Warning" => 2,
        "Info" or "Informational" => 1,
        _ => 0
    };
}
