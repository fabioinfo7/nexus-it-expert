# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração de Windows. O agente local começa em modo **somente leitura**. Recursos que alteram o sistema serão adicionados com autorização explícita, validação e auditoria.

## Estado atual

**Versão:** 0.2.0-dev  
**Entrega:** inventário local de hardware, Windows, discos, rede, processos, serviços, inicialização e eventos recentes.

### Recursos implementados no código
- Identificação do computador, usuário da sessão e versão do Windows.
- Inventário de CPU, memória física, discos, interfaces de rede e processos.
- Leitura das definições de serviços registradas no Windows e estado real consultado pelo Service Control Manager.
- Leitura das entradas Run/RunOnce do usuário atual e de todos os usuários.
- Inventário de programas registrados no Windows (HKLM/HKCU, visões 32/64 bits), sem executar comandos de instalação ou remoção.
- Amostra limitada de avisos e erros dos logs System e Application, dos últimos sete dias (até 75 por log).
- Diagnóstico inicial de espaço livre em disco.
- Relatório JSON salvo localmente.
- Build e testes automatizados pelo GitHub Actions em Windows.

### Limites importantes
- A coleta de eventos é limitada a System e Application; não substitui uma análise forense completa.
- Eventos podem conter nomes de usuário, caminhos, nomes de dispositivos e outros dados sensíveis. O relatório permanece local e deve ser protegido.
- Entradas de inicialização são apenas listadas. O NEXUS nunca executa os comandos encontrados.
- Atualizações instaladas, drivers e tarefas agendadas ainda não foram inventariados. Programas portáteis ou aplicativos que não registram a desinstalação no Registro podem não aparecer.
- A compilação automatizada no GitHub não substitui a validação no seu Windows 11 real.

## Segurança e privacidade
- Não executa reparos nem altera Registro, serviços, processos, firewall ou configurações.
- Não solicita nem armazena credenciais.
- Não envia inventário ou logs para a internet.
- Os relatórios podem conter nome do computador, usuário, processos, nomes de serviços, caminhos de programas, eventos e interfaces de rede. Proteja os arquivos e revise antes de compartilhar.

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

O agente grava um relatório JSON na pasta `Reports` ao lado do executável.

Para publicar uma versão portátil:

```powershell
dotnet publish .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj -c Release -r win-x64 --self-contained true
```

Saída: `src\Nexus.DesktopAgent\bin\Release\net10.0-windows\win-x64\publish\`.

## Estrutura
- `src/Nexus.DesktopAgent`: agente local Windows.
- `tests/Nexus.DesktopAgent.Tests`: testes automatizados.
- `docs/ARCHITECTURE.md`: arquitetura e limites.
- `docs/SECURITY.md`: modelo de segurança.
- `docs/ROADMAP.md`: etapas de desenvolvimento.

**Nota:** commit no GitHub não significa que o programa foi compilado ou testado. Consulte o resultado do workflow Actions antes de considerar a entrega validada.
