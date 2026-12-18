# Roadmap

## 0.1 — Agente local de inventário
- [x] Estrutura inicial do repositório.
- [x] Agente CLI Windows em modo somente leitura.
- [x] Inventário básico e relatório JSON.
- [x] Verificação inicial de espaço livre em discos.
- [ ] Executar no Windows 11 do usuário e revisar o relatório.

## 0.2 — Diagnóstico aprofundado (em construção)
- [x] Inventário de definições de serviços do Windows (registro, somente leitura).
- [x] Estado real de serviços via Service Control Manager.
- [x] Scanner de entradas Run/RunOnce do usuário atual e de todos os usuários.
- [x] Coleta limitada de avisos/erros dos logs System e Application.
- [x] Inclusão dos resultados no relatório JSON.
- [x] Build e testes automatizados no GitHub Actions (Windows).
- [x] Scanner de programas instalados via Registro (HKLM/HKCU, 32/64 bits).
- [x] Scanner de drivers Plug and Play assinados via WMI.
- [x] Scanner inicial de hotfixes via Win32_QuickFixEngineering (cobertura parcial documentada).
- [x] Scanner inicial de tarefas agendadas via cache do Task Scheduler.
- [ ] Diagnóstico aprofundado de inicialização e tarefas (estado, gatilhos e histórico).
- [ ] Relatórios com severidade, evidências e nível de confiança.
- [ ] Validação funcional no Windows 11 real.

## 0.3 — Windows Support & Repair
- [ ] Catálogo de procedimentos de reparo versionados.
- [ ] SFC e DISM com pré-checagens, consentimento, timeout e validação posterior.
- [ ] Reparos de rede e serviços com aprovação individual.
- [ ] Auditoria, cancelamento e relatório antes/depois.

## 0.4 — Interface e Adaptive Task Engine
- [ ] Interface de chat.
- [ ] Planejamento em etapas e seleção de ferramentas tipadas.
- [ ] Integração de IA com opção local/online e consentimento de dados.

## 0.5 — Backup & Recovery
- [ ] Scanner e planejador de backup.
- [ ] Manifesto, hashes, retomada e versionamento.
- [ ] Restauração com mapeamento de perfil e resolução de conflitos.
- [ ] Tratamento específico de PST/OST do Outlook.

## 0.6 — Remote IT Manager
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
