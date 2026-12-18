# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração do Windows. O agente local é executado no computador atendido; o SSD portátil contém a aplicação e seus dados.

## Estado atual

**Versão:** 1.1.0-dev  
**Entrega:** inventário Windows, diagnóstico baseado em regras, adaptador Ollama local, planejador de IA e orquestrador integrado a ferramentas tipadas de leitura.

### Recursos implementados

- Inventário de hardware, Windows, discos, rede, processos, serviços, programas, drivers, hotfixes, tarefas e eventos.
- Diagnóstico com regras transparentes, evidências, recomendações e confiança.
- Relatório JSON local.
- Cliente Ollama local: disponibilidade, modelos e chat por API HTTP local.
- Planejador de tarefas por IA com JSON validado e allowlist.
- Orquestrador que conecta planos a ferramentas explicitamente registradas.
- Execução automática restrita a ferramentas locais somente leitura e sem argumentos gerados pelo modelo.
- Gate de autorização explícita para ferramentas RequiresApproval: escopo vinculado à ferramenta, alvo, hash dos argumentos, sessão e ator.
- Consentimento de uso único, com desafio de confirmação, até três tentativas, expiração curta e bloqueio por padrão.
- Auditoria de metadados da autorização sem armazenar argumentos, códigos de confirmação ou tokens.
- Auditoria em memória limitada a metadados; argumentos e conteúdo não são registrados.
- Testes automatizados no GitHub Actions (Windows).

## Investigação estruturada e evidências direcionadas

Gere um plano antes de coletar evidências:

```powershell
NEXUSAgent.exe --support-plan "Meu Outlook não abre"
NEXUSAgent.exe --support-evidence "outlook-wont-start"
```

O plano lista pré-checagens ainda não realizadas, perguntas e evidências previstas. A coleta é local e somente leitura, seleciona campos relevantes para o procedimento e omite mensagens integrais de eventos, nome de usuário e nome do computador. Não envia dados nem grava relatório automaticamente. Revise qualquer saída antes de compartilhar.

## Catálogo de suporte Windows

A consulta local de procedimentos não depende de Ollama:

```powershell
NEXUSAgent.exe --support-guide "Meu Outlook não abre"
NEXUSAgent.exe --support-guide "Estou sem internet no Wi-Fi"
```

O catálogo organiza perguntas de esclarecimento, verificações somente leitura, evidências a coletar e próximos passos possíveis. A correspondência por palavras-chave é apenas uma triagem inicial, não um diagnóstico confirmado. Nenhum comando é executado e nenhuma configuração é alterada.

## Assistência por IA

Com o Ollama em execução e um modelo instalado:

```powershell
NEXUSAgent.exe --ai-status
NEXUSAgent.exe --ai-models
NEXUSAgent.exe --ai-assist "Meu Outlook não abre. Investigue o computador."
```

O comando de assistência envia somente o pedido digitado ao modelo local. O modelo retorna um plano estruturado; o orquestrador valida as ferramentas e executa apenas as ferramentas read-only cadastradas. Os resultados são exibidos em JSON no terminal.

## Limites e segurança atuais

- A assistência por IA ainda é uma interface CLI; a interface gráfica/chat integrado não foi implementada.
- A ferramenta de evento exige campos estruturados fornecidos pelo usuário; a integração atual não inventa nem preenche esses dados.
- Não há execução de PowerShell arbitrário, scripts gerados pela IA ou comandos genéricos.
- Ferramentas RequiresApproval e Restricted são bloqueadas no próprio Tool Registry até existir um fluxo explícito de autorização.
- O gate é infraestrutura em memória para integração com uma futura interface confiável; ainda não há interface de aprovação nem reparos reais. Reiniciar o processo elimina desafios e autorizações pendentes.
- Ainda não há instalação/remoção de programas, memória persistente, backup ou acesso remoto.
- Ollama e modelos são instalados separadamente pelo usuário.
- Inventário e logs não são enviados automaticamente para serviços online.

## Desenvolvimento

Abra `Nexus.sln` no Visual Studio 2022+ com .NET 10 SDK, ou use:

```powershell
dotnet restore .\Nexus.sln
dotnet test .\Nexus.sln
dotnet build .\Nexus.sln -c Release
```

Consulte [Architecture](docs/ARCHITECTURE.md), [Security](docs/SECURITY.md) e [Roadmap](docs/ROADMAP.md).


## Repair Engine 1.2
A versão 1.2 adiciona planejamento tipado de reparos em modo dry-run. Consulte [docs/REPAIR_ENGINE.md](docs/REPAIR_ENGINE.md). Nenhuma alteração real no Windows é executada nesta etapa.
