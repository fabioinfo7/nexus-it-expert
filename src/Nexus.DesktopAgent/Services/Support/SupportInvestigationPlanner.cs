namespace Nexus.DesktopAgent.Services.Support;

public sealed record SupportPrecheck(
    string Id,
    string Description,
    string Kind,
    bool RequiredBeforeAnyRepair,
    string Status);

public sealed record SupportEvidenceRequest(
    string Id,
    string Description,
    string CollectionScope);

public sealed record SupportInvestigationPlan(
    string ProcedureId,
    string ProcedureTitle,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> ClarifyingQuestions,
    IReadOnlyList<SupportPrecheck> Prechecks,
    IReadOnlyList<SupportEvidenceRequest> EvidenceRequests,
    IReadOnlyList<string> SafetyNotes,
    string ExecutionStatus);

/// <summary>Builds a plan only. It does not perform checks or change the machine.</summary>
public sealed class SupportInvestigationPlanner
{
    private readonly SupportProcedureCatalog catalog;

    public SupportInvestigationPlanner(SupportProcedureCatalog? supportCatalog = null) =>
        catalog = supportCatalog ?? new SupportProcedureCatalog();

    public SupportInvestigationPlan? CreatePlan(string symptom)
    {
        var match = catalog.FindMatches(symptom, 1).FirstOrDefault();
        if (match is null)
            return null;

        var procedure = match.Procedure;
        var prechecks = new[]
        {
            new SupportPrecheck("confirm-scope",
                "Confirmar o computador afetado, usuário impactado e se o problema é individual ou geral.",
                "UserConfirmation", true, "NotRun"),
            new SupportPrecheck("confirm-symptom",
                "Confirmar sintoma, horário aproximado, frequência e mensagem/código de erro.",
                "UserConfirmation", true, "NotRun"),
            new SupportPrecheck("recent-changes",
                "Registrar atualizações, instalações ou mudanças recentes relacionadas ao início do problema.",
                "UserConfirmation", true, "NotRun"),
            new SupportPrecheck("review-evidence",
                "Revisar evidências coletadas e remover informações pessoais antes de compartilhá-las.",
                "PrivacyReview", true, "NotRun"),
            new SupportPrecheck("backup-and-impact",
                "Antes de qualquer reparo futuro, avaliar impacto, janela de manutenção e possibilidade de backup/retorno.",
                "SafetyReview", true, "NotRun")
        };

        var evidence = procedure.EvidenceToCollect.Select((description, index) =>
            new SupportEvidenceRequest($"evidence-{index + 1}", description, procedure.Id)).ToArray();

        return new SupportInvestigationPlan(
            procedure.Id,
            procedure.Title,
            DateTimeOffset.UtcNow,
            procedure.ClarifyingQuestions,
            prechecks,
            evidence,
            [
                "Este plano não executa as pré-checagens; todos os estados permanecem NotRun.",
                "Nenhuma alteração, reparo, instalação, reinicialização ou comando é executado.",
                "A correspondência de sintomas é triagem inicial, não diagnóstico confirmado.",
                "A coleta de evidências é local; revise dados antes de compartilhá-los."
            ],
            "PlanOnly");
    }
}
