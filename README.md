# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração de Windows. O agente local começa em modo **somente leitura**. Recursos que alteram o sistema serão adicionados com autorização explícita, validação e auditoria.

## Estado atual

**Versão:** 0.6.0-dev  
**Entrega:** inventário Windows, diagnóstico baseado em regras, adaptador Ollama local e planejador inicial de tarefas por IA (somente proposta; sem execução de ferramentas).

### Recursos implementados no código
- Inventário de hardware, Windows, discos, rede, processos, serviços, programas, drivers, hotfixes, tarefas e eventos.
- Diagnóstico com regras transparentes, evidências, recomendações e nível de confiança.
- Relatório JSON salvo localmente.
- Cliente Ollama local: verificação de disponibilidade, listagem de modelos e chat por API HTTP local.
- Planejador de tarefas por IA: converte um pedido em resumo, pergunta de esclarecimento ou plano estruturado em português.
- Validação estrita do plano: limite de etapas, campos obrigatórios e identificadores de ferramentas permitidos.
- Testes automatizados no GitHub Actions (Windows).

### Limites do planejador de IA
- O planejador apenas sugere etapas e ferramentas de leitura; não executa nenhuma delas.
- Identificadores permitidos nesta fase: collect_local_inventory, inspect_diagnostic_findings e explain_windows_event.
- Qualquer identificador fora da lista é rejeitado pelo validador.
- A IA não recebe inventário, logs ou relatórios automaticamente; somente mensagens explicitamente enviadas pelo chamador.
- Ainda não há interface de chat integrada, memória persistente, execução de ferramentas, reparos ou acesso remoto.
- A instalação do Ollama e o download do modelo continuam manuais e separados.

### Segurança e privacidade
- O agente continua somente leitura e não executa reparos nem altera configurações do Windows.
- Não solicita nem armazena credenciais.
- Não envia inventário ou logs para a internet.
- A NEXUS nunca deve considerar a resposta da IA como prova de que uma operação foi executada.

## Requisitos
- Windows 10/11 x64.
- .NET 10 SDK para desenvolvimento.
- Visual Studio 2026 ou VS Code com extensão C#.

## Executar

No Windows, abra PowerShell na pasta do repositório:

```powershell
dotnet restore .\Nexus.sln
dotnet build .\Nexus.sln -c Release
dotnet test .\Nexus.sln -c Release
dotnet run --project .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj
```

O agente grava um relatório JSON na pasta Reports ao lado do executável.

## Estrutura
- src/Nexus.DesktopAgent: agente local Windows.
- tests/Nexus.DesktopAgent.Tests: testes automatizados.
- docs/ARCHITECTURE.md: arquitetura e limites.
- docs/SECURITY.md: modelo de segurança.
- docs/ROADMAP.md: etapas de desenvolvimento.

**Nota:** commit no GitHub não significa que o programa foi compilado ou testado. Consulte o resultado do workflow Actions antes de considerar a entrega validada.
