# Roadmap

## 0.1 — Agente local de inventário
- [x] Estrutura inicial, agente CLI somente leitura e relatório JSON.
- [ ] Validar no Windows 11 real.

## 0.2/0.3 — Inventário aprofundado
- [x] Serviços, inicialização, programas, drivers, hotfixes, tarefas e eventos.
- [x] Build e testes automatizados no GitHub Actions.
- [ ] Validar no Windows real.

## 0.4 — NEXUS Diagnostic Core
- [x] Regras para disco, eventos recorrentes, inicialização, tarefas e drivers.
- [x] Correlação conservadora de serviço parado com evento compatível.
- [ ] Ajustar falsos positivos com dados reais anonimizados.

## 0.5 — Adaptador de IA local
- [x] Cliente Ollama restrito a loopback, status, modelos e chat.
- [ ] Instalar Ollama e validar modelo no PC do usuário.

## 0.6 — AI Core / Adaptive Task Engine
- [x] Planejador estruturado, allowlist e perguntas de esclarecimento.
- [x] Testes automatizados.
- [ ] Interface conversacional e memória limitada.

## 0.7 — Tool Manager (fundação somente leitura)
- [x] Contratos tipados, registro explícito e rejeição de IDs desconhecidos/duplicados.
- [x] Validação estrita de argumentos e propriedades extras.
- [x] Timeout, cancelamento e tratamento seguro de falhas.
- [x] Auditoria em memória sem parâmetros ou conteúdo.
- [x] Ferramentas somente leitura para inventário, achados e estruturação de eventos.
- [ ] Conectar planejador ao Tool Manager por orquestrador controlado.
- [ ] Pós-validação e apresentação de evidências na interface.

## 0.8 — Windows Support & Repair
- [ ] Catálogo de procedimentos versionados.
- [ ] SFC/DISM com pré-checagens, consentimento, timeout e validação.
- [ ] Reparos de rede e serviços com aprovação individual.
- [ ] Auditoria, cancelamento e relatório antes/depois.

## 0.9 — Backup & Recovery
- [ ] Scanner, manifesto, hashes, retomada e versionamento.
- [ ] Restauração com mapeamento de perfil e resolução de conflitos.
- [ ] Tratamento PST/OST.

## 1.0 — Remote IT Manager
- [ ] Conexão autenticada e inventário remoto.
- [ ] Serviços, processos, software e eventos remotos.
- [ ] Alterações com confirmação e auditoria.
- [ ] Operações em lote com concorrência limitada.

## Antes de cada release
- Compilar em Windows suportado e executar testes.
- Testar em VM com snapshot e permissões padrão/administrativas.
- Verificar logs, cancelamento, timeouts e falhas parciais.
- Atualizar documentação e notas de versão.
