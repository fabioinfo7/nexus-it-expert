# Segurança e limites operacionais

## Estado da versão 0.1
O agente é somente leitura. Ele coleta informações locais e grava um relatório JSON no próprio computador. Não faz chamadas de rede externas.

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
Relatórios podem conter hostname, nome de usuário, caminhos, processos e detalhes de rede. Não publicar relatórios reais em repositórios públicos nem anexá-los a chamados sem revisar e remover dados sensíveis.
