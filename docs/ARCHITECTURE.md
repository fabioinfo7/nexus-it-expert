# Arquitetura da NEXUS IT EXPERT

## Fluxo alvo

1. Interface recebe pedido por texto (voz é uma etapa futura).
2. AI Core interpreta o pedido e propõe um plano estruturado.
3. Adaptive Task Engine divide o trabalho em etapas.
4. Tool Manager seleciona operações tipadas e permitidas.
5. Security Manager classifica risco e solicita autorização.
6. Desktop Agent executa operações locais ou remotas.
7. Verificadores conferem pré-condições e pós-condições.
8. Report Engine apresenta evidências, falhas e resultado.

A IA não recebe acesso irrestrito ao terminal. Ela solicita operações por contratos tipados; o agente valida parâmetros e permissões.

## Módulos planejados

- Desktop Agent: execução local no Windows.
- System Scanner: inventário de hardware, sistema, armazenamento, rede e processos.
- Log Analyzer: eventos e logs de sistema/aplicativos.
- Diagnostic Core: correlação de evidências e hipóteses.
- Windows Support & Repair: procedimentos de reparo conhecidos e verificáveis.
- Adaptive Task Engine: planejamento e orquestração de tarefas.
- Tool Manager: catálogo de ferramentas e schemas.
- Security Manager: autorização, auditoria, limites e cancelamento.
- Remote IT Manager: inventário e administração remota autenticada.
- Backup & Recovery: backup versionado, manifesto, hashes e restauração com tratamento de conflitos.
- Knowledge Base: procedimentos documentados e fontes confiáveis.
- Report Engine: relatórios locais e rastreáveis.

## Estado da IA local e planejamento

O cliente Ollama usa somente um endpoint HTTP loopback validado. O planejador recebe o pedido explicitamente fornecido e solicita ao modelo um objeto JSON com resumo, pergunta de esclarecimento ou etapas. O resultado passa por validação local de campos, limites e allowlist de identificadores. Os identificadores collect_local_inventory, inspect_diagnostic_findings e explain_windows_event são apenas propostas nesta versão; nenhum executor está conectado. Respostas inválidas ou identificadores desconhecidos são rejeitados. Nenhum inventário ou log é anexado automaticamente.

## Segurança

- IA nunca recebe shell irrestrito.
- Conteúdo de logs e eventos é dado não confiável, nunca instrução de sistema.
- Ferramentas devem ter schemas tipados, validação de parâmetros e allowlist.
- Ações de escrita exigem consentimento específico, pré-checagens, auditoria e verificação posterior.
- Credenciais não são incluídas em prompts, histórico ou relatórios.
- A resposta do modelo nunca é evidência de execução bem-sucedida.

## Princípios

- Evidência antes de diagnóstico.
- Hipóteses identificadas como hipóteses.
- Nenhuma alteração destrutiva silenciosa.
- Autorização por operação, não uma autorização genérica permanente.
- Verificação depois de cada ação.
- Segredos nunca enviados ao modelo ou gravados em relatórios.
- Falhas e limitações relatadas explicitamente.
