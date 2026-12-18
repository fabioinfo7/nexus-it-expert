# NEXUS IT EXPERT

Assistente portátil de suporte, diagnóstico e administração de Windows. O agente local começa em modo **somente leitura**. Recursos que alteram o sistema serão adicionados com autorização explícita, validação e auditoria.

## Estado atual

**Versão:** 0.5.0-dev  
**Entrega:** inventário local de hardware, Windows, discos, rede, processos, serviços, programas, drivers, atualizações, tarefas agendadas, eventos recentes e núcleo inicial de diagnóstico baseado em regras.

### Recursos implementados no código
- Identificação do computador, usuário da sessão e versão do Windows.
- Inventário de CPU, memória física, discos, interfaces de rede e processos.
- Leitura das definições de serviços registradas no Windows e estado real consultado pelo Service Control Manager.
- Leitura das entradas Run/RunOnce do usuário atual e de todos os usuários.
- Inventário de programas registrados no Windows (HKLM/HKCU, visões 32/64 bits), sem executar comandos de instalação ou remoção.
- Inventário de drivers Plug and Play assinados via WMI, com dispositivo, fabricante, versão, data, INF e assinatura quando disponíveis.
- Inventário de hotfixes retornados por `Win32_QuickFixEngineering`.
- Listagem limitada de tarefas agendadas a partir do cache do Task Scheduler, com caminho, identificador e presença do arquivo de definição.
- Amostra limitada de avisos e erros dos logs System e Application, dos últimos sete dias (até 75 por log).
- Diagnóstico inicial de espaço livre em disco.
- Núcleo de diagnóstico com regras transparentes para erros recorrentes, entradas de inicialização com executável explicitamente identificável ausente, tarefas sem arquivo de definição e drivers reportados como não assinados.
- Achados incluem código estável, severidade, evidências, recomendação e confiança.
- Correlação conservadora entre serviços automáticos atualmente parados e eventos recentes do Service Control Manager (últimas 24 horas), quando a mensagem menciona explicitamente o serviço.
- Relatório JSON salvo localmente.
- Cliente inicial para Ollama local: verificação de disponibilidade, listagem de modelos e chat por API HTTP local.
- Comandos `--ai-status` e `--ai-models` para verificar a instalação do Ollama.
- Build e testes automatizados pelo GitHub Actions em Windows.

### Como interpretar os diagnósticos
- Um achado é uma hipótese para investigação, não uma prova de causa raiz.
- Três ou mais eventos Error com o mesmo log, origem e ID geram um alerta de recorrência; isso não significa que sejam a causa do sintoma.
- Entradas de inicialização só são verificadas quando o caminho do executável é absoluto e pode ser identificado sem ambiguidade.
- Uma tarefa sem arquivo correspondente pode refletir cache desatualizado.
- Um driver reportado como não assinado merece revisão, mas não é automaticamente malicioso.
- Serviços parados não são classificados automaticamente como defeituosos: muitos são acionados sob demanda ou por gatilhos. O alerta de serviço exige também evento recente compatível do Service Control Manager, correspondência textual com o serviço e estado parado observado.
- Confiança expressa a força da regra e da evidência disponível, não uma probabilidade estatística calibrada.
- A correlação de serviços usa uma janela de 24 horas e IDs conhecidos de falha do Service Control Manager; diferenças de idioma ou formato das mensagens podem impedir a correspondência.

### Limites importantes
- A coleta de eventos é limitada a System e Application; não substitui uma análise forense completa.
- Eventos podem conter nomes de usuário, caminhos, nomes de dispositivos e outros dados sensíveis. O relatório permanece local e deve ser protegido.
- Entradas de inicialização são apenas listadas. O NEXUS nunca executa os comandos encontrados.
- A consulta `Win32_QuickFixEngineering` não representa todos os canais/tipos de atualização do Windows. O scanner de tarefas consulta o cache do Agendador e não informa estado de execução, gatilhos ou próxima execução. Drivers sem metadados WMI não aparecem. Programas portáteis ou aplicativos que não registram a desinstalação no Registro podem não aparecer.
- A compilação automatizada no GitHub não substitui a validação no seu Windows 11 real.

### Integração de IA local (base inicial)
- O cliente conversa apenas com o endpoint loopback padrão do Ollama (`127.0.0.1:11434`); endpoints remotos são rejeitados.
- Nenhum modelo é instalado ou baixado automaticamente.
- O cliente de chat envia somente as mensagens explicitamente fornecidas; não anexa inventário, eventos, relatórios ou credenciais.
- A API de chat não habilita ferramentas, execução de comandos ou chamadas de função.
- Ainda não existe interface conversacional integrada ao agente nem planejamento de tarefas por IA.
- A seleção final do modelo depende de medir RAM, GPU/VRAM e desempenho no computador de destino.

## Segurança e privacidade
- Não executa reparos nem altera Registro, serviços, processos, firewall ou configurações.
- Não solicita nem armazena credenciais.
- Não envia inventário ou logs para a internet.
- Os relatórios podem conter nome do computador, usuário, processos, nomes de serviços, caminhos de programas e tarefas, identificadores de dispositivos, eventos e interfaces de rede. Proteja os arquivos e revise antes de compartilhar.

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
