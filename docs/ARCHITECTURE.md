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

## Adaptador de IA local (base inicial)

O cliente Ollama usa somente um endpoint HTTP loopback validado. A API de chat recebe uma lista explícita de mensagens e não expõe ferramentas, terminal ou execução de funções. O cliente não injeta automaticamente inventário ou dados dos relatórios. A interface conversacional e o Adaptive Task Engine continuam pendentes; esta camada é apenas o adaptador de transporte para um modelo local instalado separadamente.

## Diagnóstico baseado em evidências

O Diagnostic Core aplica regras transparentes ao inventário. A correlação de falha de serviço exige: inicialização configurada como automática, estado observado como parado, evento recente do log System originado pelo Service Control Manager, ID de evento em uma lista explícita de falhas e mensagem que mencione o nome ou nome de exibição do serviço. A janela atual é de 24 horas. Ausência de correspondência não prova ausência de falha; presença de correspondência não prova causa raiz. O mecanismo não altera serviços.

## Primeira fatia funcional

A versão 0.1 implementa apenas inventário local e verificações diagnósticas não invasivas. A interface conversacional, IA, reparos, operações administrativas, acesso remoto e backup serão integrados por etapas, sem simular funcionalidades inexistentes.

## Princípios

- Evidência antes de diagnóstico.
- Hipóteses identificadas como hipóteses.
- Nenhuma alteração destrutiva silenciosa.
- Autorização por operação, não uma autorização genérica permanente.
- Verificação depois de cada ação.
- Segredos nunca enviados ao modelo ou gravados em relatórios.
- Falhas e limitações relatadas explicitamente.
