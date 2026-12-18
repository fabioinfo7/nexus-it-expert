# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração do Windows. O agente local é executado no computador atendido; o SSD portátil contém a aplicação e seus dados.

## Estado atual

**Versão:** 1.3.0-dev  
**Entrega:** inventário Windows, diagnóstico baseado em evidências, adaptador Ollama local, planejador de IA, orquestrador de ferramentas tipadas e pré-checagens reais somente leitura para reparos.

### Recursos implementados

- Inventário de hardware, Windows, discos, rede, processos, serviços, programas, drivers, hotfixes, tarefas e eventos.
- Diagnóstico com regras transparentes, evidências, recomendações e confiança.
- Relatório JSON local.
- Cliente Ollama local: disponibilidade, modelos e chat por API HTTP local.
- Planejador de tarefas por IA com JSON validado e allowlist.
- Orquestrador que conecta planos a ferramentas explicitamente registradas.
- Execução automática restrita a ferramentas locais somente leitura.
- Gate de autorização explícita com escopo vinculado, uso único e expiração curta; ainda sem UI local confiável.
- Catálogo de procedimentos de suporte e coleta direcionada de evidências.
- Pré-checagens reais para reinício de serviço, cache DNS e integridade de arquivos do Windows; somente leitura.
- Testes automatizados no GitHub Actions (Windows).

## Pré-checagens de reparo 1.3

Comandos:
- `NEXUSAgent.exe --repair-preflight restart_service Spooler`
- `NEXUSAgent.exe --repair-preflight flush_dns_cache`
- `NEXUSAgent.exe --repair-preflight repair_system_files`

Os resultados indicam `Passed`, `Failed` ou `Unknown`, com horário e evidências. A checagem de serviço consulta estado, dependências e elevação do processo; DNS identifica adaptadores ativos e servidores configurados; integridade do Windows verifica espaço livre e processos conhecidos de manutenção.

**Importante:** esta entrega não reinicia serviços, não limpa cache DNS e não executa SFC/DISM. Pré-checagem não é autorização e não garante sucesso futuro.

## Investigação de suporte

- `NEXUSAgent.exe --support-guide "Meu Outlook não abre"`
- `NEXUSAgent.exe --support-plan "Meu Outlook não abre"`
- `NEXUSAgent.exe --support-evidence "outlook-wont-start"`

A coleta é local e somente leitura. Revise os dados antes de compartilhar.

## Assistência por IA

Com Ollama em execução e um modelo instalado:
- `NEXUSAgent.exe --ai-status`
- `NEXUSAgent.exe --ai-models`
- `NEXUSAgent.exe --ai-assist "Meu Outlook não abre. Investigue o computador."`

O modelo retorna um plano estruturado; o agente valida as ferramentas e executa apenas as ferramentas read-only cadastradas. Inventário e logs não são enviados automaticamente a serviços online.

## Limites e segurança atuais

- Interface gráfica/chat integrado ainda não implementados; a assistência atual é CLI.
- Nenhum comando arbitrário produzido pelo modelo é executado.
- Ferramentas que alteram o Windows permanecem bloqueadas; não há executor de reparos reais.
- O gate de aprovação é infraestrutura em memória e ainda não está ligado a UI local autenticada.
- Ainda não há instalação/remoção de programas, memória persistente, backup ou acesso remoto.
- Ollama e modelos são instalados separadamente.
- UAC, políticas corporativas, permissões e proteções do Windows podem limitar futuras operações.

## Desenvolvimento

Abra `Nexus.sln` no Visual Studio com .NET 10 SDK, ou execute:
- `dotnet restore .\Nexus.sln`
- `dotnet test .\Nexus.sln`
- `dotnet build .\Nexus.sln -c Release`

Consulte [Architecture](docs/ARCHITECTURE.md), [Security](docs/SECURITY.md), [Roadmap](docs/ROADMAP.md) e [Repair Engine](docs/REPAIR_ENGINE.md).
