using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GrafeqMath.Tests
{
    public static class TestRunner
    {
        static int passed, failed;
        static string directory;
        static string screenshot;
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            directory = args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory;
            screenshot = args.Length > 1 ? args[1] : null;
            Run("Suíte dedicada do interpretador", delegate {
                Require(MathEngineTests.Main() == 0, "Falha na suíte do interpretador.");
            });
            Run("Suíte dedicada do renderizador", delegate {
                Require(RendererTests.Main() == 0, "Falha na suíte do renderizador.");
            });
            RunEngineTests();
            RunDocumentTests();
            RunRendererTests();
            Run("WPF STA real e fluxos do editor", RunUiTests);
            Console.WriteLine("\nRESULTADO: " + passed + " testes passaram; " + failed + " falharam.");
            return failed == 0 ? 0 : 1;
        }
        static void Run(string name, Action action)
        {
            try { action(); passed++; Console.WriteLine("PASS  " + name); }
            catch (Exception ex)
            {
                while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
                failed++; Console.WriteLine("FAIL  " + name + "\n      " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
        static void Reject<T>(Action action, string message) where T : Exception
        {
            try { action(); } catch (T) { return; }
            throw new Exception(message);
        }
        static CompiledRelation Relation(params string[] conditions) { return MathEngine.Compile(conditions); }
        static bool At(CompiledRelation relation, double x, double y) { return relation.Contains(x, y, 1e-9); }

        static void RunEngineTests()
        {
            Run("Parser: reta, potencia e precedencia", delegate {
                Require(At(Relation("y=0.5*x+1"), 2, 2), "Reta deve passar por (2,2).");
                Require(At(Relation("y=-x^2"), 2, -4), "Potencia deve preceder negacao.");
                Require(At(Relation("y=2^3^2"), 0, 512), "Potencia deve associar a direita.");
                Require(At(Relation("y=1e-3*x"), 2, 0.002), "Notacao cientifica falhou.");
            });
            Run("Parser: contorno, disco e fronteiras", delegate {
                Require(At(Relation("x^2+y^2=9"), 3, 0), "Extremo da circunferencia ausente.");
                Require(!At(Relation("x^2+y^2=9"), 0, 0), "Igualdade nao inclui interior.");
                Require(At(Relation("x^2+y^2<=9"), 0, 0), "Disco deve incluir centro.");
                Require(!At(Relation("x^2+y^2<9"), 3, 0), "Comparacao estrita incluiu fronteira.");
                Require(At(Relation("x^2+y^2<=9"), 3, 0), "Comparacao inclusiva excluiu fronteira.");
            });
            Run("Parser: intersecao e comparacao encadeada", delegate {
                CompiledRelation crown = Relation("4<=x^2+y^2<=9");
                Require(crown.Constraints.Count == 2 && At(crown, 2.5, 0), "Coroa nao reconhecida.");
                Require(!At(crown, 0, 0) && !At(crown, 4, 0), "Coroa preencheu regiao externa ou centro.");
                Require(!At(Relation("y=2", "y=3"), 0, 2), "Condicoes devem formar intersecao.");
                Require(At(Relation("-3<=x<=3", "-2<=y<=2"), 2, 1), "Retangulo incorreto.");
                Require(!At(Relation("-3<=x<=3", "-2<=y<=2"), 4, 1), "Recorte horizontal ausente.");
            });
            Run("Parser: funcoes, absoluto e translacao", delegate {
                Require(At(Relation("|x|+|y|<=3"), -1, -1), "Valor absoluto incorreto.");
                Require(At(Relation("y=sqrt(x)"), 4, 2), "Raiz incorreta.");
                Require(At(Relation("y=sin(pi/2)+cos(0)"), 0, 2), "Trigonometria em radianos incorreta.");
                Require(At(Relation("y=min(x,2)+max(x,2)"), 1, 3), "Min ou max incorreto.");
                Require(At(Relation("(x-2)^2+(y+1)^2<=9"), 2, -1), "Centro transladado excluido.");
            });
            Run("Parser: dominio invalido nao vira zero", delegate {
                Require(!At(Relation("y=sqrt(x)"), -1, 0), "sqrt negativo deve ser indefinido.");
                Require(!At(Relation("y=1/x"), 0, 0), "Divisao por zero foi aceita.");
                Require(!At(Relation("y=0*(1/0)"), 0, 0), "Subexpressao indefinida foi apagada.");
                Require(!At(Relation("y=(1/0)^0"), 0, 1), "Potencia removeu indefinicao.");
            });
            Run("Parser: entradas invalidas e limites", delegate {
                foreach (string text in new[] {"", "x^2+", "y=", "y=2x", "y=unknown(x)", "y=(x+1", "y=0,5*x", "y=X", "y=System.IO.File()"})
                    Reject<FormatException>(delegate { Relation(text); }, "Expressao invalida foi aceita: " + text);
                Reject<FormatException>(delegate { Relation("y=" + new String('(', 100) + "x" + new String(')', 100)); }, "Niveis excessivos nao foram limitados.");
                Reject<FormatException>(delegate { Relation(new string[65]); }, "Quantidade de condicoes nao foi limitada.");
            });
        }

        static void RunDocumentTests()
        {
            Run("Projeto: roundtrip preserva estado e rascunho", delegate {
                ProjectDocument doc = ExampleLibrary.Create("Casa por formulas");
                // Use the exact localized library title, independent of console encoding.
                doc = ExampleLibrary.Create(ExampleLibrary.Names[0]);
                doc.Title = "Teste de projeto"; doc.CenterX = 2.5; doc.CenterY = -1.25;
                doc.UnitsPerPixel = 0.02; doc.Grid = false; doc.Axes = false; doc.Blend = true;
                doc.Pieces[2].Visible = false; doc.Pieces[0].Color = "#123456";
                doc.Pieces[0].Conditions.Add("y=");
                string path = Path.Combine(directory, "roundtrip.grmath");
                ProjectDocument.Save(doc, path);
                ProjectDocument loaded = ProjectDocument.Load(path);
                Require(loaded.Title == doc.Title && loaded.Pieces.Count == 5, "Titulo ou pecas nao foram preservados.");
                Require(loaded.CenterX == 2.5 && loaded.CenterY == -1.25 && loaded.UnitsPerPixel == 0.02, "Vista nao foi preservada.");
                Require(!loaded.Grid && !loaded.Axes && loaded.Blend && !loaded.Pieces[2].Visible, "Opcoes nao foram preservadas.");
                Require(loaded.Pieces[0].Color == "#123456" && loaded.Pieces[0].Conditions[2] == "y=", "Cor ou rascunho foi perdido.");
                loaded.Title = "Sobrescrito"; ProjectDocument.Save(loaded, path);
                Require(ProjectDocument.Load(path).Title == "Sobrescrito", "Substituicao atomica falhou.");
            });
            Run("Projeto: rejeita metadados invalidos", delegate {
                ProjectDocument doc = ExampleLibrary.Create(ExampleLibrary.Names[1]);
                doc.Version = 99; Reject<InvalidDataException>(delegate { ProjectDocument.Validate(doc); }, "Versao desconhecida aceita.");
                doc.Version = 1; doc.Pieces[0].Color = "red";
                Reject<InvalidDataException>(delegate { ProjectDocument.Validate(doc); }, "Cor fora do formato aceita.");
                doc.Pieces[0].Color = "#112233"; doc.UnitsPerPixel = Double.NaN;
                Reject<InvalidDataException>(delegate { ProjectDocument.Validate(doc); }, "Escala invalida aceita.");
                doc.UnitsPerPixel = 0.01; doc.Pieces[0].Conditions.Clear();
                Reject<InvalidDataException>(delegate { ProjectDocument.Validate(doc); }, "Peca sem condicao aceita.");
                string oversized = Path.Combine(directory, "oversized.grmath");
                File.WriteAllText(oversized, new String(' ', 2 * 1024 * 1024 + 1));
                Reject<InvalidDataException>(delegate { ProjectDocument.Load(oversized); }, "Arquivo excessivo aceito.");
            });
            Require(ExampleLibrary.Names.Length == 12, "A biblioteca deve conter 12 exemplos.");
            foreach (string name in ExampleLibrary.Names)
            {
                string captured = name;
                Run("Exemplo editavel e persistencia: " + name, delegate {
                    ProjectDocument doc = ExampleLibrary.Create(captured); ProjectDocument.Validate(doc);
                    Require(doc.Pieces.Count > 0, "Exemplo sem pecas.");
                    foreach (PieceData piece in doc.Pieces) Require(Relation(piece.Conditions.ToArray()).Constraints.Count > 0, "Peca nao compilavel.");
                    string path = Path.Combine(directory, "example-" + Array.IndexOf(ExampleLibrary.Names, captured) + ".grmath");
                    ProjectDocument.Save(doc, path); ProjectDocument loaded = ProjectDocument.Load(path);
                    Require(loaded.Title == doc.Title && loaded.Pieces.Count == doc.Pieces.Count, "Roundtrip do exemplo falhou.");
                    for (int i = 0; i < doc.Pieces.Count; i++)
                        Require(String.Join("|", doc.Pieces[i].Conditions.ToArray()) == String.Join("|", loaded.Pieces[i].Conditions.ToArray()), "Condicoes do exemplo alteradas.");
                });
            }
        }

        static PlotViewport View() { return new PlotViewport { Width = 360, Height = 360, UnitsPerPixel = 0.03 }; }
        static PlotLayer Layer(byte r, byte g, byte b, params string[] text) { return new PlotLayer { R = r, G = g, B = b, Relation = Relation(text) }; }
        static byte[] Render(params PlotLayer[] layers) { return GraphRenderer.Render(layers, View(), false, CancellationToken.None); }
        static int Pixel(double x, double y)
        {
            PlotViewport v = View(); int px = (int)Math.Floor(v.Width / 2.0 + x / v.UnitsPerPixel);
            int py = (int)Math.Floor(v.Height / 2.0 - y / v.UnitsPerPixel);
            return (py * v.Width + px) * 4;
        }
        static bool Ink(byte[] pixels, double x, double y, int radius)
        {
            PlotViewport v = View(); int p = Pixel(x, y) / 4; int px = p % v.Width, py = p / v.Width;
            for (int dy = -radius; dy <= radius; dy++) for (int dx = -radius; dx <= radius; dx++)
            {
                int a = px + dx, b = py + dy; if (a < 0 || b < 0 || a >= v.Width || b >= v.Height) continue;
                int index = (b * v.Width + a) * 4;
                if (pixels[index] < 245 || pixels[index + 1] < 245 || pixels[index + 2] < 245) return true;
            }
            return false;
        }
        static int InkCount(byte[] pixels) { int count = 0; for (int i = 0; i < pixels.Length; i += 4) if (pixels[i] < 245 || pixels[i + 1] < 245 || pixels[i + 2] < 245) count++; return count; }
        static bool SamePixel(byte[] a, byte[] b, double x, double y)
        { int p = Pixel(x,y); return a[p] == b[p] && a[p+1] == b[p+1] && a[p+2] == b[p+2] && a[p+3] == b[p+3]; }
        static List<PlotLayer> Layers(ProjectDocument doc)
        {
            List<PlotLayer> layers = new List<PlotLayer>();
            foreach (PieceData piece in doc.Pieces)
            {
                Color c = (Color)ColorConverter.ConvertFromString(piece.Color);
                layers.Add(new PlotLayer { R = c.R, G = c.G, B = c.B, Visible = piece.Visible, Relation = Relation(piece.Conditions.ToArray()) });
            }
            return layers;
        }
        static void RunRendererTests()
        {
            Run("Raster: circunferencia versus disco", delegate {
                byte[] outline = Render(Layer(79,70,229,"x^2+y^2=9"));
                byte[] disk = Render(Layer(79,70,229,"x^2+y^2<=9"));
                Require(!Ink(outline,0,0,3) && Ink(disk,0,0,0), "Contorno e preenchimento nao se distinguem.");
                foreach(double[] p in new[]{new[]{3.0,0.0},new[]{-3.0,0.0},new[]{0.0,3.0},new[]{0.0,-3.0}})
                    Require(Ink(outline,p[0],p[1],3), "Extremo circular ausente.");
                Require(!Ink(disk,4,0,2), "Disco preencheu fora do raio.");
            });
            Run("Raster: elipse e parabola", delegate {
                byte[] ellipse = Render(Layer(22,134,172,"x^2/16+y^2/4=1"));
                Require(Ink(ellipse,4,0,3) && Ink(ellipse,0,2,3) && !Ink(ellipse,0,0,2), "Elipse incorreta.");
                byte[] parabola = Render(Layer(79,70,229,"y=x^2"));
                Require(Ink(parabola,0,0,3) && Ink(parabola,1,1,3) && Ink(parabola,-1,1,3), "Parabola perdeu vertice ou simetria.");
            });
            Run("Raster: recortes de arco e segmento", delegate {
                byte[] arc = Render(Layer(22,134,172,"x^2+y^2=9","y>=0"));
                Require(Ink(arc,0,3,3) && !Ink(arc,0,-3,3) && !Ink(arc,1,0,2), "Recorte virou semidisco ou reta adicional.");
                byte[] segment = Render(Layer(185,85,69,"y=2*x+1","-1<=x<=2"));
                Require(Ink(segment,0,1,3) && Ink(segment,1,3,3), "Trecho valido ausente.");
                Require(!Ink(segment,-2,-3,3), "Segmento continuou fora do intervalo.");
            });
            Run("Raster: coroa, triangulo e ausencia de solucao", delegate {
                byte[] crown = Render(Layer(79,70,229,"4<=x^2+y^2<=9"));
                Require(!Ink(crown,0,0,2) && Ink(crown,2.5,0,0) && !Ink(crown,4,0,2), "Coroa incorreta.");
                byte[] triangle = Render(Layer(25,133,109,"y>=0","y<=x+3","y<=-x+3"));
                Require(Ink(triangle,0,1,0) && !Ink(triangle,0,-1,0) && !Ink(triangle,3,2,0), "Intersecao triangular incorreta.");
                Require(InkCount(Render(Layer(79,70,229,"x^2+y^2=-1"))) == 0, "Equacao sem solucao gerou desenho.");
            });
            Run("Raster: dominio e descontinuidade", delegate {
                byte[] reciprocal = Render(Layer(79,70,229,"y=1/x"));
                Require(Ink(reciprocal,2,0.5,3), "Ramo de 1/x ausente.");
                for(double y=-4; y<=4; y+=0.5) Require(!Ink(reciprocal,0,y,1), "Reta artificial em x=0.");
                byte[] root = Render(Layer(79,70,229,"y=sqrt(x)"));
                Require(Ink(root,4,2,3) && !Ink(root,-1,0,3), "Dominio da raiz nao foi respeitado.");
            });
            Run("Raster: camadas, ocultacao e mistura", delegate {
                PlotLayer red = Layer(200,30,30,"x^2+y^2<=9"), blue = Layer(20,70,210,"x^2+y^2<=4");
                byte[] onlyBlue = Render(blue), overlay = Render(red,blue), onlyRed = Render(red);
                Require(SamePixel(onlyBlue,overlay,0,0), "Peca posterior nao ficou na frente.");
                byte[] reverse = Render(blue,red); Require(SamePixel(reverse,onlyRed,0,0), "Reordenacao nao alterou sobreposicao.");
                blue.Visible = false; Require(SamePixel(Render(red,blue),onlyRed,0,0), "Peca oculta continua aparecendo.");
                blue.Visible = true;
                byte[] blend = GraphRenderer.Render(new[]{red,blue},View(),true,CancellationToken.None);
                Require(!SamePixel(blend,overlay,0,0), "Mistura nao difere de sobreposicao.");
            });
            Run("Raster: cancelamento e limites", delegate {
                CancellationTokenSource cancelled = new CancellationTokenSource(); cancelled.Cancel();
                Reject<OperationCanceledException>(delegate { GraphRenderer.Render(new[]{Layer(0,0,0,"y=x")},View(),false,cancelled.Token); }, "Cancelamento ignorado.");
                PlotViewport invalid = View(); invalid.Width = 10000;
                Reject<ArgumentException>(delegate { GraphRenderer.Render(new PlotLayer[0],invalid,false,CancellationToken.None); }, "Vista excessiva aceita.");
            });
            foreach (string name in ExampleLibrary.Names)
            {
                string captured = name;
                Run("Raster do exemplo: " + name, delegate {
                    byte[] pixels = GraphRenderer.Render(Layers(ExampleLibrary.Create(captured)),View(),false,CancellationToken.None);
                    Require(pixels.Length == 360*360*4 && InkCount(pixels) > 10, "Exemplo nao produziu imagem util.");
                });
            }
        }

        static T Field<T>(object target, string name) { return (T)target.GetType().GetField(name,Private).GetValue(target); }
        static void Clean(MainController controller) { controller.GetType().GetField("dirty",Private).SetValue(controller,false); }
        static void Apply(MainController controller, ProjectDocument document)
        { Clean(controller); controller.GetType().GetMethod("ApplyDocument",Private).Invoke(controller,new object[]{document,null}); }
        static T Named<T>(Window window,string name) where T : class
        { T value = window.FindName(name) as T; Require(value!=null,"Controle nao encontrado: "+name); return value; }
        static void Click(Window window,string name)
        {
            Button button=Named<Button>(window,name); Require(button.IsEnabled,"Botao desabilitado: "+name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
            if(button.Command!=null && button.Command.CanExecute(button.CommandParameter))button.Command.Execute(button.CommandParameter);
        }
        static List<TextBox> TextBoxes(DependencyObject root)
        {
            List<TextBox> result=new List<TextBox>();
            TextBox box=root as TextBox;if(box!=null)result.Add(box);
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)result.AddRange(TextBoxes(VisualTreeHelper.GetChild(root,i)));
            return result;
        }
        static void Pump()
        {
            DispatcherFrame frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {frame.Continue=false;}));
            Dispatcher.PushFrame(frame);
        }
        static void Wait(Func<bool> condition,string message,int milliseconds)
        {
            Stopwatch timer=Stopwatch.StartNew();
            while(!condition()) {if(timer.ElapsedMilliseconds>milliseconds)throw new Exception(message);Pump();Thread.Sleep(15);}
            Pump();
        }
        static void Settle(GraphView graph)
        {
            Stopwatch stable=Stopwatch.StartNew();
            while(stable.ElapsedMilliseconds<350) {Pump();Thread.Sleep(15);}
            Wait(delegate{return graph.HasBitmap&&!graph.IsRendering;},"Renderizacao WPF nao terminou.",30000);
        }
        static void Edit(TextBox box,string text) {box.SelectAll();box.SelectedText=text;Pump();}
        static RenderTargetBitmap Capture(FrameworkElement element, Brush background = null)
        {
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),
                (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            var drawing = new DrawingVisual();
            using (DrawingContext context = drawing.RenderOpen())
            {
                Rect area = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
                if (background != null) context.DrawRectangle(background, null, area);
                context.DrawRectangle(new VisualBrush(element), null, area);
            }
            bitmap.Render(drawing);
            return bitmap;
        }
        static byte[] VisiblePixels(FrameworkElement element)
        {
            BitmapSource bitmap = Capture(element);
            int stride = bitmap.PixelWidth * 4;
            var pixels = new byte[stride * bitmap.PixelHeight];
            bitmap.CopyPixels(pixels, stride, 0);
            return pixels;
        }
        static void RunUiTests()
        {
            Application app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Window window=null; MainController controller=null; GraphView graph=null;
            try
            {
                using(Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))window=(Window)XamlReader.Load(stream);
                window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=-20000;window.Top=-20000;
                window.Width=1340;window.Height=900;window.ShowInTaskbar=false;window.ShowActivated=false;
                WindowLayout.Attach(window);controller=new MainController(window);window.Show();window.UpdateLayout();
                graph=Field<GraphView>(controller,"graph");Settle(graph);
                Require(window.IsVisible&&graph.ActualWidth>400,"Janela real ou grafico nao foram dispostos.");

                Run("WPF: 12 exemplos pelo controle de tela",delegate {
                    foreach(string name in ExampleLibrary.Names)
                    {
                        Clean(controller);Named<ComboBox>(window,"ExamplePicker").SelectedItem=name;Click(window,"LoadExampleButton");Settle(graph);
                        Require(Field<ProjectDocument>(controller,"document").Title==name,"Exemplo nao carregado pelo botao: "+name);
                    }
                });
                Run("WPF: editar condicao e preservar ultimo resultado no erro",delegate {
                    Apply(controller,ExampleLibrary.Create(ExampleLibrary.Names[1]));Settle(graph);
                    TextBox box=TextBoxes(Named<StackPanel>(window,"ConditionsPanel"))[0];
                    Edit(box,"x^2+y^2<=9");
                    Wait(delegate{return Field<List<PlotLayer>>(graph,"layers")[0].Relation.Contains(0,0,0);},"Edicao do disco nao foi aplicada.",5000);Settle(graph);
                    byte[] validDisk = VisiblePixels(graph);
                    Edit(box,"x^2+y^2<=");
                    Wait(delegate{return !String.IsNullOrWhiteSpace(Named<TextBlock>(window,"FormulaError").Text);},"Erro local nao foi mostrado.",5000);
                    Require(validDisk.SequenceEqual(VisiblePixels(graph)), "Erro apagou o disco exibido durante a atualização.");
                    Settle(graph);
                    Require(graph.HasBitmap && Field<List<PlotLayer>>(graph,"layers")[0].Relation.Contains(0,0,0)
                        && validDisk.SequenceEqual(VisiblePixels(graph)), "Erro alterou o último disco válido.");
                    Require(box.CanUndo,"Editor nao preservou historico de desfazer.");box.Undo();
                    Wait(delegate{return String.IsNullOrWhiteSpace(Named<TextBlock>(window,"FormulaError").Text);},"Desfazer nao recuperou formula valida.",5000);Settle(graph);
                });
                Run("WPF: adicionar condicao produz recorte",delegate {
                    Apply(controller,ExampleLibrary.Create(ExampleLibrary.Names[1]));Settle(graph);Click(window,"AddConditionButton");Pump();
                    List<TextBox> boxes=TextBoxes(Named<StackPanel>(window,"ConditionsPanel"));Require(boxes.Count==2,"Novo campo de condicao ausente.");
                    Edit(boxes[1],"y>=0");
                    Wait(delegate{return Field<List<PlotLayer>>(graph,"layers")[0].Relation.Constraints.Count==2;},"Recorte nao foi compilado.",5000);Settle(graph);
                    CompiledRelation relation=Field<List<PlotLayer>>(graph,"layers")[0].Relation;
                    Require(At(relation,0,3)&&!At(relation,0,-3),"Condicoes nao formam intersecao na tela.");
                });
                Run("WPF: nova peca, reordenacao e visibilidade",delegate {
                    Apply(controller,ExampleLibrary.Create(ExampleLibrary.Names[0]));Settle(graph);
                    Named<ListBox>(window,"PieceList").SelectedIndex=2;Click(window,"MoveUpButton");
                    Require(Field<ProjectDocument>(controller,"document").Pieces[1].Name=="Porta","Subir nao reordenou a porta.");
                    Click(window,"MoveDownButton");Require(Field<ProjectDocument>(controller,"document").Pieces[2].Name=="Porta","Descer nao restaurou ordem.");
                    Named<CheckBox>(window,"VisibleCheck").IsChecked=false;Pump();
                    Require(!Field<ProjectDocument>(controller,"document").Pieces[2].Visible,"Visibilidade nao foi aplicada.");
                    int before=Field<ProjectDocument>(controller,"document").Pieces.Count;Click(window,"AddPieceButton");
                    Require(Field<ProjectDocument>(controller,"document").Pieces.Count==before+1,"Nova peca nao foi criada.");
                });
                Run("WPF: salvar e carregar projeto pelo controller",delegate {
                    ProjectDocument saved=ExampleLibrary.Create(ExampleLibrary.Names[0]);saved.Title="Projeto carregado no teste";saved.Pieces[2].Visible=false;
                    string path=Path.Combine(directory,"ui-project.grmath");ProjectDocument.Save(saved,path);Clean(controller);controller.OpenPath(path);Settle(graph);
                    Require(Field<ProjectDocument>(controller,"document").Title==saved.Title,"OpenPath nao carregou projeto.");
                    Require(Named<ListBox>(window,"PieceList").Items.Count==5,"Lista nao acompanha projeto carregado.");
                    Click(window,"SaveButton");Require(ProjectDocument.Load(path).Pieces[2].Visible==false,"Salvar pela tela perdeu visibilidade.");
                    object image=controller.GetType().GetMethod("CurrentImage",Private).Invoke(controller,null);
                    Require(image is BitmapSource&&((BitmapSource)image).PixelWidth>400,"Exportacao visual real nao produz bitmap.");
                });
                Run("WPF: zoom e pan sem alterar formulas",delegate {
                    Apply(controller,ExampleLibrary.Create(ExampleLibrary.Names[1]));Settle(graph);
                    string formula=Field<ProjectDocument>(controller,"document").Pieces[0].Conditions[0];double scale=graph.UnitsPerPixel;
                    Click(window,"ZoomInButton");Require(graph.UnitsPerPixel<scale,"Botao de zoom nao alterou escala.");
                    double x=graph.CenterX;graph.Pan(75,0);Require(graph.CenterX>x,"Pan nao alterou centro.");
                    Require(Field<ProjectDocument>(controller,"document").Pieces[0].Conditions[0]==formula,"Navegacao alterou formula.");
                    Require(graph.InputBindings.Count>=7,"Faltam alternativas de teclado no grafico.");Settle(graph);
                });
                Run("WPF: salvar e reabrir a vista em escala microscópica", delegate {
                    string path = Path.Combine(directory, "vista-microscopica.grmath");
                    ProjectDocument.Save(ExampleLibrary.Create(ExampleLibrary.Names[1]), path);
                    Clean(controller);
                    controller.OpenPath(path);
                    graph.SetBounds(-0.0001, 0.0001, -0.0001, 0.0001);
                    double scale = graph.UnitsPerPixel;
                    Require(scale > 0 && scale < 1e-5, "O enquadramento excedeu a escala pedida.");
                    Click(window, "ZoomInButton");
                    Require(Math.Abs(graph.UnitsPerPixel / scale - 0.8) < 1e-10, "Aproximar alterou a magnitude.");
                    Click(window, "ZoomOutButton");
                    Require(Math.Abs(graph.UnitsPerPixel / scale - 1) < 1e-10, "Afastar perdeu a escala inicial.");
                    Click(window, "SaveButton");
                    graph.Reset();
                    Clean(controller);
                    controller.OpenPath(path);
                    Settle(graph);
                    Require(Math.Abs(graph.UnitsPerPixel / scale - 1) < 1e-10, "O arquivo perdeu a escala microscópica.");
                    Require(graph.CenterX == 0 && graph.CenterY == 0, "O centro do enquadramento não foi restaurado.");
                });
                Run("WPF: alternar gráfico e editor na janela compacta", delegate {
                    double previousWidth = window.Width;
                    window.Width = 625;
                    window.UpdateLayout();
                    Pump();
                    Require(Named<StackPanel>(window,"CompactTabs").IsVisible, "Abas ausentes em janela estreita.");
                    Named<RadioButton>(window,"ShowEditorTab").IsChecked = true;
                    Pump();
                    Require(Named<Border>(window,"EditorPane").IsVisible && !graph.IsVisible, "Aba de edição incompleta.");
                    Named<RadioButton>(window,"ShowGraphTab").IsChecked = true;
                    Pump();
                    Require(graph.IsVisible && !Named<Border>(window,"EditorPane").IsVisible, "Aba de gráfico incompleta.");
                    window.Width = previousWidth;
                    window.UpdateLayout();
                    Settle(graph);
                    Require(graph.IsVisible && Named<Border>(window,"EditorPane").IsVisible, "Painéis não restaurados.");
                });
                if(!String.IsNullOrEmpty(screenshot))
                {
                    Clean(controller);
                    Named<ComboBox>(window,"ExamplePicker").SelectedItem = ExampleLibrary.Names[0];
                    Click(window,"LoadExampleButton");
                    Settle(graph);
                    window.UpdateLayout();
                    RenderTargetBitmap bitmap = Capture((FrameworkElement)window.Content, window.Background);
                    PngBitmapEncoder encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using(FileStream output=File.Create(screenshot))encoder.Save(output);
                    Require(new FileInfo(screenshot).Length>10000,"Screenshot WPF vazio.");Console.WriteLine("SCREENSHOT  "+screenshot);
                }
            }
            finally
            {
                if(controller!=null)Clean(controller);if(graph!=null)graph.Stop();
                if(window!=null)window.Close();app.Shutdown();
            }
            Require(window!=null&&!window.IsVisible,"Janela de teste nao foi fechada.");
        }
    }
}
