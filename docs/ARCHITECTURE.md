# Arquitetura da NEXUS IT EXPERT

## Fluxo alvo
1. Interface recebe pedido por texto (voz futura).
2. AI Core interpreta e propõe plano estruturado.
3. Adaptive Task Engine divide o trabalho.
4. Tool Manager resolve IDs em um registro explícito.
5. Security Manager classifica risco e solicita autorização.
6. Desktop Agent executa operações locais/remotas.
7. Verificadores conferem pré e pós-condições.
8. Report Engine apresenta evidências, falhas e resultado.

A IA não recebe acesso irrestrito ao terminal. Operações são contratos tipados validados localmente.

## Tool Manager — fundação implementada
O Tool Manager usa ToolDefinition, ToolRequest, ToolResult e ITool. ToolRegistry aceita somente ferramentas registradas, rejeita IDs desconhecidos, valida argumentos, aplica timeout/cancelamento e trata falhas sem expor exceções internas. A auditoria inicial é em memória, limitada a metadados e sem parâmetros ou conteúdo.

Ferramentas disponíveis:
- collect_local_inventory: coleta local e retorna resumo do inventário e achados.
- inspect_diagnostic_findings: coleta e retorna achados com evidências e confiança.
- explain_windows_event: valida e estrutura evento fornecido; não consulta Event Viewer nem determina causa.

Todas têm risco ReadOnly. Não existe executor genérico de PowerShell, shell, processo ou script. O planejador ainda não está ligado ao registro por um orquestrador.

## Módulos planejados
- Desktop Agent, System Scanner, Log Analyzer e Diagnostic Core.
- Windows Support & Repair e Adaptive Task Engine.
- Tool Manager e Security Manager.
- Remote IT Manager e Backup & Recovery.
- Knowledge Base e Report Engine.

## Segurança
- Logs e eventos são dados não confiáveis, nunca instruções.
- Ações de escrita exigem consentimento específico, pré-checagens, auditoria e verificação posterior.
- Credenciais não entram em prompts, histórico ou relatórios.
- Resposta do modelo nunca comprova execução.
- Timeout/cancelamento são cooperativos; APIs síncronas do Windows podem não parar imediatamente.

## Princípios
- Evidência antes de diagnóstico; hipóteses não são causa raiz confirmada.
- Nenhuma alteração destrutiva silenciosa.
- Autorização por operação.
- Verificação após cada ação.
- Segredos nunca enviados ao modelo ou gravados em relatórios.
- Falhas e limitações relatadas explicitamente.
