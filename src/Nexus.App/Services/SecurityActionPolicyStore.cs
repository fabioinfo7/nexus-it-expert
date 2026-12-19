using System.IO;
using System.Text.Json;

namespace Nexus.App.Services;

public sealed record SecurityActionDefinition(
    string Id,
    string Title,
    string Description,
    string Category,
    bool DefaultAuthorized,
    bool Available,
    string AvailabilityNote);

/// <summary>
/// Portable, local policy for AURIX UI operations. Deny-by-default is used for
/// operations that modify a computer; read-only actions have explicit defaults.
/// </summary>
public sealed class SecurityActionPolicyStore
{
    private static readonly SecurityActionDefinition[] Definitions =
    [
        new("local_inventory_read", "Consultar informações do computador local",
            "Ler hardware, Windows, memória, discos, rede e dados de diagnóstico deste computador.", "Consultas locais", true, true, "Disponível"),
        new("remote_inventory_read", "Coletar inventário de computadores remotos",
            "Ler sistema operacional, hardware, discos, rede, programas, serviços, processos e eventos.", "Acesso remoto", true, true, "Disponível quando a máquina permitir acesso remoto"),
        new("remote_details_read", "Consultar serviços e processos remotos",
            "Listar serviços e processos de uma estação remota.", "Acesso remoto", true, true, "Disponível quando a máquina permitir acesso remoto"),
        new("remote_service_control", "Iniciar, parar ou reiniciar serviços remotos",
            "Alterar o estado de serviços em outra máquina. Cada operação exige seleção do serviço e confirmação explícita.", "Ações remotas", false, true, "Disponível • confirmação obrigatória por operação"),
        new("remote_process_control", "Encerrar processos em computadores remotos",
            "Finalizar um processo pelo PID em outra máquina. Cada operação exige confirmação explícita.", "Ações remotas", false, true, "Disponível • confirmação obrigatória por operação"),
        new("restart_service", "Reiniciar serviços do Windows",
            "Interromper e iniciar novamente um serviço local ou remoto.", "Reparos", false, false, "Pré-checagem disponível; execução ainda bloqueada"),
        new("flush_dns_cache", "Limpar o cache DNS",
            "Apagar o cache de resolução de nomes do Windows.", "Reparos", false, false, "Pré-checagem disponível; execução ainda bloqueada"),
        new("repair_system_files", "Verificar e reparar arquivos do Windows",
            "Executar procedimentos de manutenção como DISM e SFC.", "Reparos", false, false, "Pré-checagem disponível; execução ainda bloqueada"),
        new("install_uninstall_software", "Instalar ou desinstalar programas",
            "Adicionar ou remover aplicativos no computador.", "Ações administrativas", false, false, "Execução ainda não habilitada"),
        new("restart_shutdown_computer", "Reiniciar ou desligar computadores",
            "Interromper a sessão e reiniciar ou desligar a máquina.", "Ações administrativas", false, false, "Execução ainda não habilitada"),
        new("modify_registry_network", "Alterar registro e configurações de rede",
            "Modificar chaves do Registro, IP, DNS, firewall ou configurações de rede.", "Ações administrativas", false, false, "Execução ainda não habilitada"),
        new("delete_files_data", "Excluir arquivos ou dados",
            "Remover arquivos, pastas ou dados do sistema.", "Ações administrativas", false, false, "Execução ainda não habilitada")
    ];

    private readonly object sync = new();
    private readonly string filePath;
    private Dictionary<string, bool> values;

    public SecurityActionPolicyStore(string? baseDirectory = null)
    {
        var root = baseDirectory ?? AppContext.BaseDirectory;
        filePath = Path.Combine(root, "Data", "Config", "security-action-policy.json");
        values = Load();
    }

    public IReadOnlyList<SecurityActionDefinition> GetDefinitions() => Definitions;

    public bool IsAuthorized(string actionId)
    {
        var definition = Definitions.FirstOrDefault(x => x.Id == actionId);
        if (definition is null || !definition.Available) return false;
        lock (sync) return values.TryGetValue(actionId, out var allowed) ? allowed : definition.DefaultAuthorized;
    }

    public void SetAuthorized(string actionId, bool authorized)
    {
        var definition = Definitions.FirstOrDefault(x => x.Id == actionId)
            ?? throw new ArgumentException("Ação de segurança desconhecida.", nameof(actionId));
        if (!definition.Available && authorized)
            throw new InvalidOperationException("Esta ação ainda não está disponível para execução.");
        lock (sync)
        {
            values[actionId] = authorized;
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            var temporary = filePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(values, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, filePath, overwrite: true);
        }
    }

    public string FilePath => filePath;

    private Dictionary<string, bool> Load()
    {
        var result = Definitions.ToDictionary(x => x.Id, x => x.DefaultAuthorized, StringComparer.Ordinal);
        try
        {
            if (!File.Exists(filePath)) return result;
            var stored = JsonSerializer.Deserialize<Dictionary<string, bool>>(File.ReadAllText(filePath));
            if (stored is null) return result;
            foreach (var item in stored)
            {
                var definition = Definitions.FirstOrDefault(x => x.Id == item.Key);
                if (definition is not null && (definition.Available || !item.Value))
                    result[item.Key] = item.Value;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A corrupt policy file never grants new permissions.
            foreach (var definition in Definitions)
                result[definition.Id] = definition.DefaultAuthorized && definition.Available;
        }
        return result;
    }
}
