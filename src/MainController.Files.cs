using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace GrafeqMath
{
    public sealed partial class MainController
    {
        const string ProjectFilter = "Projeto Grafeq Math (*.grmath)|*.grmath|Projeto JSON (*.json)|*.json";
        bool outputRequested;

        void BindFileActions()
        {
            BindAction("NewProjectButton", Key.N, ModifierKeys.Control, NewProject);
            BindAction("OpenButton", Key.O, ModifierKeys.Control, ChooseProject);
            BindAction("SaveButton", Key.S, ModifierKeys.Control, delegate { SaveProject(false); });
            BindAction("ExportButton", Key.E, ModifierKeys.Control, ExportImage);
            BindAction("PrintButton", Key.P, ModifierKeys.Control, PrintGraph);
            BindAction("HelpButton", Key.F1, ModifierKeys.None, ShowHelp);
            var saveAs = new ActionCommand(delegate { SaveProject(true); });
            window.InputBindings.Add(new KeyBinding(saveAs, Key.S, ModifierKeys.Control | ModifierKeys.Shift));
            window.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (!CanReplace()) { e.Cancel = true; return; }
                graph.Stop();
            };
        }
        void BindAction(string button, Key key, ModifierKeys modifiers, Action action)
        {
            var command = new ActionCommand(action);
            Find<Button>(button).Command = command;
            window.InputBindings.Add(new KeyBinding(command, key, modifiers));
        }
        bool CanReplace()
        {
            if (!dirty) return true;
            var result = MessageBox.Show(window, "Deseja salvar as alterações em “" + document.Title + "”?",
                "Salvar alterações", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes);
            return result == MessageBoxResult.No || (result == MessageBoxResult.Yes && SaveProject(false));
        }
        void NewProject()
        {
            if (CanReplace()) ApplyDocument(new ProjectDocument { Title = "Meu desenho", CenterY = 0 }, null);
        }
        void ChooseProject()
        {
            var dlg = new OpenFileDialog { Filter = ProjectFilter, Title = "Abrir projeto", CheckFileExists = true };
            if (dlg.ShowDialog(window) == true) OpenPath(dlg.FileName);
        }
        public void OpenPath(string path)
        {
            try
            {
                ProjectDocument next = ProjectDocument.Load(path);
                if (CanReplace()) ApplyDocument(next, path);
            }
            catch (Exception ex) { FileError("abrir o projeto", ex); }
        }
        bool SaveProject(bool choosePath)
        {
            string destination = currentPath;
            bool newFileName = choosePath || String.IsNullOrEmpty(destination);
            string oldTitle = document.Title;
            if (newFileName)
            {
                var dlg = new SaveFileDialog { Title = "Salvar projeto", Filter = ProjectFilter, DefaultExt = ".grmath",
                    FileName = currentPath == null ? SuggestedFileName() : Path.GetFileName(currentPath) };
                if (dlg.ShowDialog(window) != true) return false;
                destination = dlg.FileName;
            }
            try
            {
                SyncViewportToDocument();
                if (newFileName)
                {
                    string title = Path.GetFileNameWithoutExtension(destination);
                    document.Title = title.Length > 120 ? title.Substring(0, 120) : title;
                }
                ProjectDocument.Save(document, destination);
                currentPath = destination;
                dirty = false;
                UpdateWindowTitle();
                Status("Projeto salvo em " + Path.GetFileName(destination));
                return true;
            }
            catch (Exception ex) { document.Title = oldTitle; FileError("salvar o projeto", ex); return false; }
        }
        string SuggestedFileName()
        {
            string name = document.Title;
            foreach (char ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch, '_');
            return String.IsNullOrWhiteSpace(name) ? "Meu desenho.grmath" : name + ".grmath";
        }
        async Task<BitmapSource> PrepareImage()
        {
            if (Find<StackPanel>("CompactTabs").Visibility == Visibility.Visible)
                Find<RadioButton>("ShowGraphTab").IsChecked = true;
            if (formulaTimer.IsEnabled)
            {
                formulaTimer.Stop();
                RefreshGraph();
            }
            ProjectDocument requested = document;
            var elapsed = Stopwatch.StartNew();
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Loaded);
            while (graph.IsRendering && elapsed.Elapsed < TimeSpan.FromSeconds(25))
            {
                await Task.Delay(50);
                if (requested != document || !window.IsVisible) return null;
            }
            if (!graph.HasBitmap || graph.IsRendering)
            {
                Status("O gráfico ainda não está disponível. Aguarde a atualização e tente novamente.");
                return null;
            }
            return CurrentImage();
        }
        BitmapSource CurrentImage()
        {
            int width = (int)Math.Ceiling(graph.ActualWidth);
            int height = (int)Math.Ceiling(graph.ActualHeight);
            if (width <= 0 || height <= 0) return null;
            var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            // A VisualBrush keeps layout offsets of the hosted graph out of the export.
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new VisualBrush(graph), null, new Rect(0, 0, width, height));
            }
            image.Render(visual);
            image.Freeze();
            return image;
        }
        async void ExportImage()
        {
            if (outputRequested) return;
            outputRequested = true;
            try
            {
                var image = await PrepareImage();
                if (image == null) return;
                var dialog = new SaveFileDialog { Title = "Exportar gráfico", Filter = "Imagem PNG (*.png)|*.png", DefaultExt = ".png", FileName = "Grafico.png" };
                if (dialog.ShowDialog(window) != true) return;
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using (var stream = File.Create(dialog.FileName)) encoder.Save(stream);
                Status("Imagem salva em " + Path.GetFileName(dialog.FileName));
            }
            catch (Exception ex) { FileError("exportar a imagem", ex); }
            finally { outputRequested = false; }
        }
        async void PrintGraph()
        {
            if (outputRequested) return;
            outputRequested = true;
            try
            {
                var image = await PrepareImage();
                if (image == null) return;
                var dialog = new PrintDialog();
                if (dialog.ShowDialog() != true) return;
                double scale = Math.Min(dialog.PrintableAreaWidth / image.Width, dialog.PrintableAreaHeight / image.Height);
                var visual = new DrawingVisual();
                using (DrawingContext dc = visual.RenderOpen())
                    dc.DrawImage(image, new Rect(0, 0, image.Width * scale, image.Height * scale));
                dialog.PrintVisual(visual, document.Title);
                Status("Gráfico enviado para impressão.");
            }
            catch (Exception ex) { FileError("imprimir o gráfico", ex); }
            finally { outputRequested = false; }
        }
        void FileError(string action, Exception ex)
        {
            MessageBox.Show(window, "Não foi possível " + action + ".\n\n" + ex.Message,
                "Grafeq Math", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        void ShowHelp()
        {
            var panel = new StackPanel { Margin = new Thickness(24) };
            var help = new Window { Owner = window, Title = "Ajuda do Grafeq Math", Width = 560, Height = 550,
                MinWidth = 350, MinHeight = 300, FontFamily = new FontFamily("Segoe UI"), FontSize = 14,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
            HelpSection(panel, "Desenhe a primeira peça", "Escolha Circunferência e clique em Usar. Troque = por <= na condição para preencher o disco. A figura acompanha a edição.");
            HelpSection(panel, "Recorte ou acrescente uma peça", "Na circunferência, adicione a condição y>=0 para manter o arco superior. Para acrescentar outra figura ao mesmo gráfico, clique em Nova peça.");
            HelpSection(panel, "Escreva uma fórmula", "Use x e y, ponto para decimais e * para multiplicação. Exemplos: y=2*x+1, y=sqrt(x), |x|+|y|<=3 e -3<=x<=3. Cada campo contém uma comparação. Funções trigonométricas usam radianos.");
            HelpSection(panel, "Atalhos", "Ctrl+S salva, Ctrl+Shift+S salva uma cópia, Ctrl+O abre, Ctrl+E exporta e Ctrl+P imprime. Com o gráfico em foco, as setas movem a vista, + e − ajustam o zoom e Home enquadra a figura.");
            HelpSection(panel, "Projetos e precisão", "O formato .grmath guarda as fórmulas e o enquadramento. A imagem é uma aproximação numérica. Pontos isolados e detalhes menores que a resolução podem desaparecer.");
            string guide = FindGuide();
            if (guide != null)
            {
                Button read = new Button { Content = "Ler o guia ilustrado do GrafEq 2.13", MinHeight = 38, Margin = new Thickness(0,0,0,8) };
                read.Click += delegate { try { Process.Start(new ProcessStartInfo(guide) { UseShellExecute = true }); } catch(Exception ex) { FileError("abrir o guia",ex); } };
                panel.Children.Add(read);
            }
            Button close = new Button { Content = "Fechar", IsCancel = true, MinHeight = 38 };
            close.Click += delegate { help.Close(); };
            panel.Children.Add(close);
            help.ShowDialog();
        }
        static string FindGuide()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            foreach (string dir in new[] {exeDir, Path.Combine(exeDir, "docs"), Path.Combine(exeDir, "..", "docs")})
            {
                string path = Path.GetFullPath(Path.Combine(dir, "Guia_GrafEq_formas_geometricas.pdf"));
                if (File.Exists(path)) return path;
            }
            return null;
        }
        static void HelpSection(Panel panel, string title, string body)
        {
            panel.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,0,0,4) });
            panel.Children.Add(new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,16) });
        }
    }
}
