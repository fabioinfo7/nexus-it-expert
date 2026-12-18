# Arquitetura

## Componentes atuais

- **Nexus.DesktopAgent:** processo local Windows e CLI.
- **SystemInventoryService:** coleta local de inventário e evidências.
- **DiagnosticCore:** regras de diagnóstico transparentes.
- **OllamaRuntimeClient:** transporte opcional para modelo local.
- **AiTaskPlanner:** transforma pedido em plano JSON validado; não executa ferramentas.
- **ToolRegistry:** catálogo explícito, validação, timeout, cancelamento, auditoria e gate de autorização por operação.
- **ApprovalGate:** desafios de confirmação e grants de uso único vinculados à ferramenta, alvo, argumentos, sessão e ator; expiração e bloqueio por padrão.
- **AiTaskOrchestrator:** conecta plano validado a ferramentas registradas; só permite execução automática de ferramentas ReadOnly sem argumentos gerados pelo modelo.
- **SupportProcedureCatalog:** triagem determinística por palavras-chave, com perguntas, verificações somente leitura, evidências e próximos passos; não executa comandos.
- **SupportInvestigationPlanner:** transforma a triagem em plano tipado com pré-checagens declarativas; não afirma que uma checagem foi realizada.
- **SupportEvidenceCollector:** coleta local e somente leitura de subconjuntos de inventário, por procedimento; exclui mensagens completas de eventos e identificadores pessoais do relatório.
- **RepairPlanBuilder:** cria planos tipados com impacto, pré-checagens e validação; nesta versão é dry-run obrigatório e não executa alterações.

## Fluxo da assistência

1. Usuário fornece um pedido à CLI.
2. O planejador envia o pedido ao Ollama local e valida o JSON retornado.
3. Se houver pergunta de esclarecimento, nenhuma ferramenta é executada.
4. Cada ferramenta sugerida é conferida contra o registro local.
5. Ferramentas que não sejam ReadOnly são bloqueadas.
6. A execução automática só é permitida para identificadores explicitamente aprovados no orquestrador e que não exigem argumentos.
7. O resultado estruturado é apresentado ao usuário.

## Limites deliberados

O modelo não recebe inventário/logs automaticamente. O modelo não fornece argumentos executáveis. A ferramenta de evento não recebe dados inventados: exige os campos reais do evento. Não existe executor genérico de shell.

## Catálogo de suporte

O catálogo retorna hipóteses de procedimento por correspondência de palavras-chave. O resultado é uma orientação de triagem e não confirma a causa do sintoma. Cada procedimento explicita perguntas, verificações sem alteração do sistema e evidências recomendadas. A etapa não executa PowerShell, comandos de reparo ou alterações de configuração.

## Próxima arquitetura

Antes de qualquer reparo, implementar um Authorization Gate com consentimento vinculado à operação, alvo, parâmetros, prazo de validade e identidade da sessão. O gate deve negar por padrão, impedir reutilização de consentimento e registrar a decisão sem gravar segredos. Reparos deverão ter pré-checagens, plano de reversão quando possível e validação posterior.

## Autorização 1.1

Para ferramentas RequiresApproval, o registro valida os argumentos e exige um grant que corresponda exatamente ao escopo solicitado. O grant é consumido atomicamente antes de chamar a ferramenta. Alteração de alvo, argumentos, sessão ou ator invalida a autorização; uma segunda tentativa também é negada. Ferramentas Restricted não podem ser autorizadas por este mecanismo.
