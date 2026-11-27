using System;
using System.Collections.Generic;
using System.Threading;

namespace GrafeqMath
{
    public static class RendererTests
    {
        private static int tests;
        private static void Assert(bool condition, string message)
        {
            tests++;
            if (!condition) throw new Exception("Falhou: " + message);
        }

        private static PlotLayer Layer(params string[] conditions)
        {
            return new PlotLayer { Relation = MathEngine.Compile(conditions), R = 40, G = 80, B = 200 };
        }

        private static PlotViewport View()
        {
            return new PlotViewport { Width = 240, Height = 240, UnitsPerPixel = 0.05 };
        }

        private static bool Ink(byte[] image, PlotViewport v, double x, double y, int radius)
        {
            int px = (int)Math.Floor(v.Width * 0.5 + (x - v.CenterX) / v.UnitsPerPixel);
            int py = (int)Math.Floor(v.Height * 0.5 - (y - v.CenterY) / v.UnitsPerPixel);
            for (int j = Math.Max(0, py - radius); j <= Math.Min(v.Height - 1, py + radius); j++)
                for (int i = Math.Max(0, px - radius); i <= Math.Min(v.Width - 1, px + radius); i++)
                {
                    int index = (j * v.Width + i) * 4;
                    if (image[index] < 245 || image[index + 1] < 245 || image[index + 2] < 245) return true;
                }
            return false;
        }

        private static byte[] Render(PlotViewport viewport, params PlotLayer[] layers)
        {
            return GraphRenderer.Render(layers, viewport, false, CancellationToken.None);
        }

        public static int Main()
        {
            try
            {
                PlotViewport v = View();
                byte[] circle = Render(v, Layer("x^2+y^2=9"));
                Assert(!Ink(circle, v, 0, 0, 2), "circunferência não preenche o centro");
                Assert(Ink(circle, v, 3, 0, 2), "extremo direito da circunferência");
                Assert(Ink(circle, v, -3, 0, 2), "extremo esquerdo da circunferência");
                Assert(Ink(circle, v, 0, 3, 2), "extremo superior da circunferência");
                Assert(Ink(circle, v, 0, -3, 2), "extremo inferior da circunferência");
                Assert(!Ink(circle, v, 4, 4, 2), "sem traços fora da circunferência");
                byte[] disk = Render(v, Layer("x^2+y^2<=9"));
                Assert(Ink(disk, v, 0, 0, 1), "disco preenche centro");
                Assert(Ink(disk, v, 2.5, 0, 1), "disco preenche região interna");
                Assert(!Ink(disk, v, 3.5, 0, 1), "disco exclui exterior");
                byte[] ellipse = Render(v, Layer("x^2/16+y^2/4=1"));
                Assert(Ink(ellipse, v, 4, 0, 2), "elipse tem semieixo horizontal quatro");
                Assert(Ink(ellipse, v, 0, 2, 2), "elipse tem semieixo vertical dois");
                Assert(!Ink(ellipse, v, 0, 0, 1), "elipse não preenche interior");
                byte[] annulus = Render(v, Layer("4<=x^2+y^2<=9"));
                Assert(!Ink(annulus, v, 0, 0, 2), "coroa tem centro vazio");
                Assert(Ink(annulus, v, 2.5, 0, 1), "coroa contém faixa entre raios");
                byte[] semi = Render(v, Layer("x^2+y^2=9", "y>=0"));
                Assert(Ink(semi, v, 0, 3, 2), "restrição conserva arco superior");
                Assert(!Ink(semi, v, 0, -3, 2), "restrição remove arco inferior");
                Assert(!Ink(semi, v, 0, 0, 2), "restrição não desenha diâmetro extra");
                byte[] segment = Render(v, Layer("y=2*x+1", "-1<=x<=2"));
                Assert(Ink(segment, v, 0, 1, 2), "segmento contém ponto intermediário");
                Assert(!Ink(segment, v, -2, -3, 2), "segmento exclui prolongamento");
                byte[] triangle = Render(v, Layer("y>=0", "y<=x+3", "y<=-x+3"));
                Assert(Ink(triangle, v, 0, 1, 1), "triângulo preenche interior");
                Assert(!Ink(triangle, v, 0, -1, 1), "triângulo exclui abaixo da base");
                Assert(!Ink(triangle, v, 3, 2, 1), "triângulo respeita lados");
                byte[] reciprocal = Render(v, Layer("y=1/x"));
                Assert(Ink(reciprocal, v, 1, 1, 2), "hipérbole contém ramo real");
                Assert(!Ink(reciprocal, v, 0, 0, 2), "polo não cria reta vertical artificial");
                PlotViewport offsetView = View(); offsetView.CenterX = 0.023; offsetView.CenterY = 0.017;
                byte[] offsetPole = Render(offsetView, Layer("y=1/x"));
                Assert(!Ink(offsetPole, offsetView, 0, 0, 2), "polo fora da malha também não cria ponte");
                byte[] scaled = Render(v, Layer("1e-20*(x^2+y^2)=9e-20"));
                Assert(Ink(scaled, v, 3, 0, 2), "resíduo muito pequeno preserva contorno");
                Assert(!Ink(scaled, v, 0, 0, 2), "resíduo pequeno não colore tudo como zero");
                byte[] root = Render(v, Layer("y=sqrt(x)"));
                Assert(Ink(root, v, 4, 2, 2), "raiz quadrada representa domínio positivo");
                Assert(!Ink(root, v, -2, 2, 2), "raiz não desenha domínio inválido");
                PlotLayer hidden = Layer("x^2+y^2<=9"); hidden.Visible = false;
                Assert(!Ink(Render(v, hidden), v, 0, 0, 2), "peça invisível não é desenhada");
                PlotLayer body = Layer("-3<=x<=3", "-2<=y<=1"); body.R = 200; body.G = 160; body.B = 80;
                PlotLayer door = Layer("-0.6<=x<=0.6", "-2<=y<=0"); door.R = 70; door.G = 40; door.B = 20;
                byte[] house = Render(v, body, door);
                byte[] doorOnly = Render(v, door);
                int centerDoor = ((int)(v.Height * 0.5 + 1 / v.UnitsPerPixel) * v.Width + v.Width / 2) * 4;
                Assert(house[centerDoor + 2] == doorOnly[centerDoor + 2], "sem Blend peça superior substitui preenchimento anterior");
                byte[] mixed = GraphRenderer.Render(new PlotLayer[] { body, door }, v, true, CancellationToken.None);
                byte[] mixedDoorOnly = GraphRenderer.Render(new PlotLayer[] { door }, v, true, CancellationToken.None);
                Assert(mixed[centerDoor + 2] != mixedDoorOnly[centerDoor + 2], "Blend combina cores da sobreposição");
                for (int i = 3; i < house.Length; i += 4)
                    if (house[i] != 255) throw new Exception("Canal alpha da saída deve ser opaco");
                Assert(true, "BGRA32 conserva alpha opaco");
                bool canceled = false;
                try { GraphRenderer.Render(new PlotLayer[] { body }, v, false, new CancellationToken(true)); }
                catch (OperationCanceledException) { canceled = true; }
                Assert(canceled, "cancelamento é observado");
                bool badView = false;
                try { GraphRenderer.Render(new PlotLayer[0], new PlotViewport { Width = 999999, Height = 1 }, false, CancellationToken.None); }
                catch (ArgumentException) { badView = true; }
                Assert(badView, "limite de memória de viewport é validado");
                Console.WriteLine("Renderer: " + tests + " verificações passaram.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
        }
    }
}
