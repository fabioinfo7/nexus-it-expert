# Roadmap

## 0.1 — Agente local de inventário
- [x] Estrutura inicial do repositório.
- [x] Agente CLI Windows em modo somente leitura.
- [x] Inventário básico e relatório JSON.
- [x] Verificação inicial de espaço livre em discos.
- [ ] Compilar e executar em Windows 11 real.

## 0.2 — Diagnóstico aprofundado (em construção)
- [x] Inventário de definições de serviços do Windows (registro, somente leitura).
- [x] Scanner de entradas Run/RunOnce do usuário atual e de todos os usuários.
- [x] Inclusão de serviços e inicialização no relatório JSON.
- [x] Pipeline de build no GitHub Actions.
- [ ] Coleta controlada de eventos do Windows.
- [ ] Estado real de execução dos serviços via Service Control Manager.
- [ ] Scanner de atualizações instaladas e drivers.
- [ ] Testes automatizados e validação em Windows 11 real.
- [ ] Relatórios com severidade, evidências e nível de confiança.

## 0.3 — Windows Support & Repair
- [ ] Catálogo de procedimentos de reparo versionados.
- [ ] SFC e DISM com pré-checagens, consentimento e validação posterior.
- [ ] Reparos de rede e serviços com aprovação individual.
- [ ] Auditoria e possibilidade de cancelamento.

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
