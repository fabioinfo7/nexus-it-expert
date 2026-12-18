# Publicação e execução portátil

## Objetivo

Gerar uma pasta que possa ser copiada para um SSD/HD externo e executada em computadores Windows compatíveis. A aplicação é publicada como self-contained para evitar exigir o .NET Desktop Runtime na máquina atendida.

## Gerar o pacote

Em Windows com .NET 10 SDK, na raiz do repositório:

    .\scripts\Publish-Portable.ps1

Para publicar em outro diretório:

    .\scripts\Publish-Portable.ps1 -OutputDirectory "D:\NEXUS-Portable"

Para Windows ARM64, use -RuntimeIdentifier win-arm64.

O script publica NEXUS.exe e NEXUSAgent.exe, cria as pastas de dados e adiciona instruções de uso. Ele não baixa Ollama nem modelos durante o build. A própria interface faz o download do runtime oficial quando o usuário confirmar.

## Estrutura esperada

    NEXUS-Portable/
      NEXUS.exe
      NEXUSAgent.exe
      LEIA-ME-PORTATIL.txt
      Runtime/
        Ollama/
      Data/
        AI/
          Models/
      Reports/
      Logs/

## Primeiro uso

1. Copie a pasta completa para o SSD externo.
2. Execute NEXUS.exe.
3. Abra a Central de modelos de IA.
4. Confirme a preparação do runtime oficial no SSD.
5. Baixe um modelo adequado à memória RAM e GPU detectadas.
6. Aguarde a inicialização e confirme o modelo ativo na interface.

A primeira preparação requer internet e espaço livre. O runtime e os modelos permanecem na pasta portátil. O computador host fornece CPU, RAM, GPU e recursos do Windows.

## Segurança e limitações

- A aplicação não adota um Ollama externo ativo na porta 11434.
- O runtime iniciado pela NEXUS é vinculado a um Windows Job Object configurado para encerrar os processos associados ao fechar o identificador.
- O pacote é self-contained, mas não inclui drivers de GPU nem elimina requisitos de permissões do Windows.
- O agente IPC é iniciado separadamente com NEXUSAgent.exe --pipe-server; a UI continua oferecendo inventário local diretamente.
- Os reparos e alterações do Windows permanecem bloqueados nesta versão.
- Não desconecte o SSD enquanto a NEXUS ou o runtime estiverem em execução.
