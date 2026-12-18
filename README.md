# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração do Windows. O agente local é executado no computador atendido; o SSD portátil contém a aplicação e seus dados.

## Aplicativo desktop — versão 1.4

O projeto `Nexus.App` é a interface WPF nativa para Windows. Inicie `NEXUS.exe` para abrir o dashboard. A primeira tela consulta o inventário real do Desktop Agent em modo somente leitura.

- Dashboard escuro premium com navegação lateral e indicadores de hardware, memória, processos, achados, Windows, discos, rede e serviços.
- Chat NEXUS AI conectado ao Ollama local quando houver um modelo instalado.
- Áreas preparadas para diagnóstico detalhado, reparos, histórico e relatórios.
- Indicadores de estado do agente e da disponibilidade da IA.

As páginas que ainda não têm integração completa são identificadas como áreas em preparação. A interface não executa ações de alteração do Windows nesta versão.

## Estado técnico
- Inventário local Windows e relatório JSON.
- Diagnóstico baseado em evidências e recomendações.
- Adaptador Ollama local e planejador/orquestrador de IA.
- Ferramentas tipadas somente leitura.
- Gate de autorização com escopo e uso único (ainda sem UI autenticada integrada).
- Catálogo de procedimentos e coleta de evidências direcionada.
- Pré-checagens reais somente leitura para procedimentos de reparo.

## Pré-checagens
- `NEXUSAgent.exe --repair-preflight restart_service Spooler`
- `NEXUSAgent.exe --repair-preflight flush_dns_cache`
- `NEXUSAgent.exe --repair-preflight repair_system_files`

Nenhum serviço é reiniciado, cache DNS é limpo ou SFC/DISM é executado. Pré-checagem não é autorização.

## IA local
Instale e inicie Ollama separadamente e baixe um modelo compatível. A NEXUS detecta os modelos locais; nenhum modelo vem embutido no aplicativo. O chat envia ao Ollama local apenas as mensagens da conversa. Inventário e logs não são anexados automaticamente.

## Build
Requisitos: Windows 10/11 e .NET 10 SDK.
```powershell
dotnet restore .\Nexus.sln
dotnet build .\Nexus.sln -c Release
dotnet test .\Nexus.sln -c Release
```
O aplicativo WPF será gerado em `src\Nexus.App\bin\Release\net10.0-windows\NEXUS.exe`.
Consulte docs/ARCHITECTURE.md, docs/SECURITY.md, docs/ROADMAP.md, docs/REPAIR_ENGINE.md e docs/UI_DESIGN.md.
