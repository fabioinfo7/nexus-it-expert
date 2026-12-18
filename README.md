# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração de Windows. O projeto começa com um agente local de inventário e diagnóstico **somente leitura**. Recursos que alteram o sistema serão adicionados depois com autorização explícita, validação e auditoria.

## Estado atual

**Versão:** 0.1.0-dev  
**Entrega inicial:** estrutura do projeto + agente de inventário local para Windows.

### O que já está previsto nesta base
- Identificação do computador e do Windows.
- Inventário básico de CPU, memória, discos, rede e processos.
- Relatório JSON salvo localmente.
- Diagnóstico inicial de espaço livre em disco.
- Arquitetura preparada para módulos de reparo, suporte remoto e backup.

### Segurança nesta primeira entrega
- Não executa reparos.
- Não altera registro, serviços, processos, firewall ou configurações.
- Não solicita nem armazena credenciais.
- Não envia inventário para a internet.
- Os relatórios podem conter nomes de computador, usuários, processos e interfaces de rede; mantenha-os protegidos.

## Requisitos de desenvolvimento
- Windows 11 ou Windows 10 compatível.
- .NET 10 SDK.
- Visual Studio 2026 ou Visual Studio Code com extensão C#.

## Executar em modo desenvolvimento

No Windows, abra PowerShell na pasta do repositório:

```powershell
dotnet restore .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj
dotnet run --project .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj
```

O agente cria uma pasta `Reports` ao lado do executável (ou no diretório de trabalho) e grava um relatório JSON com data e hora.

Para publicar uma versão portátil para Windows x64:

```powershell
dotnet publish .\src\Nexus.DesktopAgent\Nexus.DesktopAgent.csproj -c Release -r win-x64 --self-contained true
```

O resultado estará em `src\Nexus.DesktopAgent\bin\Release\net10.0-windows\win-x64\publish\`.

## Estrutura

- `src/Nexus.DesktopAgent`: agente local Windows.
- `docs/ARCHITECTURE.md`: arquitetura e limites.
- `docs/SECURITY.md`: modelo de segurança.
- `docs/ROADMAP.md`: etapas de desenvolvimento.

## Importante
Este repositório contém código-fonte em desenvolvimento. Um commit no GitHub não significa que o programa já foi compilado ou validado em um computador Windows. A compilação e os testes reais serão feitos nas etapas seguintes.
