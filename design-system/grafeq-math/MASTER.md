# Sistema de design do Grafeq Math

## Autoridade e finalidade

Este arquivo define as decisões de interface para a aplicação Windows independente do projeto. As decisões seguem o contexto educacional, a escolha de WPF com .NET Framework 4.8 e as orientações verificadas da skill UI UX Pro Max. A direção final é um workspace claro e funcional. Não usar a estrutura promocional sugerida por buscas genéricas como arquitetura da aplicação.

Este é um contrato de design e não uma lista de recursos já validados. Requisitos e casos de verificação estão em `docs/UX_ANALYSIS.md`.

## Produto e linguagem

- Plataforma: Windows, WPF, .NET Framework 4.8.
- Público: estudantes e professores que exploram geometria por fórmulas.
- Idioma: português brasileiro na interface; ponto decimal nas fórmulas.
- Nome do projeto: Grafeq Math. Não usar a aparência da interface antiga como modelo visual.
- Unidade principal: peça. Cada peça corresponde a uma relação com uma ou mais condições.
- Texto de ajuda: Uma peça aparece onde todas as suas condições são verdadeiras.
- Termos principais: Nova peça, Adicionar condição, Mostrar peça, Ajustar figura, Abrir projeto, Salvar projeto e Exportar imagem.
- Projeto e imagem são operações distintas; manter essa diferença também nos diálogos e nos filtros de arquivo.

## Layout

Usar uma única janela principal. Preservar a moldura, redimensionamento e comandos de janela do Windows. A barra superior contém abrir, salvar, exportar, imprimir e guia. Um painel esquerdo de aproximadamente 330 DIPs reúne exemplos, peças e editor; o gráfico ocupa o restante da janela.

A seleção de uma peça mostra seu nome, cor, visibilidade, remoção e campos de condição no contexto da lista. Nova peça é uma ação da lista. Adicionar condição pertence à peça selecionada. Não usar o mesmo ícone ou rótulo para essas duas operações.

Planejar a composição para 1280 por 800 DIPs e verificar uma janela de 1000 por 700 DIPs. O editor pode rolar verticalmente quando necessário; a barra de ações e os controles de navegação do gráfico devem continuar alcançáveis. Em escalas altas do Windows, preferir reorganização e rolagem de conteúdo a reduzir a fonte.

## Cores semânticas

Centralizar as cores em recursos WPF; não espalhar valores literais pelos componentes.

| Recurso sugerido | Valor | Uso |
| --- | --- | --- |
| `AppBackgroundBrush` | `#F8FAFC` | Fundo geral |
| `SurfaceBrush` | `#FFFFFF` | Editor, gráfico e superfícies principais |
| `PrimaryBrush` | `#4F46E5` | Ação principal, seleção e foco |
| `OnPrimaryBrush` | `#FFFFFF` | Texto sobre primário |
| `PrimaryHoverBrush` | `#4338CA` | Hover da ação principal |
| `PrimarySoftBrush` | `#EEF2FF` | Fundo de seleção discreto |
| `TextBrush` | `#111827` | Texto principal |
| `SecondaryTextBrush` | `#475569` | Ajuda e rótulos secundários |
| `MutedTextBrush` | `#64748B` | Informação de menor ênfase que ainda precisa ser legível |
| `DividerBrush` | `#D1D5DB` | Separadores decorativos |
| `InputBorderBrush` | `#64748B` | Limites de campos que precisam ser distinguíveis |
| `ErrorBrush` | `#B91C1C` | Erros acompanhados de mensagem |
| `ErrorBackgroundBrush` | `#FEF2F2` | Fundo de mensagem de erro |
| `GridBrush` | `#E5E7EB` | Grade decorativa do plano |
| `AxisBrush` | `#64748B` | Eixos do plano |

Texto branco sobre `#4F46E5` tem contraste aproximado de 6,3 para 1. Medir a composição final dos estados e dos controles; a tabela não dispensa verificação. Divisores decorativos podem ter baixo contraste, mas limites essenciais de controles e indicadores de foco precisam ser claramente identificáveis.

As peças usam uma paleta separada da cor de ação. Azul, verde, laranja, violeta e rosa podem distinguir relações. A lista deve sempre mostrar nome, condições e visibilidade; a cor não é a única forma de reconhecer uma peça. Regiões podem usar preenchimento mais suave, com contorno suficiente para leitura quando aplicável.

## Tipografia

| Papel | Fonte | Tamanho em DIPs | Peso |
| --- | --- | --- | --- |
| Título da área de trabalho | Segoe UI | 22 | Semibold |
| Título de seção | Segoe UI | 16 | Semibold |
| Nome de peça e ação | Segoe UI | 14 | Semibold ou normal, conforme hierarquia |
| Texto e rótulo de campo | Segoe UI | 14 | Normal |
| Fórmula editável | Consolas | 16 | Normal |
| Ajuda e estado | Segoe UI | 13 a 14 | Normal |
| Coordenadas e valores | Consolas | 13 a 14 | Normal |

Usar fontes nativas, sem baixar fontes ou exigir pacotes. Permitir quebra em ajuda e erros. Fórmulas longas podem rolar dentro do campo, preservando tamanho de leitura e acesso ao cursor. Não reduzir texto para acomodar conteúdo sem limite.

## Espaçamento e componentes

- Escala de espaçamento: 4, 8, 12, 16, 24 e 32 DIPs.
- Padding principal dos painéis: 16 DIPs.
- Espaço entre campos de condição: 8 DIPs.
- Separação entre grupos: 16 ou 24 DIPs, conforme a hierarquia.
- Raio discreto de 6 a 8 DIPs em campos e botões; evitar formas excessivamente arredondadas.
- Ações principais com altura de aproximadamente 44 DIPs; controles compactos de desktop podem usar 32 a 36 DIPs com espaçamento suficiente e equivalentes de teclado.
- Ícones vetoriais WPF consistentes, acompanhados de texto nas ações principais; não usar emojis como controles.
- Preferir bordas leves e superfícies planas; evitar gradientes, brilho, transparência decorativa e sombras em cada peça.

Preferir `Button`, `TextBox`, `CheckBox`, `ComboBox` e outros controles WPF com semântica nativa. Toda personalização deve preservar foco, navegação, estados desabilitados e nomes de automação.

## Editor e validação

Cada condição possui rótulo identificável. O usuário pode editar livremente; mensagens persistentes de erro aparecem ao aplicar ou concluir a edição, evitando alertas a cada caractere de uma expressão incompleta.

Ao falhar a validação, manter a expressão digitada, o foco na região relevante e a última figura válida. Exibir uma mensagem local como Complete a expressão após o sinal de soma, conforme a causa real, e um estado como Exibindo a última versão válida. Não apagar o gráfico nem substituir valores inválidos por zero.

O botão Adicionar condição cria um campo e leva o foco para ele. Tab navega normalmente. A ação de aplicar tem botão visível e equivalente de teclado. Não interpretar o Enter usado por composição de texto como uma ordem de aplicar.

Os estados válidos, inválidos, selecionados e ocultos precisam de sinais além da cor. Não roubar o foco a cada atualização do gráfico. Em caso de múltiplos erros após uma ação, permitir localizar cada campo afetado.

## Gráfico e camadas

- Canvas branco, grade suave, eixos legíveis e números que não colidam com as curvas.
- Escala 1 para 1 por padrão e preservada no redimensionamento.
- Zoom e pan alteram a vista, sem modificar as condições matemáticas.
- Botões visíveis para ampliar, reduzir, recentrar ou ajustar a figura; oferecer operações equivalentes de teclado.
- Foco no gráfico claramente indicado, para que atalhos de navegação não sejam acionados enquanto a pessoa digita uma fórmula.
- Ordem de desenho consistente: peças posteriores ficam à frente quando a composição usa sobreposição.
- Ocultar uma peça não remove suas condições do projeto.
- Não desenhar a fronteira de uma restrição como se fosse outra peça independente.
- Uma igualdade pode receber espessura visual de traço, mas não deve virar uma faixa matemática preenchida.

O motor é uma implementação própria e aproximada. Não reutilizar mensagens de comprovação do GrafEq nem anunciar precisão exata. Pontos isolados, singularidades e funções sem suporte precisam de comportamento testado ou limitação documentada.

## Ações de arquivo

Abrir e salvar usam diálogos nativos com filtro e extensão do formato próprio do projeto. Não apresentar `.gqs` ou `.gqf` como formatos compatíveis sem um importador específico. Exportar gera uma imagem, enquanto salvar mantém o trabalho editável. Imprimir deve usar a área matemática e preservar proporções, sem incluir os controles do editor.

Após salvar, informar o nome ou o caminho do arquivo de forma discreta. Após falha de gravação ou leitura, preservar o trabalho em memória e mostrar uma mensagem útil. Abertura de outro projeto ou exemplo não deve descartar trabalho alterado sem uma escolha clara de salvar ou cancelar.

## Teclado e acessibilidade

Tab e Shift Tab seguem a ordem visual. Definir `AutomationProperties.Name` para controles cujo conteúdo não identifica sua ação e associar rótulos aos campos. Ícones decorativos não devem duplicar nomes já fornecidos por texto.

Usar comandos e `InputBindings` para atalhos de ações de arquivo quando viável. Preservar Ctrl O para abrir e Ctrl S para salvar. O gráfico deve oferecer foco e navegação próprios, sem interceptar setas usadas pelo editor de fórmula.

Foco precisa de indicador visível com contraste; não removê-lo ao personalizar estilos. Verificar Narrador, escala de texto e alto contraste do Windows. Não afirmar conformidade integral de acessibilidade sem validação específica. Cada operação de arrastar deve ter botão ou alternativa de teclado.

## Movimento e desempenho percebido

Evitar animações decorativas e animação de entrada das curvas. Hover e seleção podem usar mudança breve de cor ou opacidade, aproximadamente 100 a 160 ms. O usuário não espera uma animação para começar a editar ou navegar.

Uma atualização demorada precisa de estado visível. Trabalho pesado de amostragem deve permitir que a interface continue respondendo. Atualizações antigas não podem substituir o resultado de uma edição mais recente. Não adicionar dependência de animação ou UI para obter efeitos simples.

## Verificação de entrega

- Confirmar a matemática dos exemplos e a separação entre peça e condição.
- Testar abrir, salvar, exportar e imprimir com resultados revisáveis.
- Verificar erro local e preservação do último gráfico válido.
- Percorrer todos os controles por teclado e verificar nomes com Narrador.
- Testar janela redimensionada e escalas do Windows em 100, 125, 150 e 200 por cento.
- Verificar contraste, foco e alto contraste do sistema.
- Confirmar ausência de recorte de rótulos e mensagens em português.
- Confirmar proporção 1 para 1 no gráfico, na exportação e na impressão.
- Identificar claramente a implementação independente e seus limites.
- Manter o pacote original proprietário separado e sem alterações.
