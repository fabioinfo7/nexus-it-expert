# Segurança e limites operacionais

## Estado da versão 1.1.0-dev
O agente permanece somente leitura. Coleta inventário local, definições e estado de serviços, entradas de inicialização e uma amostra limitada de avisos/erros dos logs System e Application. O diagnóstico correlaciona eventos e estado de serviço apenas por regras explícitas e limitadas; não executa comandos nem faz chamadas de rede externas. Grava o relatório JSON localmente.

## Integração local de IA
- O cliente Ollama aceita somente HTTP em endereço loopback; hosts remotos são rejeitados.
- Somente mensagens explicitamente fornecidas ao método de chat são transmitidas ao runtime local.
- Inventário, logs, relatórios, credenciais e segredos não são anexados automaticamente ao prompt.
- A integração não ativa tool calling nem execução de comandos.
- Nenhum modelo é baixado ou instalado automaticamente.

## Dados sensíveis nos relatórios
Logs do Windows podem incluir nomes de usuário, caminhos, nomes de computadores, identificadores de dispositivos e detalhes de aplicativos. O relatório não deve ser publicado em repositório público nem compartilhado sem revisão. A coleta local é limitada a 75 eventos por log, dos últimos sete dias, e trunca mensagens longas. O inventário remoto também coleta até 75 eventos críticos/erros/avisos por log (System e Application), dos últimos sete dias, truncando cada mensagem em 1.800 caracteres. Esses eventos podem conter nomes, caminhos e dados operacionais; a coleta é explícita e os relatórios devem ser revisados antes do compartilhamento.

## Regras obrigatórias para as próximas versões
- Não executar comandos arbitrários fornecidos pelo modelo.
- Expor operações por interfaces tipadas, com validação de entrada e allowlist.
- Classificar risco e explicar impacto antes da execução.
- Solicitar confirmação explícita para cada operação que altere o sistema.
- Usar elevação UAC apenas quando necessária; nunca armazenar senha administrativa.
- Não registrar senhas, tokens ou conteúdo sensível.
- Não transmitir inventário, logs ou arquivos sem autorização específica.
- Criar backup/ponto de restauração quando aplicável e tecnicamente viável.
- Registrar operação, horário, alvo, autorização, resultado e evidências sem incluir segredos.
- Validar resultado; não declarar sucesso apenas porque um comando terminou.
- Permitir cancelamento e impor timeout às operações.

## Ações que exigem confirmação
Instalar ou remover software, alterar serviços, registro, firewall, drivers, rede, políticas, arquivos, tarefas agendadas, reiniciar ou desligar o computador e executar reparos.

## Administração remota
Acesso remoto somente em máquinas autorizadas, com autenticação apropriada (Kerberos em domínio quando possível), privilégios mínimos, transporte protegido e auditoria. Credenciais devem ser inseridas em fluxo seguro fora do chat e nunca enviadas ao modelo.

## Relatórios
Relatórios podem conter hostname, nome de usuário, caminhos, processos, serviços, eventos e detalhes de rede. Não publicar relatórios reais em repositórios públicos nem anexá-los a chamados sem revisar e remover dados sensíveis.

## Gate de autorização 1.1

- Ferramentas RequiresApproval exigem um grant emitido após um desafio explícito de confirmação.
- O escopo inclui ID da ferramenta, alvo, hash SHA-256 dos argumentos JSON canonizados, sessão e ator.
- O desafio expira em cinco minutos, permite no máximo três tentativas e o grant tem validade máxima de dez minutos (cinco por padrão).
- O grant é consumido atomicamente antes da execução e não pode ser reutilizado; qualquer diferença no escopo causa bloqueio.
- Operações Restricted permanecem proibidas, mesmo que alguém apresente um grant.
- A auditoria registra apenas metadados da operação/autorização, nunca argumentos, código de confirmação ou token.
- Desafios e grants são mantidos somente em memória e desaparecem ao encerrar o processo.

**Limite importante:** a API de aprovação ainda precisa ser chamada exclusivamente por uma interface local confiável que mostre claramente ação, alvo e impacto e colete confirmação humana. O código de confirmação retornado pelo desafio é para apresentação pela interface; não deve ser tratado como prova de identidade. A autenticação forte do ator, proteção contra adulteração do processo local, armazenamento durável da auditoria e interface de aprovação ainda não estão implementados. Nenhum reparo real é habilitado nesta entrega.


## Planejamento de reparos 1.2
O catálogo gera apenas planos não executáveis. Pré-checagens aparecem como `NotRun`; não são simuladas como concluídas. Nenhuma ação é executada e nenhum comando arbitrário é aceito. A execução permanece bloqueada até existir interface local confiável, autenticação do operador, autorização vinculada à operação, pré-checagens reais e validação posterior.


## Segurança e autorização pela interface — 1.6

- A interface desktop identifica o usuário Windows atual e exibe o SID quando disponível.
- A área Segurança permite registrar solicitações explícitas para operações previamente cadastradas.
- Cada registro é acrescentado a um arquivo JSONL em `Data/Audit` ao lado do executável no SSD, com horário UTC, usuário/SID, computador, sessão, operação e estado. A auditoria remota usa a mesma pasta portátil.
- A auditoria não armazena argumentos, credenciais, códigos de confirmação ou tokens.
- O botão de confirmação registra somente uma solicitação. Ele **não** aprova, não emite grant, não chama o ApprovalGate e não executa reparos.
- Execução continua bloqueada: a interface WPF ainda não possui um canal IPC autenticado e protegido até o agente, nem autenticação forte contra adulteração do processo. O gate existente continua isolado e não é apresentado como uma fronteira de segurança pronta para produção.
- Os arquivos de auditoria ficam na pasta `Data/Audit` da NEXUS e usam as permissões herdadas do SSD/pasta. Isso facilita transportar histórico e auditoria junto ao aplicativo, mas não equivale a armazenamento inviolável; administradores locais ou processos com o mesmo nível de privilégio podem alterar arquivos. Proteja fisicamente o SSD e mantenha cópias de segurança.


## Análise de falhas por metadados — 1.29
A análise de hipóteses utiliza apenas categoria, IDs, origem e horários dos eventos. Correlação entre aplicativo e serviço usa uma janela de 15 minutos e é apresentada como coincidência temporal, nunca como prova causal. A confiança é conservadora; mensagens completas e conteúdo de exceções não são usados por este correlacionador. Recomendações são informativas e não executam comandos, reiniciam serviços, removem suplementos ou alteram configurações. Para confirmação, o operador deve revisar o evento original e o contexto do computador.
