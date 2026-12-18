# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração do Windows. O agente local é executado no computador atendido; o SSD portátil contém a aplicação e seus dados.

## Aplicativo desktop — versão 1.8

O projeto `Nexus.App` é a interface WPF nativa para Windows. Inicie `NEXUS.exe` para abrir o dashboard. A primeira tela consulta o inventário real do Desktop Agent em modo somente leitura.

- Dashboard com indicadores locais de hardware, memória, processos, achados, Windows, discos, rede e serviços.
- Chat NEXUS AI conectado ao Ollama local quando houver um modelo instalado.
- Diagnóstico detalhado com código, severidade, confiança, evidências e recomendação.
- Histórico local de até 30 coletas recentes.
- Exportação de relatórios técnicos em HTML ou JSON por meio de diálogo para escolher o destino.
- Gerenciador remoto com verificação WinRM HTTPS e inventário remoto somente leitura por PowerShell Remoting, usando a identidade Windows atual e Negotiate sobre HTTPS. Exige nome DNS, listener HTTPS/certificado válido e permissões WinRM no destino. Não solicita nem armazena senhas.
- As páginas de reparos continuam em modo informativo; nenhuma operação de alteração do Windows está habilitada.

Relatórios podem conter nome do computador, caminhos, dados de eventos e outras informações do ambiente. Revise o conteúdo antes de compartilhar. O histórico é armazenado na pasta `Reports/History` ao lado do aplicativo; use uma pasta com permissão de gravação.

## Canal local com o agente (base IPC 1.7)

`NEXUSAgent.exe --pipe-server` inicia o pipe nomeado `NexusAgent-v1`, com `PipeOptions.CurrentUserOnly`, limite de 4 KB e protocolo JSON estrito. Nesta entrega, o único pedido aceito é `status`; comandos, scripts, IDs de ferramentas, argumentos e reparos são rejeitados. O canal é uma base de transporte, não uma autorização de execução. Processos sob a mesma conta Windows ainda pertencem ao mesmo limite de confiança; autenticação da UI/processo e IPC com privilégios elevados continuam pendentes.

## Estado técnico

- Inventário local Windows e relatório JSON.
- Diagnóstico baseado em evidências e recomendações.
- Adaptador Ollama local e planejador/orquestrador de IA.
- Ferramentas tipadas somente leitura.
- Gate de autorização com escopo e uso único (ainda sem UI autenticada integrada).
- Catálogo de procedimentos, coleta direcionada e pré-checagens somente leitura.
- Histórico e exportação HTML/JSON integrados à UI.
- Inventário remoto somente leitura por WinRM HTTPS; não executa alterações no computador remoto.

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
