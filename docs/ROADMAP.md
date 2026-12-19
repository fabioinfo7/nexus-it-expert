# AURIX AI — Roadmap

## Entregas validadas
- [x] 0.1–0.4 — Inventário local, scanners e núcleo de diagnóstico baseado em evidências.
- [x] 0.5–0.8 — Adaptador Ollama, planejador, Tool Manager e orquestrador read-only.
- [x] 0.9–1.0 — Catálogo de suporte, planos de investigação e coleta direcionada de evidências.
- [x] 1.1–1.3 — Gate de autorização, planejamento dry-run e pré-checagens read-only.
- [x] 1.4–1.6 — Interface desktop WPF, diagnóstico/histórico/exportação local e UI de segurança/auditoria.
- [x] 1.7 — IPC local CurrentUserOnly com protocolo limitado a status.
- [x] 1.8 — WinRM HTTPS e inventário remoto somente leitura.
- [x] 1.9 — Central de computadores, histórico remoto, status persistente e comparação de snapshots.
- [x] 1.10–1.12 — Exportação HTML/JSON, comparação de snapshots e testes automatizados (CI validado).
- [x] 1.13 — Busca, filtros e resumo visual da Central (CI validado).
- [x] 1.14 — Consulta remota detalhada de serviços e processos, somente leitura (CI validado).

## Em desenvolvimento
- [x] 1.15 — Auditoria durável das consultas remotas, com identidade do operador, resultado e contagens; sem credenciais ou dados coletados (CI validado).
- [x] 1.16 — Interface tabular de serviços/processos, pesquisa, filtros e indicadores de recursos (CI validado).
- [x] 1.26 — Eventos remotos System/Application (até 75 por log, 7 dias), exibição no inventário, comparação/exportação e auditorias no SSD portátil (aguardando CI).

## Em desenvolvimento — arquitetura portátil
- [x] 1.17 — Gerenciador inicial do runtime Ollama portátil: procura apenas o executável dentro do SSD, direciona modelos para Data/AI/Models, inicia e encerra o processo próprio, sem instalar ou adotar runtime do Windows (CI validado).\n- [x] 1.18 — Gerenciador de download de modelos pelo endpoint loopback portátil, com validação de identificador, progresso NDJSON, cancelamento e confirmação explícita de conclusão (CI pendente).

- [x] 1.29 — Análise explicável de causas prováveis a partir de assinaturas de eventos, correlação temporal limitada a 15 minutos e recomendações seguras (CI validado).\n- [x] 1.30 — Priorização transparente das hipóteses por severidade do sinal e recorrência, separada do nível de confiança; cartões de diagnóstico exibem prioridade e confiança (CI validado).\n- [x] 1.31 — Comparação local entre snapshots: identifica achados e assinaturas de eventos que reaparecem em pelo menos duas coletas; exibe persistência no Histórico sem ler mensagens completas (CI pendente).

## Futuras fases
- [ ] Backup e recuperação com manifesto, hashes, retomada e restauração segura.
- [ ] Empacotamento/atualização portátil e verificada do Ollama, download retomável de modelos, configuração adaptativa por CPU/RAM/GPU e publicação self-contained.
- [ ] Voz, fala e continuidade multimodal.

## Regras permanentes
- IA planeja; ferramentas tipadas executam.
- Nenhum comando arbitrário produzido pelo modelo.
- Toda operação de escrita exige autorização específica, pré-checagens e auditoria.
- Nunca registrar credenciais, tokens ou conteúdo sensível desnecessário.
- Resultado só é considerado concluído após validação observável.


## Identidade e experiência AURIX AI — 1.32
- [x] Renomeação da aplicação desktop e do agente para AURIX/AURIXAgent, preservando namespaces internos e dados portáteis existentes.
- [x] Marca vetorial AURIX integrada à interface WPF, com traço geométrico A e acento ciano/violeta.
- [x] Tema escuro premium com paleta neon ciano/violeta, gradientes, brilho sutil em hover e hierarquia visual atualizada.
- [ ] Validar compilação, testes e pacote portátil no CI.


## Experiência visual premium — 1.33
- [x] Nova estrutura de cabeçalho e área de conteúdo nas páginas internas, com separação visual e rolagem independente.
- [x] Cartões informativos com acento vetorial, tipografia e espaçamento aprimorados.
- [x] Navegação com estado ativo visível e feedback visual consistente.
- [x] Estilos globais para controles, tabelas, abas, listas, filtros e barras de progresso.
- [x] Atualização da central de computadores para a identidade AURIX e superfícies com maior respiro.
- [ ] Validar compilação, testes e pacote portátil no CI.
\n\n## Anexos multimodais no chat — 1.34\n- [x] Seletor de múltiplos anexos no chat, com lista visual, tamanho, remoção e limites de segurança.\n- [x] Extração local de texto de TXT, Markdown, CSV, JSON, XML, HTML, logs, configurações e código.\n- [x] Leitura de PDF e documentos DOCX, XLSX e PPTX.\n- [x] Envio de imagens JPEG/PNG no payload multimodal do Ollama; BMP/GIF/TIFF convertidos para PNG.\n- [x] Conteúdo do anexo associado à mensagem e ao histórico da conversa; aviso quando o modelo não oferece visão.\n- [ ] Validar compilação, testes e pacote portátil no CI e testar com modelos de visão.\n

## Chat multimodal — experiência de anexos 1.35
- [x] Arrastar e soltar arquivos diretamente na área de composição do chat.
- [x] Colar imagens da área de transferência com Ctrl+V, salvando-as na estrutura portátil Data/Temp.
- [x] Reutilizar o mesmo pipeline de validação, leitura e limites para seletor, arrastar/soltar e colagem.
- [ ] Validar compilação, testes e pacote portátil no CI.


## Interação por voz — 1.36
- [x] Reconhecimento local pt-BR por Whisper CPU, com modelo Base armazenado no SSD e download inicial autorizado.
- [x] Ativação e encerramento da sessão de microfone por controle explícito no chat.
- [x] Envio do texto reconhecido pelo mesmo pipeline de conversa digitada, preservando contexto e histórico.
- [x] Síntese local das respostas da AURIX, com opção para desativar a leitura.
- [x] Interrupção da fala por botão e pelos comandos “AURIX, pare” / “NEXUS, pare”.
- [x] Palavra-chave AURIX (NEXUS como alias) com janela de conversa de 30 segundos, somente após ativação manual do microfone.
- [x] Captura de áudio local e segmentação automática por silêncio para transcrição contínua.
- [ ] Validar compilação, testes e pacote portátil no CI.
- [ ] Validar reconhecimento pt-BR em computadores Windows com diferentes microfones; validar síntese com voz pt-BR instalada.
- [ ] Avaliar ativação automática por palavra-chave ao abrir o aplicativo, após validação de consumo de recursos, privacidade e falsos acionamentos.
