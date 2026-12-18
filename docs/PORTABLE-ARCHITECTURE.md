# NEXUS — arquitetura portátil

## Princípio obrigatório

A NEXUS é executada a partir do SSD externo. Aplicativo, agente, runtime de IA, modelos, memória, configurações e relatórios devem permanecer dentro da pasta portátil. O computador hospedeiro fornece CPU, RAM, GPU e os recursos do Windows durante a sessão; não é o local de instalação dos componentes da NEXUS.

## Layout portátil previsto

```text
NEXUS/
  NEXUS.exe
  NEXUSAgent.exe
  Runtime/
    Ollama/
      ollama.exe
      [arquivos oficiais da distribuição Windows]
  Data/
    AI/
      Models/
      Config/
      Memory/
    Reports/
    Audit/
  Tools/
```

## Runtime Ollama

O gerenciador portátil procura exclusivamente `Runtime/Ollama/ollama.exe`, inicia `ollama serve` como processo filho e define `OLLAMA_MODELS` para `Data/AI/Models`. Não procura Ollama no PATH, não adota um servidor externo já aberto na porta 11434 e não instala serviços no Windows. O processo iniciado pela NEXUS é encerrado ao fechar o aplicativo.

A distribuição binária oficial do Ollama e seus arquivos auxiliares ainda precisam ser colocados no pacote portátil numa etapa de empacotamento própria. O runtime não é baixado nem instalado por esta entrega.\n\nO gerenciador de modelos usa somente o endpoint loopback do runtime iniciado pela NEXUS. O download é solicitado por identificador de modelo validado, recebe progresso NDJSON e só considera concluído quando o Ollama envia status `success`. Os arquivos são gravados no diretório `OLLAMA_MODELS` definido pelo runtime; não há download direto para pastas do perfil do usuário.

## Segurança e limitações

- O endpoint fica restrito a `127.0.0.1:11434`.
- Modelos e dados ficam na pasta `Data` do SSD.
- A primeira execução não exige privilégios administrativos para iniciar o processo em espaço de usuário.
- Drivers de GPU e componentes do próprio Windows continuam sendo dependências do computador hospedeiro; a NEXUS não instala drivers silenciosamente.
- Se a pasta do SSD estiver sem permissão de escrita, o armazenamento portátil não poderá funcionar corretamente.
- A instalação/atualização automática e verificada do runtime, download retomável de modelos, seleção adaptativa por hardware e publicação self-contained ainda são etapas futuras.
