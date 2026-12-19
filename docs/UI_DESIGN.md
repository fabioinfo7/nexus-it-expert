# AURIX AI Desktop UI — versão 1.33

## Direção visual
- Linguagem visual premium e consistente em todas as telas: azul-noite/grafite, superfícies em camadas e acentos neon ciano/violeta.
- Neon usado como sinalização de foco, seleção, ação primária e estado — nunca como textura dominante atrás de grandes blocos de texto.
- Tipografia Segoe UI, hierarquia por tamanho/peso, linhas de leitura confortáveis e espaçamento deliberado.
- Cartões com raio amplo, bordas discretas, sombras suaves e acento lateral; conteúdo separado em grupos para reduzir poluição visual.
- Navegação lateral com estado ativo inequívoco; cabeçalho contextual e área de conteúdo rolável.
- Controles consistentes para botões, campos, filtros, listas, tabelas, abas, barras de progresso e dicas.
- Janelas auxiliares de central de computadores e detalhes remotos compartilham a mesma paleta e ritmo de espaçamento.
- A marca AURIX permanece vetorial e nítida em qualquer escala.

## Princípios de composição
- Uma ação principal por região; ações secundárias visualmente subordinadas.
- Espaçamento padrão em múltiplos de 4/8 px; separar seções em vez de empilhar cartões sem hierarquia.
- Evitar paredes de texto: títulos curtos, descrições com largura confortável e evidências agrupadas.
- Estados de carregamento, foco, hover, seleção e indisponibilidade devem ser visíveis e consistentes.
- Conteúdo funcional permanece prioritário: contraste alto, navegação por teclado, rolagem e redimensionamento.

## Fluxos conectados
- Visão geral: inventário local read-only e indicadores.
- AURIX AI: chat com Ollama local, quando disponível.
- Diagnóstico: achados reais com código, severidade, confiança, evidências e recomendação.
- Histórico: snapshots locais das últimas 30 coletas.
- Relatórios: exportação HTML legível e JSON estruturado, com escolha explícita do destino.
- Reparos: informativo; operações de escrita continuam bloqueadas.
- Modelos: runtime e modelos permanecem no SSD externo.
- Central remota: cadastro, conectividade, inventário, comparação e detalhes de serviços/processos.

## Privacidade e segurança
- Snapshots ficam em Reports/History ao lado do executável.
- Nenhum relatório é enviado automaticamente.
- A UI não executa reparos nesta versão.
