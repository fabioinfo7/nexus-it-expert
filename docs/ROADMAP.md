# NEXUS IT EXPERT — Roadmap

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
- [ ] 1.16 — Interface tabular de serviços/processos, pesquisa, filtros e indicadores de recursos (somente leitura).

## Futuras fases
- [ ] Backup e recuperação com manifesto, hashes, retomada e restauração segura.
- [ ] Empacotamento portátil para SSD externo e configuração adaptativa.
- [ ] Voz, fala e continuidade multimodal.

## Regras permanentes
- IA planeja; ferramentas tipadas executam.
- Nenhum comando arbitrário produzido pelo modelo.
- Toda operação de escrita exige autorização específica, pré-checagens e auditoria.
- Nunca registrar credenciais, tokens ou conteúdo sensível desnecessário.
- Resultado só é considerado concluído após validação observável.
