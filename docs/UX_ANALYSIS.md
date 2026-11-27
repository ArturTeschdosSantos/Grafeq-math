# Do guia do GrafEq à interface para Windows

O guia ensina a construir figuras a partir de uma pergunta. Quais pontos do plano satisfazem a fórmula? Para manter essa relação visível durante a aula, o Grafeq Math reúne a condição que o aluno edita e a figura que ela produz na mesma janela. A análise abaixo usa as atividades do [guia ilustrado em português](Guia_GrafEq_formas_geometricas.pdf) e os fluxos descritos no manual que acompanha o [GrafEq 2.13](../legacy/GrafEq-2.13-original.zip).

## O que mudou para quem desenha

| Atividade do guia | O que o aluno precisa descobrir no GrafEq 2.13 | Como realizar a atividade no Grafeq Math |
| --- | --- | --- |
| Passar de circunferência a disco (p. 1–2) | Confirmar a primeira relação, criar uma vista cartesiana e configurar a proporção | Escolher **Circunferência**, clicar em **Usar** e trocar `=` por `<=`. A figura se atualiza ao lado da fórmula. |
| Deslocar ou redimensionar uma curva (p. 3) | Voltar da vista à janela algébrica para editar a relação | Editar o centro ou o raio no painel de condições. Uma fórmula incompleta recebe um aviso e o último desenho válido da peça continua visível. |
| Recortar uma circunferência (p. 4) | Usar Tab para inserir outra condição na mesma relação | Clicar em **Adicionar condição** e digitar `y>=0`. O resultado é o arco superior. |
| Montar uma casa com cinco relações (p. 5) | Criar cada relação no mesmo gráfico, definir sua cor e controlar a ordem de sobreposição | **Nova peça** acrescenta um elemento independente. O exemplo **Casa por fórmulas** permite selecionar corpo, telhado, porta ou janelas e editar cada parte. |
| Explorar o gráfico (p. 2 e 6) | Localizar modos de zoom, cor e eixos nas ferramentas de vista | Ampliar, reduzir, mostrar eixos e ativar a grade diretamente no gráfico. As duas direções usam a mesma escala, inclusive quando a janela muda de tamanho. |
| Guardar o trabalho e usar a imagem em aula (p. 6) | Distinguir a gravação do gráfico da exportação da vista | **Salvar projeto** guarda as peças, fórmulas, cores e o enquadramento em `.grmath`. **Exportar PNG** gera uma imagem para inserir em uma atividade. |

## Duas decisões matemáticas da interface

**Separar peça e condição.** A página 4 mostra que uma segunda condição restringe o conjunto de pontos. Na página 5, a porta precisa ter sua própria cor e aparecer sobre o corpo da casa. Por isso, **Adicionar condição** atua sobre a peça selecionada e **Nova peça** atua sobre o desenho inteiro. O resultado depende de onde o aluno escreve a fórmula.

**Separar a figura da vista.** Alterar o termo constante ou uma desigualdade modifica a figura. Mover a vista e ampliar o gráfico apenas mudam o trecho observado. Com o gráfico em foco, as setas deslocam a vista e a tecla Home procura um enquadramento para as peças visíveis. A busca ocorre em uma região finita, por isso curvas abertas ou distantes podem exigir limites manuais.

## Conferência com exemplos

| Experimento | Resultado a observar |
| --- | --- |
| Comparar `x^2+y^2=9` e `x^2+y^2<=9` | Ambas as figuras têm raio 3. Só a segunda inclui a origem. |
| Adicionar `y>=0` à igualdade anterior | Resta o arco de `(-3,0)` até `(3,0)`, passando por `(0,3)`. |
| Usar `4<=x^2+y^2<=9` | Surge uma coroa de raios 2 e 3. O centro fica vazio. |
| Restringir `y=2*x+1` com `-1<=x<=2` | A reta passa a ser o segmento de `(-1,-1)` a `(2,5)`. |
| Ocultar a porta no exemplo da casa | A cor do corpo reaparece na área que a porta cobria. As outras quatro peças permanecem visíveis. |

## Alcance da nova versão

A instalação fornecida contém o executável e o material do fabricante. A nova interface e seu renderizador cartesiano foram implementados como um aplicativo Windows independente. O gráfico é uma aproximação por amostragem e pode omitir pontos isolados, raízes tangenciais e detalhes menores que a resolução. O GrafEq 2.13 distribuído no repositório permite continuar usando os projetos clássicos `.gqs`, as vistas polares e o refinamento intervalar.
