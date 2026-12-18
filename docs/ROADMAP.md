# Roadmap

## 0.1 — Agente local de inventário
- [x] Estrutura inicial do repositório.
- [x] Agente CLI Windows em modo somente leitura.
- [x] Inventário básico e relatório JSON.
- [ ] Executar no Windows 11 do usuário e revisar o relatório.

## 0.2/0.3 — Inventário aprofundado
- [x] Inventário de serviços, inicialização, programas, drivers, hotfixes, tarefas e eventos.
- [x] Build e testes automatizados no GitHub Actions (Windows).
- [ ] Validação funcional no Windows 11 real.

## 0.4 — NEXUS Diagnostic Core
- [x] Regras transparentes para espaço em disco, eventos recorrentes, inicialização, tarefas e drivers.
- [x] Correlação conservadora de serviço parado com evento recente compatível.
- [ ] Testes com dados reais anonimizados e ajuste de falsos positivos.
- [ ] Validação funcional no Windows 11 real.

## 0.5 — Adaptador de IA local
- [x] Cliente Ollama local com endpoint loopback obrigatório.
- [x] Verificação de disponibilidade e listagem de modelos.
- [x] Chat sem ferramentas ou execução de comandos.
- [ ] Instalar Ollama e validar modelo no computador do usuário.

## 0.6 — AI Core e Adaptive Task Engine (fundação)
- [x] Abstração de provedor de chat.
- [x] Planejador de tarefas com resposta estruturada.
- [x] Validação de identificadores de ferramentas por allowlist.
- [x] Perguntas de esclarecimento quando faltarem dados.
- [x] Testes para plano válido, ferramenta desconhecida e pedido vazio.
- [ ] Interface conversacional.
- [ ] Memória de conversa limitada e controlada.
- [ ] Tool Manager e execução de ferramentas de leitura com pós-validação.
- [ ] Aprovação explícita e trilha de auditoria antes de qualquer ação de escrita.

## 0.7 — Windows Support & Repair
- [ ] Catálogo de procedimentos versionados.
- [ ] SFC e DISM com pré-checagens, consentimento, timeout e validação posterior.
- [ ] Reparos de rede e serviços com aprovação individual.
- [ ] Auditoria, cancelamento e relatório antes/depois.

## 0.8 — Backup & Recovery
- [ ] Scanner e planejador de backup.
- [ ] Manifesto, hashes, retomada e versionamento.
- [ ] Restauração com mapeamento de perfil e resolução de conflitos.
- [ ] Tratamento específico de PST/OST do Outlook.

## 0.9 — Remote IT Manager
- [ ] Conexão autenticada e teste de pré-requisitos.
- [ ] Inventário remoto.
- [ ] Serviços, processos, software e eventos remotos.
- [ ] Operações de alteração com confirmação e auditoria.
- [ ] Execução em lote com limite de concorrência.

## Antes de cada release
- Compilar em Windows suportado.
- Executar testes automatizados.
- Testar em máquina virtual com snapshot.
- Testar permissões padrão e administrativas.
- Verificar logs, cancelamento, timeouts e falhas parciais.
- Atualizar documentação e notas de versão.
