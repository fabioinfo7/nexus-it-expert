# Repair Engine — versão 1.2

## Escopo desta entrega

A versão 1.2 introduz planos tipados para três procedimentos locais: reiniciar um serviço Windows específico, limpar o cache DNS e verificar/reparar arquivos protegidos do Windows. O construtor descreve impacto, pré-checagens e validações posteriores.

**Nenhum procedimento é executado nesta versão.** Todo plano recebe `ExecutionMode=DryRunOnly`, `IsExecutable=false`, risco `RequiresApproval` e pré-checagens com status `NotRun`. A geração do plano não prova que o computador foi inspecionado nem que as condições estão atendidas.

## Segurança

- IDs de operação fixos; não existe executor genérico de comandos.
- Argumentos validados por operação; parâmetros extras são rejeitados.
- Nome de serviço aceita somente letras ASCII, números, ponto, hífen e sublinhado.
- O plano informa alvo, impacto, pré-checagens e critérios de validação.
- A propriedade `RequiresApproval` classifica o risco; não significa que a autorização foi concedida.
- A API de aprovação ainda não está integrada a uma interface local confiável.

## Requisitos antes da execução real

1. Interface local confiável que autentique o operador e mostre ação, alvo e impacto.
2. Pré-checagens reais, com evidências e tratamento de resultados desconhecidos.
3. Grant de uso único ligado à sessão autenticada.
4. Executor dedicado por operação, sem shell arbitrário.
5. Auditoria persistente protegida, cancelamento e timeout.
6. Validação posterior independente e resultado inconclusivo quando não houver evidência suficiente.
7. Estratégia de recuperação/reversão quando tecnicamente possível.
