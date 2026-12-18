# Arquitetura

## Componentes atuais

- **Nexus.DesktopAgent:** processo local Windows e CLI.
- **SystemInventoryService:** coleta local de inventário e evidências.
- **DiagnosticCore:** regras de diagnóstico transparentes.
- **OllamaRuntimeClient:** transporte opcional para modelo local.
- **AiTaskPlanner:** transforma pedido em plano JSON validado; não executa ferramentas.
- **ToolRegistry:** catálogo explícito, validação, timeout, cancelamento e auditoria.
- **AiTaskOrchestrator:** conecta plano validado a ferramentas registradas; só permite execução automática de ferramentas ReadOnly sem argumentos gerados pelo modelo.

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

## Próxima arquitetura

Antes de qualquer reparo, implementar um Authorization Gate com consentimento vinculado à operação, alvo, parâmetros, prazo de validade e identidade da sessão. O gate deve negar por padrão, impedir reutilização de consentimento e registrar a decisão sem gravar segredos. Reparos deverão ter pré-checagens, plano de reversão quando possível e validação posterior.
