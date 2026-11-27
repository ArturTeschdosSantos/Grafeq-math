using System;
using System.Collections.Generic;

namespace GrafeqMath
{
    public static class MathEngineTests
    {
        private static int checks;
        private static int failures;

        public static int Main()
        {
            Test("circunferência tem contorno", Has(new[] { "x^2+y^2=9" }, 3, 0));
            Test("circunferência não preenche centro", !Has(new[] { "x^2+y^2=9" }, 0, 0));
            Test("disco inclui centro", Has(new[] { "x^2+y^2<=9" }, 0, 0));
            Test("disco inclui borda", Has(new[] { "x^2+y^2<=9" }, 0, 3));
            Test("disco exclui exterior", !Has(new[] { "x^2+y^2<=9" }, 0, 3.01));
            Test("desigualdade estrita exclui borda", !Has(new[] { "x^2+y^2<9" }, 0, 3));
            Test("elipse extremo horizontal", Has(new[] { "x^2/16+y^2/4=1" }, 4, 0));
            Test("elipse extremo vertical", Has(new[] { "x^2/16+y^2/4=1" }, 0, -2));
            Test("elipse exclui exterior", !Has(new[] { "x^2/16+y^2/4=1" }, 4, 1));
            Test("parábola lado positivo", Has(new[] { "y=x^2" }, 2, 4));
            Test("parábola simétrica", Has(new[] { "y=x^2" }, -2, 4));
            Test("parábola vértice", Has(new[] { "y=x^2" }, 0, 0));
            Test("coroa inclui entre raios", Has(new[] { "4<=x^2+y^2<=9" }, 2.5, 0));
            Test("coroa exclui centro", !Has(new[] { "4<=x^2+y^2<=9" }, 0, 0));
            Test("coroa inclui fronteira interna", Has(new[] { "4<=x^2+y^2<=9" }, 2, 0));
            Test("arco superior presente", Has(new[] { "x^2+y^2=9", "y>=0" }, 0, 3));
            Test("arco inferior recortado", !Has(new[] { "x^2+y^2=9", "y>=0" }, 0, -3));
            Test("restrição não vira contorno extra", !Has(new[] { "x^2+y^2=9", "y>=0" }, 1, 0));
            Test("segmento extremo inicial", Has(new[] { "y=2*x+1", "-1<=x<=2" }, -1, -1));
            Test("segmento extremo final", Has(new[] { "y=2*x+1", "-1<=x<=2" }, 2, 5));
            Test("segmento exclui extensão", !Has(new[] { "y=2*x+1", "-1<=x<=2" }, 3, 7));
            Test("triângulo interior", Has(new[] { "y>=0", "y<=x+3", "y<=-x+3" }, 0, 1));
            Test("triângulo vértice", Has(new[] { "y>=0", "y<=x+3", "y<=-x+3" }, 0, 3));
            Test("triângulo exclui acima", !Has(new[] { "y>=0", "y<=x+3", "y<=-x+3" }, 2, 2));
            Test("retângulo limite decimal", Has(new[] { "-.6<=x<=.6", "-2<=y<=0" }, .6, -2));
            Test("losango com barras", Has(new[] { "|x|+|y|<=3" }, -1, -2));
            Test("barras aninhadas", Has(new[] { "y=||x||" }, -3, 3));
            Test("disco deslocado no centro", Has(new[] { "(x-2)^2+(y+1)^2<=9" }, 2, -1));
            Test("disco deslocado na borda", Has(new[] { "(x-2)^2+(y+1)^2<=9" }, 5, -1));
            Test("potência associativa à direita", Has(new[] { "y=2^3^2" }, 0, 512));
            Test("menos unário abaixo de potência", Has(new[] { "y=-x^2" }, 3, -9));
            Test("potência de base negativa agrupada", Has(new[] { "y=(-x)^2" }, 3, 9));
            Test("expoente negativo", Has(new[] { "y=2^-2" }, 0, .25));
            Test("precedência multiplicativa", Has(new[] { "y=2+3*4" }, 0, 14));
            Test("notação científica", Has(new[] { "y=1.25e-2*x" }, 2, .025));
            Test("constante pi e seno", Has(new[] { "y=sin(pi/2)" }, 0, 1));
            Test("constante e e log natural", Has(new[] { "y=ln(e)" }, 0, 1));
            Test("log decimal", Has(new[] { "y=log(100)" }, 0, 2));
            Test("cos tangente exp", Has(new[] { "y=cos(0)+tan(0)+exp(0)" }, 0, 2));
            Test("min max", Has(new[] { "y=max(min(x,2),-1)" }, -3, -1));
            Test("sqrt domínio válido", Has(new[] { "y=sqrt(x)" }, 4, 2));
            Test("sqrt exclui domínio inválido", !Has(new[] { "y=sqrt(x)" }, -1, 0));
            Test("divisão por zero não pertence", !Has(new[] { "y=1/x" }, 0, 0));
            Test("subexpressão indefinida não é cancelada", !Has(new[] { "y=0*(1/x)" }, 0, 0));
            Test("potência não mascara indefinição", !Has(new[] { "y=(1/x)^0" }, 0, 1));
            Test("overflow não pertence", !Has(new[] { "y=exp(x)" }, 1000, 0));
            Test("ponto isolado reconhecido", Has(new[] { "x^2+y^2=0" }, 0, 0));
            Test("igualdade usa tolerância", MathEngine.Compile(new[] { "x=1" }).Contains(1.0001, 0, .001));
            Test("desigualdade não usa tolerância", !MathEngine.Compile(new[] { "x<=1" }).Contains(1.0001, 0, .001));
            Test("NaN rejeitado", !MathEngine.Compile(new[] { "x>=0" }).Contains(double.NaN, 0, .001));
            Test("Unicode menor ou igual", Has(new[] { "x≤3" }, 3, 0));
            Test("Unicode maior ou igual", Has(new[] { "x≥-3" }, -3, 0));
            CompiledRelation chain = MathEngine.Compile(new[] { "-3<=x<=3", "y=0" });
            Test("cadeia gera duas restrições", chain.Constraints.Count == 3);
            Test("sinal de resíduo previsível", Math.Abs(chain.Constraints[0].Evaluate(0, 0) + 3) < 1e-12);
            Test("flag de igualdade", chain.HasEquality && chain.Constraints[2].IsEquality);
            Test("região pura não tem igualdade", !MathEngine.Compile(new[] { "x<=3" }).HasEquality);
            Reject("sem condições", new string[0]);
            Reject("condição vazia", new[] { " " });
            Reject("sem comparador", new[] { "x^2+y^2" });
            Reject("nome desconhecido", new[] { "y=foo(x)" });
            Reject("case sensível", new[] { "Y=x" });
            Reject("sem multiplicação explícita", new[] { "y=2x" });
            Reject("caractere inseguro", new[] { "y=x;System.IO.File.Delete()" });
            Reject("decimal com vírgula", new[] { "y=0,5*x" });
            Reject("múltiplos pontos", new[] { "y=1.2.3" });
            Reject("expoente numérico incompleto", new[] { "y=1e+" });
            Reject("constante infinita", new[] { "y=1e9999" });
            Reject("parênteses abertos", new[] { "y=(x+1" });
            Reject("parênteses invertidos", new[] { "y=x)+1(" });
            Reject("barra não fechada", new[] { "y=|x" });
            Reject("comparação incompleta", new[] { "x<=" });
            Reject("comparação duplicada", new[] { "x==2" });
            Reject("aridade função", new[] { "y=sin(x,2)" });
            Reject("aridade min", new[] { "y=min(x)" });
            Reject("fórmula longa", new[] { "y=" + new string('1', 2048) });
            Reject("profundidade excessiva", new[] { "y=" + new string('(', 80) + "x" + new string(')', 80) });
            List<string> tooMany = new List<string>();
            for (int i = 0; i < 65; i++) tooMany.Add("x>=0");
            Reject("condições em excesso", tooMany.ToArray());
            Console.WriteLine("{0} verificações; {1} falhas.", checks, failures);
            return failures == 0 ? 0 : 1;
        }

        private static bool Has(string[] conditions, double x, double y)
        {
            return MathEngine.Compile(conditions).Contains(x, y, 1e-9);
        }

        private static void Test(string name, bool success)
        {
            checks++;
            if (!success) { failures++; Console.WriteLine("FALHOU: " + name); }
        }

        private static void Reject(string name, string[] conditions)
        {
            bool rejected = false;
            try { MathEngine.Compile(conditions); }
            catch (FormatException ex) { rejected = !string.IsNullOrWhiteSpace(ex.Message); }
            Test(name, rejected);
        }
    }
}
