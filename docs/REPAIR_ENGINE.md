# Repair Engine

## 1.2 — Planejamento seguro

O catálogo cria planos tipados para reinício de serviço, limpeza de cache DNS e verificação/reparo de arquivos do Windows. Todos são declarados como `DryRunOnly`, não executáveis e sujeitos a aprovação explícita. As pré-checagens declarativas desta etapa não afirmam que foram executadas.

## 1.3 — Pré-checagens reais (somente leitura)

O `RepairPreflightRunner` executa verificações locais e registra status, horário e evidência:

- **restart_service:** consulta a existência e o estado do serviço, tenta enumerar dependências e verifica se o processo atual está elevado. Elevação não garante autorização para controlar o serviço.
- **flush_dns_cache:** identifica adaptadores ativos e servidores DNS configurados. Não envia consultas DNS e não limpa o cache.
- **repair_system_files:** consulta espaço livre na unidade do Windows e observa processos conhecidos de manutenção. A referência de 10 GB é um alerta conservador, não um requisito universal do DISM/SFC.

Status possíveis: `Passed`, `Failed` e `Unknown`. Uma falha de consulta não é convertida em aprovação. Os resultados são amostras do momento da coleta e devem ser repetidos imediatamente antes de qualquer futura operação.

## Limites de segurança

- Esta entrega **não executa reparos**, não reinicia serviços, não limpa cache, não inicia SFC/DISM e não altera configurações.
- `IsExecutable` permanece `false`.
- As verificações não substituem uma checagem final de permissões, backup, consentimento e impacto.
- O gate de aprovação ainda não está conectado a uma interface local autenticada.
- A coleta não é uma garantia de que a operação posterior terá sucesso.
