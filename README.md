# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração de Windows. O agente local começa em modo **somente leitura**. Recursos que alteram o sistema serão adicionados com autorização explícita, validação e auditoria.

## Estado atual

**Versão:** 0.7.0-dev  
**Entrega:** inventário Windows, diagnóstico baseado em regras, adaptador Ollama local, planejador de tarefas por IA e Tool Manager inicial com ferramentas tipadas somente leitura.

### Recursos implementados
- Inventário de hardware, Windows, discos, rede, processos, serviços, programas, drivers, hotfixes, tarefas e eventos.
- Diagnóstico com regras transparentes, evidências, recomendações e confiança.
- Relatório JSON local.
- Cliente Ollama local: disponibilidade, modelos e chat por API HTTP local.
- Planejador de tarefas por IA com JSON validado e allowlist.
- Tool Manager com registro explícito, validação estrita, timeout, cancelamento e resultados estruturados.
- Ferramentas somente leitura: inventário resumido, achados diagnósticos e estruturação de evento fornecido.
- Auditoria em memória limitada a metadados; argumentos e conteúdo não são registrados.
- Testes automatizados no GitHub Actions (Windows).

### Limites atuais
- Planejador e Tool Manager ainda não estão conectados à interface de chat.
- A ferramenta de evento estrutura dados; não determina causa automaticamente.
- A coleta local ocorre somente quando uma ferramenta é chamada; não é enviada automaticamente à IA.
- Ainda não há reparos, execução de comandos, memória persistente, backup ou acesso remoto.
- Ollama e modelos são instalados separadamente pelo usuário.
- Timeout/cancelamento são cooperativos; chamadas síncronas do Windows podem não parar imediatamente.

### Segurança
- Não existe executor genérico de shell, PowerShell, processo ou script.
- Somente ferramentas registradas podem ser chamadas.
- Todas as ferramentas atuais são somente leitura.
- Argumentos desconhecidos ou inválidos são rejeitados.
- Auditoria não armazena argumentos, logs ou resultados sensíveis.
- Nenhuma configuração do Windows é alterada por estas ferramentas.

## Requisitos
- Windows 10/11 x64.
- .NET 10 SDK para desenvolvimento.
- Visual Studio 2026 ou VS Code com extensão C#.

## Executar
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
