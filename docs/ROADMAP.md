# NEXUS IT EXPERT — Roadmap

## Concluído

- [x] 0.1 — Inventário local Windows e relatório JSON.
- [x] 0.2 — Serviços, programas instalados e eventos recentes.
- [x] 0.3 — Drivers, hotfixes e tarefas agendadas.
- [x] 0.4 — Núcleo de diagnóstico baseado em evidências.
- [x] 0.5 — Adaptador de IA local Ollama.
- [x] 0.6 — Planejador de tarefas com resposta estruturada validada.
- [x] 0.7 — Tool Manager tipado, auditoria e ferramentas somente leitura.
- [x] 0.8 — Orquestrador entre planejador e ferramentas read-only; CLI de assistência.

## Próximas entregas

- [x] 0.9 — Catálogo inicial de procedimentos de suporte, busca local por sintomas e verificações somente leitura.
- [x] 1.0 — Planos estruturados de investigação, pré-checagens declarativas e coleta local direcionada de evidências sem alterações.
- [ ] 1.0 — Pré-checagens estruturadas e coleta direcionada de evidências para procedimentos de suporte.
- [x] 1.1 — Gate de autorização explícita, escopo vinculado, uso único, expiração, auditoria de metadados e testes de bloqueio.
- [ ] 1.2 — Primeiras ações de reparo controladas, reversibilidade/backup quando aplicável e validação pós-ação.
- [ ] 1.3 — Interface desktop e chat integrado.
- [ ] 1.4 — Backup e recuperação com manifesto, hashes, retomada e restauração segura.
- [ ] 1.5 — Gerenciamento remoto autenticado, com privilégios mínimos e autorização por operação.

## Regras permanentes

- IA planeja; ferramentas tipadas executam.
- Nenhum comando arbitrário produzido pelo modelo.
- Toda operação de escrita exige autorização específica, pré-checagens e auditoria.
- Nunca registrar credenciais, tokens ou conteúdo sensível desnecessário.
- Resultado só é considerado concluído após validação observável.


## 1.2 — Repair Engine foundation
- [x] Planos tipados para reinício de serviço, limpeza de cache DNS e verificação/reparo de arquivos do Windows.
- [x] Impacto, pré-checagens e validações posteriores declarativas.
- [x] Dry-run obrigatório; nenhum executor de alteração habilitado.
- [ ] Interface local confiável e autenticação do operador.
- [ ] Pré-checagens reais e execução por ferramentas dedicadas com autorização de uso único.
