using System.Text.Json;
using System.Text.Json.Serialization;
using Nexus.DesktopAgent.Services;
using Nexus.DesktopAgent.Services.AI;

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

        if (args.Length > 0 && args[0] is "--help" or "-h")
        {
            PrintHelp();
            return 0;
        }

        if (args.Length > 0 && (args[0] == "--ai-status" || args[0] == "--ai-models"))
            return await RunAiCommandAsync(args[0]);

        try
        {
            Console.WriteLine("NEXUS IT EXPERT — Desktop Agent 0.5.0");
            Console.WriteLine("Modo: inventário e diagnóstico somente leitura.");
            Console.WriteLine("Coletando informações locais...");

            var report = new SystemInventoryService().Collect();
            var outputDirectory = Path.Combine(AppContext.BaseDirectory, "Reports");
            Directory.CreateDirectory(outputDirectory);

            var fileName = $"nexus-inventory-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.json";
            var outputPath = Path.Combine(outputDirectory, fileName);
            var json = JsonSerializer.Serialize(report, JsonOptions);
            File.WriteAllText(outputPath, json);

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
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Falha ao coletar inventário: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> RunAiCommandAsync(string command)
    {
        using var client = new OllamaRuntimeClient();
        var status = await client.CheckAvailabilityAsync();
        Console.WriteLine(status.Message);

        if (!status.IsAvailable)
            return 3;

        if (command == "--ai-status")
        {
            Console.WriteLine($"Modelos locais encontrados: {status.Models.Count}");
            return 0;
        }

        if (status.Models.Count == 0)
        {
            Console.WriteLine("Nenhum modelo foi encontrado. Instale um modelo compatível separadamente.");
            return 0;
        }

        foreach (var model in status.Models)
        {
            var size = model.SizeBytes is null ? "tamanho desconhecido" : $"{model.SizeBytes.Value / 1_000_000_000d:F1} GB";
            Console.WriteLine($"- {model.Name} ({size})");
        }
        return 0;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("Uso: NEXUSAgent.exe [--help | --ai-status | --ai-models]");
        Console.WriteLine("Sem argumentos, coleta inventário local somente leitura e grava JSON em Reports.");
        Console.WriteLine("--ai-status  Verifica se o Ollama local está disponível.");
        Console.WriteLine("--ai-models  Lista os modelos instalados no Ollama local.");
        Console.WriteLine("A NEXUS não instala Ollama nem baixa modelos automaticamente.");
    }
}
