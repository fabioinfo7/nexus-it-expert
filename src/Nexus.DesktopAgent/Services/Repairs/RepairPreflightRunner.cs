using System.Diagnostics;
using System.Net.NetworkInformation;
using System.ServiceProcess;
using System.Security.Principal;
using Nexus.DesktopAgent.Services.Tools;

namespace Nexus.DesktopAgent.Services.Repairs;

public sealed record RepairPreflightResult(
    string Id, string Description, string Status, DateTimeOffset CheckedAt,
    IReadOnlyList<string> Evidence);

public sealed record RepairPreflightReport(
    string OperationId, string TargetId, DateTimeOffset CollectedAt,
    IReadOnlyList<RepairPreflightResult> Checks, bool IsExecutable = false);

/// <summary>Runs read-only checks for known repair procedures. It never performs the repair.</summary>
public sealed class RepairPreflightRunner
{
    private const long MinimumSystemDriveFreeBytes = 10L * 1024 * 1024 * 1024;

    public RepairPreflightReport Run(RepairRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.TargetId) || request.TargetId.Length > 256)
            throw new ArgumentException("O alvo é obrigatório e deve ter até 256 caracteres.", nameof(request));

        var checks = request.OperationId switch
        {
            "restart_service" => CheckService(request),
            "flush_dns_cache" => CheckDns(),
            "repair_system_files" => CheckSystemFiles(),
            _ => throw new ArgumentException("Operação de pré-checagem não cadastrada.", nameof(request))
        };

        return new RepairPreflightReport(request.OperationId, request.TargetId.Trim(),
            DateTimeOffset.UtcNow, checks, false);
    }

    private static IReadOnlyList<RepairPreflightResult> CheckService(RepairRequest request)
    {
        if (request.Arguments.ValueKind != System.Text.Json.JsonValueKind.Object ||
            !request.Arguments.TryGetProperty("serviceName", out var nameValue) ||
            nameValue.ValueKind != System.Text.Json.JsonValueKind.String)
            throw new ArgumentException("Informe serviceName como texto.", nameof(request));

        var name = nameValue.GetString()?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 80 ||
            !name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))
            throw new ArgumentException("Nome de serviço inválido.", nameof(request));

        var results = new List<RepairPreflightResult>();
        try
        {
            using var service = ServiceController.GetServices()
                .FirstOrDefault(x => string.Equals(x.ServiceName, name, StringComparison.OrdinalIgnoreCase));
            if (service is null)
            {
                results.Add(Result("service_exists", "Verificar existência do serviço", "Failed",
                    $"Serviço '{name}' não encontrado."));
                return results;
            }

            service.Refresh();
            results.Add(Result("service_exists", "Verificar existência do serviço", "Passed",
                $"Serviço identificado: {service.ServiceName}."));
            results.Add(Result("service_state", "Consultar estado atual", "Passed",
                $"Estado observado: {service.Status}."));

            try
            {
                var dependents = service.DependentServices.Select(x => x.ServiceName).OrderBy(x => x).ToArray();
                results.Add(Result("service_dependents", "Identificar serviços dependentes", "Passed",
                    dependents.Length == 0 ? "Nenhum serviço dependente listado." :
                    $"Serviços dependentes: {string.Join(", ", dependents)}."));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
            {
                results.Add(Result("service_dependents", "Identificar serviços dependentes", "Unknown",
                    "Não foi possível consultar dependências com as permissões atuais."));
            }

            results.Add(Result("operator_elevation", "Verificar se o processo está elevado", IsAdministrator() ? "Passed" : "Failed",
                IsAdministrator() ? "O processo atual está elevado; isso não garante acesso a este serviço." :
                "O processo atual não está elevado. Nenhuma alteração foi tentada."));
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or System.Security.SecurityException)
        {
            results.Add(Result("service_query", "Consultar serviço", "Unknown",
                "A consulta ao Service Control Manager falhou por permissão ou indisponibilidade."));
        }

        return results;
    }

    private static IReadOnlyList<RepairPreflightResult> CheckDns()
    {
        var adapters = NetworkInterface.GetAllNetworkInterfaces()
            .Where(x => x.OperationalStatus == OperationalStatus.Up &&
                        x.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .ToArray();
        var dnsServers = new List<string>();
        foreach (var adapter in adapters)
        {
            try
            {
                dnsServers.AddRange(adapter.GetIPProperties().DnsAddresses.Select(x => x.ToString()));
            }
            catch (NetworkInformationException) { }
        }

        return
        [
            Result("network_adapter", "Verificar adaptadores de rede ativos",
                adapters.Length > 0 ? "Passed" : "Failed",
                adapters.Length > 0 ? $"{adapters.Length} adaptador(es) ativo(s) identificado(s)." :
                "Nenhum adaptador de rede ativo foi identificado."),
            Result("dns_servers", "Identificar servidores DNS configurados",
                dnsServers.Count > 0 ? "Passed" : "Unknown",
                dnsServers.Count > 0 ? $"Servidores DNS configurados: {string.Join(", ", dnsServers.Distinct())}." :
                "Nenhum servidor DNS foi identificado nas interfaces ativas.")
        ];
    }

    private static IReadOnlyList<RepairPreflightResult> CheckSystemFiles()
    {
        var root = Path.GetPathRoot(Environment.SystemDirectory);
        DriveInfo? systemDrive = DriveInfo.GetDrives().FirstOrDefault(x =>
            x.IsReady && string.Equals(x.Name, root, StringComparison.OrdinalIgnoreCase));

        var diskResult = systemDrive is null
            ? Result("system_drive_space", "Verificar espaço livre na unidade do Windows", "Unknown",
                "Não foi possível consultar a unidade do Windows.")
            : Result("system_drive_space", "Verificar espaço livre na unidade do Windows",
                systemDrive.AvailableFreeSpace >= MinimumSystemDriveFreeBytes ? "Passed" : "Failed",
                $"Espaço livre observado: {systemDrive.AvailableFreeSpace / 1024d / 1024d / 1024d:F1} GB; referência mínima desta pré-checagem: 10 GB.");

        var servicingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "TiWorker", "TrustedInstaller", "MoUsoCoreWorker" };
        var active = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            try { if (servicingNames.Contains(process.ProcessName)) active.Add(process.ProcessName); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            finally { process.Dispose(); }
        }

        var servicingResult = active.Count == 0
            ? Result("servicing_activity", "Verificar processos conhecidos de manutenção do Windows", "Passed",
                "Nenhum processo conhecido de manutenção foi observado nesta amostra.")
            : Result("servicing_activity", "Verificar processos conhecidos de manutenção do Windows", "Failed",
                $"Atividade observada: {string.Join(", ", active.Distinct())}. Aguarde a manutenção terminar e repita a checagem.");

        return [diskResult, servicingResult];
    }

    private static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or InvalidOperationException)
        {
            return false;
        }
    }

    private static RepairPreflightResult Result(string id, string description, string status, string evidence) =>
        new(id, description, status, DateTimeOffset.UtcNow, [evidence]);
}
