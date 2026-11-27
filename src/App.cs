using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Markup;

[assembly: AssemblyTitle("Grafeq Math")]
[assembly: AssemblyProduct("Grafeq Math")]
[assembly: AssemblyDescription("Aplicativo educacional independente para construir figuras no plano cartesiano")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace GrafeqMath
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                Application app=new Application();
                using(Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
                {
                    Window window=(Window)XamlReader.Load(stream);
                    WindowLayout.Attach(window);
                    MainController controller=new MainController(window);
                    if(args.Length>0 && File.Exists(args[0]))controller.OpenPath(args[0]);
                    app.Run(window);
                }
            }
            catch(Exception ex)
            {
                MessageBox.Show("Não foi possível iniciar o Grafeq Math.\n\n"+ex.Message,"Grafeq Math",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
    }
}
