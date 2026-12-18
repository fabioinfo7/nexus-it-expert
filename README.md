# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração de Windows. O agente local começa em modo **somente leitura**. Recursos que alteram o sistema serão adicionados com autorização explícita, validação e auditoria.

## Estado atual

**Versão:** 0.2.0-dev  
**Entrega:** inventário local de hardware, Windows, discos, rede, processos, definições de serviços e entradas de inicialização.

### Recursos implementados no código
- Identificação do computador, usuário da sessão e versão do Windows.
- Inventário de CPU, memória física, discos, interfaces de rede e processos.
- Leitura das definições de serviços registradas no Windows (nome, descrição, executável, conta e tipo de inicialização).
- Leitura das entradas Run/RunOnce do usuário atual e de todos os usuários.
- Diagnóstico inicial de espaço livre em disco.
- Relatório JSON salvo localmente.
- Workflow GitHub Actions para build em Windows com .NET 10.

### Limites importantes
- O scanner de serviços lê definições no Registro; ainda não consulta o estado real (Running/Stopped) no Service Control Manager.
- Entradas de inicialização são apenas listadas. O NEXUS nunca executa os comandos encontrados.
- A coleta de eventos, atualizações e drivers ainda não foi implementada.
- O código ainda precisa ser compilado e executado em Windows real; o workflow fará essa validação quando for executado pelo GitHub Actions.

## Segurança e privacidade
- Não executa reparos nem altera Registro, serviços, processos, firewall ou configurações.
- Não solicita nem armazena credenciais.
- Não envia inventário para a internet.
- Os relatórios podem conter nome do computador, usuário, processos, nomes de serviços, caminhos de programas e interfaces de rede. Proteja os arquivos e não os compartilhe sem revisar.

## Requisitos
- Windows 10/11 x64.
- .NET 10 SDK para desenvolvimento.
- Visual Studio 2026 ou VS Code com extensão C#.

## Executar

No Windows, abra PowerShell na pasta do repositório:

```powershell
dotnet restore .\Nexus.sln
dotnet build .\Nexus.sln -c Release
dotnet run --project .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj
```

O agente grava um relatório JSON na pasta `Reports` ao lado do executável.

Para publicar uma versão portátil:

```powershell
dotnet publish .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj -c Release -r win-x64 --self-contained true
```

Saída: `src\Nexus.DesktopAgent\bin\Release\net10.0-windows\win-x64\publish\`.

## Estrutura
- `src/Nexus.DesktopAgent`: agente local Windows.
- `docs/ARCHITECTURE.md`: arquitetura e limites.
- `docs/SECURITY.md`: modelo de segurança.
- `docs/ROADMAP.md`: etapas de desenvolvimento.

**Nota:** commit no GitHub não significa que o programa foi compilado ou testado. Consulte o resultado do workflow Actions antes de considerar a entrega validada.
