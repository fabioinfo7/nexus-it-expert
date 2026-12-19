using Nexus.DesktopAgent.Models;

namespace Nexus.DesktopAgent.Services.Support;

public sealed record ProbableCause(
    string Code, string Title, string Priority, string Confidence, string Explanation,
    string Recommendation, IReadOnlyList<string> Evidence);

/// <summary>Turns event metadata patterns into cautious, explainable troubleshooting hypotheses.</summary>
public static class FailureCorrelationAnalyzer
{
    private static readonly TimeSpan CorrelationWindow = TimeSpan.FromMinutes(15);

    public static IReadOnlyList<ProbableCause> Analyze(IReadOnlyList<ApplicationFailurePattern> patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        var results = new List<ProbableCause>();

        foreach (var pattern in patterns)
        {
            var (code, title, confidence, explanation, recommendation) = pattern.Category switch
            {
                "Falha de Outlook/Office" => ("OUTLOOK_APP_FAILURE", "Falha no Outlook ou Microsoft Office", "Medium",
                    "Há eventos de falha associados ao Outlook/Office. Os metadados não identificam, por si só, o suplemento ou arquivo responsável.",
                    "Verifique se o problema ocorre no Outlook em modo seguro, revise suplementos recentemente instalados e confirme atualizações do Office. Não remova suplementos sem autorização."),
                "Falha de aplicativo" => ("APPLICATION_CRASH", "Aplicativo encerrando ou travando", "Medium",
                    "Foram encontrados eventos de falha de aplicativo/.NET/Windows Error Reporting. O nome do módulo ou a exceção não foi analisado.",
                    "Confirme o aplicativo e horário afetados, verifique atualizações recentes e consulte os detalhes do evento no Visualizador de Eventos local."),
                "Falha de serviço do Windows" => ("WINDOWS_SERVICE_FAILURE", "Serviço do Windows falhando", "Medium",
                    "Os eventos indicam falha ao iniciar, parar ou responder em um serviço. O serviço específico precisa ser identificado no evento original.",
                    "Identifique o nome do serviço no evento original e confira dependências, conta de logon e caminho do executável antes de qualquer alteração."),
                "Possível problema de armazenamento" => ("STORAGE_EVENT_SIGNAL", "Sinal de problema no armazenamento", "Low",
                    "Há eventos de provedores de disco, NTFS ou controladores de armazenamento. Isso pode indicar timeout, erro de I/O ou inconsistência, mas não confirma falha física.",
                    "Faça backup dos dados importantes e verifique SMART/diagnóstico do fabricante, cabos/conexões e eventos de disco. Evite testes destrutivos."),
                _ => ("WINDOWS_FAILURE_PATTERN", "Padrão de falha do Windows", "Low",
                    "Foi encontrado um padrão de eventos conhecido, mas ainda sem contexto suficiente para atribuir uma causa.",
                    "Compare os horários dos eventos com o início do problema e investigue o componente indicado pela origem.")
            };

            var priority = pattern.Severity.Equals("High", StringComparison.OrdinalIgnoreCase) || pattern.Count >= 10
                ? "Alta"
                : pattern.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase) || pattern.Count >= 3
                    ? "Média" : "Baixa";
            results.Add(new ProbableCause(code, title, priority, confidence,
                $"{explanation} Ocorrências: {pattern.Count}; IDs: {string.Join(", ", pattern.EventIds)}; intervalo: {pattern.FirstSeen:O} a {pattern.LastSeen:O}.",
                recommendation,
                [$"Categoria: {pattern.Category}", $"IDs: {string.Join(", ", pattern.EventIds)}", $"Origens: {string.Join(", ", pattern.Sources)}"]));
        }

        var app = patterns.Where(x => x.Category is "Falha de aplicativo" or "Falha de Outlook/Office").ToArray();
        var service = patterns.FirstOrDefault(x => x.Category == "Falha de serviço do Windows");
        if (service is not null && app.Any(x => IntervalsOverlapWithin(x, service, CorrelationWindow)))
        {
            var related = app.Where(x => IntervalsOverlapWithin(x, service, CorrelationWindow)).ToArray();
            results.Add(new ProbableCause("APP_SERVICE_TIME_CORRELATION",
                "Falhas de aplicativo próximas a falhas de serviço", "Baixa", "Low",
                "Eventos de aplicativo e de serviço ocorreram dentro de uma janela de 15 minutos. A proximidade temporal é uma pista para investigação, não prova que um causou o outro.",
                "Compare os horários exatos, identifique o serviço citado no evento original e verifique se o aplicativo depende dele. Não reinicie serviços nem altere configurações automaticamente.",
                related.Select(x => $"{x.Category}: {x.FirstSeen:O}–{x.LastSeen:O}")
                    .Append($"Falha de serviço: {service.FirstSeen:O}–{service.LastSeen:O}").ToArray()));
        }

        return results.OrderByDescending(x => x.Priority == "Alta")
            .ThenByDescending(x => x.Priority == "Média")
            .ThenByDescending(x => x.Confidence == "Medium")
            .ThenBy(x => x.Title, StringComparer.Ordinal).ToArray();
    }

    private static bool IntervalsOverlapWithin(ApplicationFailurePattern a, ApplicationFailurePattern b, TimeSpan window) =>
        a.FirstSeen <= b.LastSeen + window && b.FirstSeen <= a.LastSeen + window;
}
