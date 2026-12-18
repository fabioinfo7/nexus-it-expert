using System.Text.Json;
using System.Text.Json.Serialization;
using Nexus.DesktopAgent.Services;

namespace Nexus.DesktopAgent;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static int Main(string[] args)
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

        try
        {
            Console.WriteLine("NEXUS IT EXPERT — Desktop Agent 0.3");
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

    private static void PrintHelp()
    {
        Console.WriteLine("Uso: NEXUSAgent.exe [--help]");
        Console.WriteLine("Sem argumentos, coleta inventário local somente leitura e grava JSON em Reports.");
    }
}
