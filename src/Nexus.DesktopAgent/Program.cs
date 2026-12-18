using System.Text.Json;
using System.Text.Json.Serialization;
using Nexus.DesktopAgent.Services;
using Nexus.DesktopAgent.Services.AI;
using Nexus.DesktopAgent.Services.Repairs;
using Nexus.DesktopAgent.Services.Security;
using Nexus.DesktopAgent.Services.Tools;

namespace Nexus.DesktopAgent;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static async Task<int> Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("O NEXUS Desktop Agent foi desenvolvido para Windows.");
            return 2;
        }
        if (args.Length > 0 && args[0] is "--help" or "-h") { PrintHelp(); return 0; }
        if (args.Length > 0 && args[0] == "--pipe-server") return await RunPipeServerAsync();
        if (args.Length == 1 && args[0] == "--inventory-json") return RunInventoryJson();
        if (args.Length > 0 && args[0] == "--repair-preflight") return RunRepairPreflight(args);
        if (args.Length > 0 && args[0] == "--support-plan") return RunSupportPlan(string.Join(' ', args.Skip(1)).Trim());
        if (args.Length > 0 && args[0] == "--support-evidence") return RunSupportEvidence(string.Join(' ', args.Skip(1)).Trim());
        if (args.Length > 0 && args[0] == "--support-guide") return RunSupportGuide(string.Join(' ', args.Skip(1)).Trim());
        if (args.Length > 0 && (args[0] == "--ai-status" || args[0] == "--ai-models")) return await RunAiCommandAsync(args[0]);
        if (args.Length > 0 && args[0] == "--ai-assist")
        {
            var request = string.Join(' ', args.Skip(1)).Trim();
            if (string.IsNullOrWhiteSpace(request)) { Console.Error.WriteLine("Informe o problema após --ai-assist entre aspas."); return 2; }
            return await RunAiAssistAsync(request);
        }

        try
        {
            Console.WriteLine("NEXUS IT EXPERT — Desktop Agent 1.3.0");
            Console.WriteLine("Modo: inventário e diagnóstico somente leitura.");
            Console.WriteLine("Coletando informações locais...");
            var report = new SystemInventoryService().Collect();
            var outputDirectory = Path.Combine(AppContext.BaseDirectory, "Reports");
            Directory.CreateDirectory(outputDirectory);
            var outputPath = Path.Combine(outputDirectory, $"nexus-inventory-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json");
            File.WriteAllText(outputPath, JsonSerializer.Serialize(report, JsonOptions));
            Console.WriteLine();
            Console.WriteLine($"Computador: {report.Computer.Name}");
            Console.WriteLine($"Windows: {report.OperatingSystem.Caption} ({report.OperatingSystem.Version})");
            Console.WriteLine($"Processadores lógicos: {report.Computer.LogicalProcessors}");
            Console.WriteLine($"Discos identificados: {report.Disks.Count}");
            Console.WriteLine($"Interfaces de rede: {report.NetworkAdapters.Count}");
            Console.WriteLine($"Processos observados: {report.Processes.Count}");
            Console.WriteLine($"Serviços registrados: {report.Services.Count}");
            Console.WriteLine($"Entradas de inicialização: {report.StartupEntries.Count}");
            Console.WriteLine($"Programas instalados identificados: {report.InstalledPrograms.Count}");
            Console.WriteLine($"Drivers identificados: {report.Drivers.Count}");
            Console.WriteLine($"Atualizações/hotfixes identificados: {report.InstalledUpdates.Count}");
            Console.WriteLine($"Tarefas agendadas identificadas: {report.ScheduledTasks.Count}");
            Console.WriteLine($"Eventos recentes (avisos/erros): {report.RecentEvents.Count}");
            Console.WriteLine($"Alertas diagnósticos: {report.Findings.Count}");
            Console.WriteLine();
            Console.WriteLine($"Relatório salvo em: {outputPath}");
            Console.WriteLine("Nenhuma configuração do Windows foi alterada.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine($"Falha ao coletar inventário: {ex.Message}"); return 1; }
    }

    private static int RunInventoryJson()
    {
        try
        {
            var report = new SystemInventoryService().Collect();
            Console.Out.Write(JsonSerializer.Serialize(report, JsonOptions));
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Falha ao coletar inventário: {ex}");
            return 1;
        }
    }

    private static async Task<int> RunPipeServerAsync()
    {
        using var shutdown = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) => { eventArgs.Cancel = true; shutdown.Cancel(); };
        Console.WriteLine($"NEXUS Agent IPC v1 aguardando conexão no pipe {LocalAgentPipeServer.PipeName}.");
        Console.WriteLine("Acesso CurrentUserOnly; protocolo somente status. Ctrl+C encerra.");
        try { await new LocalAgentPipeServer().RunAsync(shutdown.Token); return 0; }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested) { return 0; }
        catch (Exception ex) { Console.Error.WriteLine($"Falha no canal local: {ex.Message}"); return 1; }
    }

    private static int RunRepairPreflight(string[] args)
    {
        if (args.Length is < 2 or > 3)
        {
            Console.Error.WriteLine("Uso: --repair-preflight <restart_service|flush_dns_cache|repair_system_files> [serviceName]");
            return 2;
        }
        var operation = args[1];
        if ((operation == "restart_service" && args.Length != 3) || (operation != "restart_service" && args.Length != 2))
        {
            Console.Error.WriteLine("Informe o nome do serviço somente para restart_service.");
            return 2;
        }
        try
        {
            var json = operation == "restart_service"
                ? JsonSerializer.Serialize(new { serviceName = args[2] })
                : "{}";
            using var document = JsonDocument.Parse(json);
            var report = new RepairPreflightRunner().Run(new RepairRequest(operation, "LOCALHOST", document.RootElement));
            Console.WriteLine(JsonSerializer.Serialize(report, JsonOptions));
            Console.WriteLine("Pré-checagens somente leitura concluídas. Nenhum reparo foi executado ou autorizado.");
            return report.Checks.Any(x => x.Status == "Failed") ? 1 : 0;
        }
        catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex) { Console.Error.WriteLine($"Falha nas pré-checagens: {ex.Message}"); return 1; }
    }

    private static int RunSupportPlan(string symptom)
    {
        try
        {
            var plan = new Nexus.DesktopAgent.Services.Support.SupportInvestigationPlanner().CreatePlan(symptom);
            Console.WriteLine(JsonSerializer.Serialize(plan, JsonOptions));
            Console.WriteLine("Plano não executável: pré-checagens ainda não foram realizadas e nenhuma configuração foi alterada.");
            return plan is null ? 4 : 0;
        }
        catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
    }

    private static int RunSupportEvidence(string procedureId)
    {
        try
        {
            var report = new Nexus.DesktopAgent.Services.Support.SupportEvidenceCollector(new SystemInventoryService()).Collect(procedureId);
            Console.WriteLine(JsonSerializer.Serialize(report, JsonOptions));
            Console.WriteLine("Coleta local somente leitura concluída. Dados não foram enviados nem gravados em arquivo.");
            Console.WriteLine("Revise dados locais antes de compartilhar o relatório.");
            return 0;
        }
        catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
        catch (Exception ex) { Console.Error.WriteLine($"Falha na coleta direcionada: {ex.Message}"); return 1; }
    }

    private static int RunSupportGuide(string symptom)
    {
        try
        {
            var matches = new Nexus.DesktopAgent.Services.Support.SupportProcedureCatalog().FindMatches(symptom);
            Console.WriteLine(JsonSerializer.Serialize(matches, JsonOptions));
            if (matches.Count == 0) Console.WriteLine("Nenhum procedimento correspondente. Descreva melhor o sintoma.");
            Console.WriteLine("Orientações de investigação somente leitura. Nenhum comando ou reparo foi executado.");
            return matches.Count == 0 ? 4 : 0;
        }
        catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
    }

    private static async Task<int> RunAiAssistAsync(string request)
    {
        using var client = new OllamaRuntimeClient();
        var status = await client.CheckAvailabilityAsync();
        if (!status.IsAvailable) { Console.Error.WriteLine(status.Message); return 3; }
        try
        {
            var inventory = new SystemInventoryService();
            var registry = new ToolRegistry([new CollectLocalInventoryTool(inventory), new InspectDiagnosticFindingsTool(inventory)]);
            var orchestrator = new AiTaskOrchestrator(new AiTaskPlanner(client), registry);
            var result = await orchestrator.RunAsync(request);
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
            Console.WriteLine();
            Console.WriteLine("NEXUS: somente ferramentas de leitura foram habilitadas. Nenhuma configuração foi alterada.");
            return result.Executions.Any(x => x.Status == "FAILED") ? 1 : 0;
        }
        catch (Exception ex) { Console.Error.WriteLine($"Falha na assistência de IA: {ex.Message}"); return 1; }
    }

    private static async Task<int> RunAiCommandAsync(string command)
    {
        using var client = new OllamaRuntimeClient();
        var status = await client.CheckAvailabilityAsync();
        Console.WriteLine(status.Message);
        if (!status.IsAvailable) return 3;
        if (command == "--ai-status") { Console.WriteLine($"Modelos locais encontrados: {status.Models.Count}"); return 0; }
        if (status.Models.Count == 0) { Console.WriteLine("Nenhum modelo foi encontrado. Instale um modelo compatível separadamente."); return 0; }
        foreach (var model in status.Models)
        {
            var size = model.SizeBytes is null ? "tamanho desconhecido" : $"{model.SizeBytes.Value / 1_000_000_000d:F1} GB";
            Console.WriteLine($"- {model.Name} ({size})");
        }
        return 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Uso: NEXUSAgent.exe [--help | --pipe-server | --repair-preflight operação [serviceName] | --support-guide <sintoma> | --support-plan <sintoma> | --support-evidence <procedure-id> | --ai-status | --ai-models | --ai-assist <problema>]");
        Console.WriteLine("--pipe-server  Inicia canal IPC local CurrentUserOnly (status somente leitura).");
        Console.WriteLine("Sem argumentos, coleta inventário local somente leitura e grava JSON em Reports.");
        Console.WriteLine("--repair-preflight  Executa pré-checagens locais somente leitura para um procedimento de reparo.");
        Console.WriteLine("--support-guide  Busca procedimentos de suporte sem executar reparos.");
        Console.WriteLine("--support-plan  Gera plano estruturado de investigação e pré-checagens.");
        Console.WriteLine("--support-evidence  Coleta evidências locais direcionadas para um procedure-id.");
        Console.WriteLine("--ai-status  Verifica se o Ollama local está disponível.");
        Console.WriteLine("--ai-models  Lista os modelos instalados no Ollama local.");
        Console.WriteLine("--ai-assist  Planeja e executa ferramentas locais de diagnóstico somente leitura.");
        Console.WriteLine("A NEXUS não instala Ollama nem baixa modelos automaticamente.");
    }
}
