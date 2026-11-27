# Grafeq Math para Windows

Aplicativo de geometria em português para desenhar com equações e desigualdades. A janela reúne as fórmulas, as peças do desenho e o plano cartesiano. Funciona offline e inclui 12 exemplos editáveis.

## Abrir o aplicativo

1. Baixe a [pasta do projeto em ZIP](https://github.com/ArturTeschdosSantos/Grafeq-math/archive/refs/heads/main.zip) e extraia o conteúdo.
2. Abra **dist/GrafeqMath.exe** no Windows com .NET Framework 4.8 ou superior da família 4.x.
3. Escolha **Circunferência** e clique em **Usar**. Na fórmula `x^2+y^2=9`, troque `=` por `<=` para preencher o disco.

![Janela do Grafeq Math com a casa construída por cinco peças](docs/interface-windows.png)

## Construir e recortar figuras

**Nova peça** acrescenta uma figura ao desenho. **Adicionar condição** limita a peça selecionada aos pontos que atendem a todas as suas condições. Para desenhar apenas o arco superior de uma circunferência, use `x^2+y^2=9` e acrescente `y>=0` à mesma peça. Se uma condição ficar incompleta durante a digitação, o editor indica o erro e preserva a última forma válida daquela peça, quando disponível.

O exemplo **Casa por fórmulas** reúne cinco peças. Selecione o telhado na lista para ver as três desigualdades que determinam seus lados. Altere a ordem, a cor e a visibilidade das peças para explorar sobreposições. **Misturar cores** permite visualizar regiões comuns.

O zoom preserva a escala em ambos os eixos. Com o gráfico em foco, use as setas para mover a vista, os sinais de mais e menos para ampliar ou reduzir e **Home** para tentar enquadrar as figuras. O ajuste procura pontos em uma região finita ao redor da vista. Em janelas estreitas, use **Gráfico** e **Peças e condições** para alternar entre as duas áreas.

| Ação | Comando |
| --- | --- |
| Criar ou abrir um projeto | Ctrl+N ou Ctrl+O |
| Salvar o projeto editável em `.grmath` | Ctrl+S |
| Salvar como | Ctrl+Shift+S |
| Exportar a imagem atual em PNG | Ctrl+E |
| Imprimir o gráfico | Ctrl+P |
| Consultar a ajuda | F1 |

## Precisão e compatibilidade

O novo aplicativo usa um motor numérico próprio para relações cartesianas. Funções trigonométricas usam radianos. O desenho depende da resolução e pode omitir pontos isolados, raízes tangenciais e detalhes menores que a malha. Por exemplo, escreva `y=x^2` para representar a parábola descrita por `(y-x^2)^2=0`.

Use o aplicativo original para abrir projetos clássicos `.gqs` e usar os recursos polares e de refinamento intervalar do GrafEq. O formato editável da nova interface é `.grmath`.

## GrafEq original e material de aula

O [pacote original do GrafEq 2.13](legacy/GrafEq-2.13-original.zip) contém os 290 arquivos da distribuição fornecida, incluindo o executável Windows, o manual, os exemplos e o ReadMe da Pedagoguery Software Inc. Extraia a pasta inteira para usá-lo. O fabricante permite redistribuir o conjunto completo e inalterado e informa que o uso é para avaliação até a obtenção de licença. As condições constam do ReadMe dentro do ZIP. O [manifesto SHA-256](legacy/manifest.sha256.json) identifica os arquivos preservados.

O [guia ilustrado em português](docs/Guia_GrafEq_formas_geometricas.pdf) descreve o programa original. As fórmulas dos exemplos podem ser exploradas no novo aplicativo. A [análise da interface](docs/UX_ANALYSIS.md) relaciona as decisões de interação às dificuldades encontradas no guia e no manual.

## Compilar e testar

No Windows, abra o PowerShell na raiz do projeto e execute os scripts abaixo. Eles usam o compilador C# e as bibliotecas WPF do .NET Framework instalado, sem solicitar pacotes da internet.

```powershell
.\scripts\build.ps1
.\scripts\test.ps1
```

O código em `src/` implementa o aplicativo independente. O script de compilação gera `dist/GrafeqMath.exe`. Os testes verificam a interpretação de fórmulas, os pixels do gráfico, a persistência dos projetos e os controles da janela.
