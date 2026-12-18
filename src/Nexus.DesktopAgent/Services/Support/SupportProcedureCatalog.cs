using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Nexus.DesktopAgent.Services.Support;

public sealed record SupportProcedure(
    string Id,
    string Category,
    string Title,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> ClarifyingQuestions,
    IReadOnlyList<string> ReadOnlyChecks,
    IReadOnlyList<string> EvidenceToCollect,
    string PossibleNextStep);

public sealed record SupportProcedureMatch(SupportProcedure Procedure, int MatchScore);

/// <summary>
/// Local, deterministic support triage. It never runs commands or changes Windows.
/// </summary>
public sealed class SupportProcedureCatalog
{
    private static readonly IReadOnlyList<SupportProcedure> Procedures =
    [
        new("windows-slow", "Desempenho", "Windows lento ou com travamentos",
            ["lento", "lentidao", "travando", "travamento", "demora", "desempenho", "cpu", "memoria"],
            ["A lentidão acontece desde a inicialização ou começou recentemente?",
             "O problema ocorre continuamente ou apenas ao abrir um programa?",
             "Há mensagens de erro ou reinicializações inesperadas?"],
            ["Observar uso de CPU, memória e disco sem encerrar processos.",
             "Verificar espaço livre nas unidades.",
             "Identificar processos com consumo elevado, sem finalizá-los."],
            ["Uso de CPU, memória e disco no momento da coleta.",
             "Espaço livre por unidade.",
             "Lista de processos e eventos recentes relacionados."],
            "Correlacionar consumo, eventos e horário dos sintomas antes de propor alterações."),

        new("outlook-wont-start", "Microsoft 365", "Outlook não inicia ou fecha sozinho",
            ["outlook", "email", "office", "microsoft365", "perfil", "pst", "ost", "inicia", "abre"],
            ["Qual versão está instalada: Outlook clássico ou novo Outlook?",
             "Aparece alguma mensagem ou código de erro?",
             "O problema começou após atualização, mudança de perfil ou instalação de suplemento?"],
            ["Identificar versão e instalação do Outlook.",
             "Verificar eventos recentes relacionados ao Outlook e ao Office.",
             "Verificar espaço livre em disco."],
            ["Versão do aplicativo e canal de instalação, quando disponível.",
             "Mensagem de erro integral, removendo dados pessoais.",
             "Eventos de aplicativo próximos ao horário da falha."],
            "Avaliar perfil, suplementos e integridade da instalação. Não excluir OST/PST nem recriar perfil automaticamente."),

        new("app-wont-start", "Aplicativos", "Programa não abre ou apresenta erro",
            ["aplicativo", "programa", "app", "abre", "inicia", "fechando", "erro", "crash"],
            ["Qual é o nome e a versão do programa?",
             "O erro ocorre ao abrir ou durante o uso?",
             "Outros usuários ou programas apresentam o mesmo comportamento?"],
            ["Identificar instalação e versão do programa.",
             "Consultar eventos de aplicativo no horário informado.",
             "Verificar espaço livre e versão do Windows."],
            ["Nome, versão e publicador do programa.",
             "Mensagem ou código de erro.",
             "Eventos de falha próximos ao horário."],
            "Distinguir falha isolada do aplicativo, dependência ausente ou problema do Windows antes de sugerir reparo."),

        new("network-connectivity", "Rede", "Computador sem conexão de rede",
            ["internet", "rede", "conexao", "wifi", "ethernet", "conectar", "adaptador"],
            ["A falha ocorre no Wi-Fi, no cabo ou em ambos?",
             "Outros dispositivos acessam a mesma rede?",
             "O computador recebe endereço IP e gateway válidos?"],
            ["Listar adaptadores e seus estados.",
             "Consultar endereços IP e gateways configurados.",
             "Verificar eventos recentes de rede disponíveis."],
            ["Estado e descrição do adaptador.",
             "Endereço IP, máscara e gateway; ocultar dados sensíveis ao compartilhar.",
             "Horário de início e escopo da falha."],
            "Separar falha local, DHCP, gateway e conectividade externa antes de renovar ou alterar configurações."),

        new("dns-resolution", "Rede", "Falha de resolução DNS",
            ["dns", "resolve", "resolucao", "site", "dominio", "servidor", "nome"],
            ["A falha acontece com todos os sites ou apenas um domínio?",
             "O acesso por endereço IP funciona?",
             "O problema afeta outros dispositivos da mesma rede?"],
            ["Identificar servidores DNS configurados.",
             "Verificar configuração de rede e eventos relacionados.",
             "Registrar domínio afetado e horário do teste."],
            ["Servidores DNS configurados.",
             "Domínio consultado e mensagem de falha.",
             "Comparação com outro dispositivo, se disponível."],
            "Determinar se o problema é local, do resolvedor ou do domínio antes de alterar DNS ou limpar cache."),

        new("system-file-integrity", "Integridade do Windows", "Suspeita de arquivos de sistema corrompidos",
            ["sfc", "dism", "corrupcao", "arquivo", "sistema", "windows", "reparo", "integridade"],
            ["Qual sintoma levou à suspeita de corrupção?",
             "Houve desligamento inesperado, atualização interrompida ou falha de armazenamento?",
             "Existe código de erro específico?"],
            ["Identificar edição, versão e build do Windows.",
             "Verificar espaço livre e eventos de sistema recentes.",
             "Registrar resultados de verificações anteriores, se existirem."],
            ["Versão e build do Windows.",
             "Código e mensagem de erro.",
             "Resultados anteriores de verificações de integridade, se fornecidos."],
            "Planejar verificações oficiais de integridade após avaliar espaço, energia e contexto. Nenhum comando é executado nesta versão."),

        new("service-start-failure", "Serviços", "Serviço do Windows não inicia",
            ["servico", "service", "parado", "iniciar", "inicializacao", "dependencia"],
            ["Qual é o nome do serviço e qual função ele atende?",
             "A falha começou após atualização ou alteração de configuração?",
             "Existe código de erro no Service Control Manager?"],
            ["Consultar estado e tipo de inicialização do serviço.",
             "Verificar dependências registradas.",
             "Correlacionar eventos recentes do Service Control Manager."],
            ["Nome interno e nome de exibição do serviço.",
             "Estado e tipo de inicialização observados.",
             "Eventos recentes e códigos de erro."],
            "Avaliar dependências, conta, caminho e eventos antes de iniciar ou reconfigurar o serviço.")
    ];

    public IReadOnlyList<SupportProcedure> ListAll() => Procedures;

    public IReadOnlyList<SupportProcedureMatch> FindMatches(string symptom, int maxResults = 3)
    {
        if (string.IsNullOrWhiteSpace(symptom))
            throw new ArgumentException("Descreva o sintoma para localizar um procedimento.", nameof(symptom));
        if (symptom.Length > 2_000)
            throw new ArgumentException("A descrição excede 2.000 caracteres.", nameof(symptom));
        if (maxResults is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(maxResults), "O limite deve estar entre 1 e 10.");

        var terms = Tokenize(symptom).ToHashSet(StringComparer.Ordinal);
        return Procedures
            .Select(procedure => new SupportProcedureMatch(
                procedure,
                procedure.Keywords.Select(Normalize).Distinct(StringComparer.Ordinal).Count(terms.Contains)))
            .Where(match => match.MatchScore > 0)
            .OrderByDescending(match => match.MatchScore)
            .ThenBy(match => match.Procedure.Id, StringComparer.Ordinal)
            .Take(maxResults)
            .ToArray();
    }

    private static IEnumerable<string> Tokenize(string value) =>
        Regex.Split(Normalize(value), @"[^\p{L}\p{N}]+")
            .Where(token => token.Length > 1);

    private static string Normalize(string value)
    {
        var decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
