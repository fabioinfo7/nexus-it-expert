using System.Text.Json;
using Nexus.DesktopAgent.Services.Tools;

namespace Nexus.DesktopAgent.Services.Repairs;

public sealed record RepairRequest(string OperationId, string TargetId, JsonElement Arguments);
public sealed record RepairPreflight(string Id, string Description, string Status);
public sealed record RepairPlan(string PlanId, string OperationId, string Title, string TargetId, string Impact,
    ToolRiskLevel RiskLevel, IReadOnlyList<RepairPreflight> PreflightChecks, IReadOnlyList<string> ValidationSteps,
    string ExecutionMode, bool RequiresExplicitApproval, bool IsExecutable);

public sealed class RepairPlanBuilder
{
    public RepairPlan Build(RepairRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.TargetId) || request.TargetId.Length > 256)
            throw new ArgumentException("O alvo é obrigatório e deve ter até 256 caracteres.", nameof(request));

        var (title, impact, checks, validation) = request.OperationId switch
        {
            "restart_service" => BuildRestartService(request.Arguments),
            "flush_dns_cache" => BuildNoArgumentOperation(request.Arguments,
                "Limpar cache DNS", "O cache DNS local será limpo; consultas seguintes precisarão ser refeitas.",
                [("network", "Confirmar conectividade de rede"), ("dns_activity", "Verificar consultas DNS em andamento")],
                ["Consultar novamente a resolução do nome afetado", "Verificar eventos DNS recentes"]),
            "repair_system_files" => BuildNoArgumentOperation(request.Arguments,
                "Verificar e reparar arquivos do Windows", "Pode consumir CPU e disco por vários minutos; reparos podem modificar arquivos protegidos do sistema.",
                [("disk_space", "Verificar espaço livre no disco do sistema"), ("maintenance", "Verificar manutenção ou atualização em andamento"), ("storage", "Verificar integridade do armazenamento")],
                ["Verificar o código de saída da ferramenta nativa", "Executar nova verificação de integridade", "Comparar evidências antes e depois"]),
            _ => throw new ArgumentException("Operação de reparo não cadastrada.", nameof(request))
        };

        return new RepairPlan(Guid.NewGuid().ToString("N"), request.OperationId, title, request.TargetId.Trim(),
            impact, ToolRiskLevel.RequiresApproval,
            checks.Select(x => new RepairPreflight(x.Id, x.Description, "NotRun")).ToArray(),
            validation, "DryRunOnly", true, false);
    }

    private static (string Title, string Impact, (string Id, string Description)[] Checks, string[] Validation)
        BuildRestartService(JsonElement args)
    {
        RequireOnly(args, "serviceName");
        var name = RequiredString(args, "serviceName", 80);
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))
            throw new ArgumentException("Nome de serviço contém caracteres não permitidos.", nameof(args));
        return ($"Reiniciar serviço {name}",
            "O serviço será interrompido e iniciado novamente. Aplicativos dependentes podem sofrer interrupção temporária.",
            [("exists", "Confirmar que o serviço existe"), ("state", "Verificar estado e tipo de inicialização"),
             ("dependencies", "Identificar serviços dependentes"), ("permissions", "Confirmar permissões para controlar o serviço")],
            ["Consultar o estado do serviço após a operação", "Verificar eventos do Service Control Manager", "Confirmar funcionamento do aplicativo dependente"]);
    }

    private static (string Title, string Impact, (string Id, string Description)[] Checks, string[] Validation)
        BuildNoArgumentOperation(JsonElement args, string title, string impact,
            (string Id, string Description)[] checks, string[] validation)
    {
        RequireOnly(args);
        return (title, impact, checks, validation);
    }

    private static void RequireOnly(JsonElement args, params string[] allowed)
    {
        if (args.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Os parâmetros devem ser um objeto JSON.", nameof(args));
        var set = new HashSet<string>(allowed, StringComparer.Ordinal);
        foreach (var property in args.EnumerateObject())
            if (!set.Contains(property.Name))
                throw new ArgumentException($"Parâmetro não permitido: {property.Name}.", nameof(args));
        foreach (var name in allowed)
            if (!args.TryGetProperty(name, out _))
                throw new ArgumentException($"Parâmetro obrigatório ausente: {name}.", nameof(args));
    }

    private static string RequiredString(JsonElement args, string name, int maxLength)
    {
        if (!args.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
            throw new ArgumentException($"O parâmetro {name} deve ser texto.", nameof(args));
        var result = value.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(result) || result.Length > maxLength)
            throw new ArgumentException($"O parâmetro {name} é inválido.", nameof(args));
        return result;
    }
}
