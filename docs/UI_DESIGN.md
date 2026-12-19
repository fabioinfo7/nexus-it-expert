# AURIX Desktop UI — versão 1.5

## Identidade visual
- Interface WPF nativa, tema grafite/azul profundo, superfícies com contraste, gradientes e acentos neon ciano/violeta. A marca vetorial AURIX é desenhada diretamente em WPF, sem bitmap externo.
- Navegação lateral: Visão geral, AURIX AI, Diagnóstico, Reparos e ações, Histórico e Relatórios.
- Tipografia Segoe UI, hierarquia visual clara e densidade adequada para suporte técnico.

## Fluxos conectados
- Visão geral: inventário local read-only e indicadores.
- AURIX AI: chat com Ollama local, quando disponível.
- Diagnóstico: achados reais com código, severidade, confiança, evidências e recomendação.
- Histórico: snapshots locais das últimas 30 coletas.
- Relatórios: exportação HTML legível e JSON estruturado, com escolha explícita do destino.
- Reparos: informativo; operações de escrita continuam bloqueadas.

## Privacidade e segurança
- Os snapshots ficam em Reports/History ao lado do executável; a aplicação precisa de permissão de gravação.
- O HTML exportado inclui evidências e resumo de inventário; o JSON contém o relatório completo.
- O usuário escolhe o caminho do arquivo exportado e deve revisar dados locais antes de compartilhar.
- Nenhum relatório é enviado automaticamente.
- A UI não executa reparos nesta versão.
