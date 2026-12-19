# AURIX IT EXPERT — versão 1.29.0

Assistente portátil de suporte, diagnóstico e administração do Windows. O agente local é executado no computador atendido; o SSD portátil contém a aplicação e seus dados.

## Aplicativo desktop — versão 1.25.0

O projeto `Nexus.App` é a interface WPF nativa para Windows. Inicie `AURIX.exe` para abrir o dashboard. A primeira tela consulta o inventário real do Desktop Agent em modo somente leitura.

- Dashboard com indicadores locais de hardware, memória, processos, achados, Windows, discos, rede e serviços.
- Chat AURIX AI conectado ao Ollama local quando houver um modelo instalado.
- Diagnóstico detalhado com código, severidade, confiança, evidências e recomendação.
- Histórico local de até 30 coletas recentes.
- Exportação de relatórios técnicos em HTML ou JSON por meio de diálogo para escolher o destino.
- Gerenciador remoto com verificação WinRM HTTPS e inventário remoto somente leitura por PowerShell Remoting, usando a identidade Windows atual e Negotiate sobre HTTPS. Exige listener HTTPS/certificado válido e permissões WinRM no destino. Não solicita nem armazena senhas. A coleta inclui até 75 eventos críticos/erros/avisos por log (System e Application), dos últimos sete dias; revise os dados antes de compartilhar.
- As páginas de reparos continuam em modo informativo; nenhuma operação de alteração do Windows está habilitada.

Relatórios podem conter nome do computador, caminhos, dados de eventos e outras informações do ambiente. Revise o conteúdo antes de compartilhar. Histórico, auditorias, cadastro remoto, runtime e modelos ficam junto ao aplicativo no SSD (`Reports`, `Data` e `Runtime`); use uma pasta com permissão de gravação. A auditoria não é inviolável e herda as permissões da pasta do SSD.

## Canal local com o agente (base IPC 1.7)

`AURIXAgent.exe --pipe-server` inicia o pipe nomeado `NexusAgent-v1`, com `PipeOptions.CurrentUserOnly`, limite de 4 KB e protocolo JSON estrito. Nesta entrega, o único pedido aceito é `status`; comandos, scripts, IDs de ferramentas, argumentos e reparos são rejeitados. O canal é uma base de transporte, não uma autorização de execução. Processos sob a mesma conta Windows ainda pertencem ao mesmo limite de confiança; autenticação da UI/processo e IPC com privilégios elevados continuam pendentes.

## Análise de falhas 1.29

A coleta direcionada inclui hipóteses explicáveis para falhas de Outlook/Office, aplicativos, serviços do Windows e armazenamento. A correlação temporal entre eventos de aplicativo e serviço usa uma janela de 15 minutos e é rotulada como indício, não causalidade. As recomendações são somente leitura; nenhuma correção é executada automaticamente.

## Estado técnico

- Inventário local Windows e relatório JSON.
- Diagnóstico baseado em evidências e recomendações.
- Adaptador Ollama local e planejador/orquestrador de IA.
- Ferramentas tipadas somente leitura.
- Gate de autorização com escopo e uso único (ainda sem UI autenticada integrada).
- Catálogo de procedimentos, coleta direcionada e pré-checagens somente leitura.
- Histórico e exportação HTML/JSON integrados à UI.
- Inventário remoto somente leitura por WinRM HTTPS, incluindo hardware, discos, rede, serviços, processos, programas e eventos recentes do Windows; não executa alterações no computador remoto.

## Pré-checagens

- `AURIXAgent.exe --repair-preflight restart_service Spooler`
- `AURIXAgent.exe --repair-preflight flush_dns_cache`
- `AURIXAgent.exe --repair-preflight repair_system_files`

Nenhum serviço é reiniciado, cache DNS é limpo ou SFC/DISM é executado. Pré-checagem não é autorização.

## IA local portátil

A AURIX prepara o runtime oficial do Ollama dentro de Runtime/Ollama ao lado do executável, após confirmação do usuário. O pacote é obtido da release oficial, validado pelo digest SHA-256 publicado pelo GitHub, extraído em staging e testado com ollama.exe --version antes da substituição. Bibliotecas e diretórios auxiliares são preservados. Os modelos ficam em Data/AI/Models, sem depender de uma instalação Ollama no Windows ou de caminhos do perfil do usuário.

O runtime é iniciado pela AURIX em loopback (127.0.0.1) e associado a um Windows Job Object com KILL_ON_JOB_CLOSE, para encerrar o runtime e seus processos associados quando a aplicação fechar inesperadamente. A AURIX não adota um serviço Ollama externo já ativo na porta 11434. O primeiro download do runtime e dos modelos exige internet e espaço livre no SSD. O modelo não vem embutido no pacote.

O chat envia ao Ollama local apenas as mensagens da conversa. Inventário e logs não são anexados automaticamente.

## Publicação portátil

Em um computador Windows com .NET 10 SDK, execute scripts/Publish-Portable.ps1. O script publica a interface WPF e o agente como aplicações self-contained para Windows x64, sem exigir que o computador de destino tenha o .NET Desktop Runtime instalado. A pasta gerada inclui a estrutura Runtime/Ollama, Data/AI/Models e Reports; o runtime Ollama e os modelos são baixados depois pela própria AURIX.

A publicação não instala serviços, drivers ou componentes permanentes no Windows. A execução portátil ainda usa os recursos de CPU, RAM e GPU do computador host.

## Build

Requisitos: Windows 10/11 e .NET 10 SDK.
```powershell
dotnet restore .\Nexus.sln
dotnet build .\Nexus.sln -c Release
dotnet test .\Nexus.sln -c Release
```
O aplicativo WPF será gerado em `src\Nexus.App\bin\Release\net10.0-windows\AURIX.exe`.

Consulte docs/ARCHITECTURE.md, docs/SECURITY.md, docs/ROADMAP.md, docs/REPAIR_ENGINE.md e docs/UI_DESIGN.md.


## Comandos por voz — 1.36

O chat da AURIX inclui reconhecimento local de fala em português brasileiro e leitura falada das respostas:

- Reconhecimento de fala pelo Whisper local (CPU), sem enviar o áudio a serviços externos.
- Na primeira ativação, a AURIX solicita autorização para baixar o modelo Whisper Base (aprox. 150 MB) e o armazena em `Data/AI/Speech` no SSD. O modelo é reutilizado nas próximas sessões.
- Captura do microfone e segmentação automática da fala por pausas; a transcrição segue pelo mesmo pipeline e histórico da conversa digitada.
- A palavra-chave “AURIX” (ou “NEXUS”, como alias) ativa uma janela de conversa de 30 segundos. Diga “AURIX” antes do pedido ou “AURIX, faça ...” na mesma fala.
- A leitura das respostas usa uma voz pt-BR instalada no Windows; se não houver uma voz compatível, o texto continua disponível no chat e a interface informa a limitação.
- Botão para interromper imediatamente a fala e comando reconhecido “AURIX, pare” ou “NEXUS, pare”.

**Requisitos:** microfone funcional, conexão com a internet apenas para baixar o modelo na primeira utilização, espaço livre de aproximadamente 150 MB no SSD e runtime Microsoft Visual C++ 2015–2022 (x64) no Windows. Depois do download, o reconhecimento é local. A sessão de microfone é armada manualmente pelo usuário; ativação automática ao abrir o aplicativo e testes em diferentes microfones permanecem como etapas futuras.
