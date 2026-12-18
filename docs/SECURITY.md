# Segurança e limites operacionais

## Estado da versão 0.5.0
O agente permanece somente leitura. Coleta inventário local, definições e estado de serviços, entradas de inicialização e uma amostra limitada de avisos/erros dos logs System e Application. O diagnóstico correlaciona eventos e estado de serviço apenas por regras explícitas e limitadas; não executa comandos nem faz chamadas de rede externas. Grava o relatório JSON localmente.

## Integração local de IA
- O cliente Ollama aceita somente HTTP em endereço loopback; hosts remotos são rejeitados.
- Somente mensagens explicitamente fornecidas ao método de chat são transmitidas ao runtime local.
- Inventário, logs, relatórios, credenciais e segredos não são anexados automaticamente ao prompt.
- A integração não ativa tool calling nem execução de comandos.
- Nenhum modelo é baixado ou instalado automaticamente.

## Dados sensíveis nos relatórios
Logs do Windows podem incluir nomes de usuário, caminhos, nomes de computadores, identificadores de dispositivos e detalhes de aplicativos. O relatório não deve ser publicado em repositório público nem compartilhado sem revisão. A coleta atual é limitada a 75 eventos por log, dos últimos sete dias, e trunca mensagens longas.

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
