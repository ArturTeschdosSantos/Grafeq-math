using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GrafeqMath
{
    public sealed partial class MainController
    {
        readonly Window window;
        readonly GraphView graph;
        ProjectDocument document;
        string currentPath;
        bool dirty;
        bool loading;
        PieceData selectedPiece;
        TextBox lastFormulaBox;
        readonly DispatcherTimer formulaTimer;
        readonly Dictionary<PieceData, CompiledRelation> validRelations = new Dictionary<PieceData, CompiledRelation>();
        readonly Dictionary<PieceData, string> formulaErrors = new Dictionary<PieceData, string>();
        readonly Dictionary<PieceData, TextBlock> pieceNames = new Dictionary<PieceData, TextBlock>();
        readonly Dictionary<PieceData, TextBlock> pieceSummaries = new Dictionary<PieceData, TextBlock>();
        readonly Dictionary<PieceData, Border> pieceSwatches = new Dictionary<PieceData, Border>();
        readonly Dictionary<PieceData, ListBoxItem> pieceRows = new Dictionary<PieceData, ListBoxItem>();
        readonly List<TextBox> formulaBoxes = new List<TextBox>();
        static readonly string[] Palette = { "#4F46E5", "#1686AC", "#19856D", "#B95545", "#C89643", "#684D43" };
        static readonly string[] PaletteNames = { "Índigo", "Azul", "Verde", "Terracota", "Ocre", "Marrom" };

        public MainController(Window window)
        {
            if (window == null) throw new ArgumentNullException("window");
            this.window = window;
            graph = new GraphView();
            Find<Grid>("GraphHost").Children.Add(graph);
            graph.StatusChanged = delegate(string message)
            {
                Status(formulaErrors.Count == 0 ? message : message + "  ·  Há fórmulas para corrigir");
            };
            graph.CoordinatesChanged = delegate(double x, double y)
            {
                Find<TextBlock>("CoordinatesLabel").Text = string.Format(CultureInfo.InvariantCulture, "x  {0:0.00}     y  {1:0.00}", x, y);
            };
            graph.ViewChanged += delegate
            {
                if (loading || document == null) return;
                SyncViewportToDocument(); MarkDirty();
            };
            window.Closed += delegate { graph.Stop(); };

            formulaTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
            formulaTimer.Tick += delegate { formulaTimer.Stop(); RefreshGraph(); };
            Find<ListBox>("PieceList").SelectionChanged += delegate
            {
                if (loading) return;
                ListBoxItem item = Find<ListBox>("PieceList").SelectedItem as ListBoxItem;
                selectedPiece = item == null ? null : item.Tag as PieceData;
                ShowEditor();
            };
            Find<TextBox>("PieceNameBox").TextChanged += delegate
            {
                if (loading || selectedPiece == null) return;
                selectedPiece.Name = Find<TextBox>("PieceNameBox").Text;
                MarkDirty(); UpdateListLabels();
            };
            Find<CheckBox>("VisibleCheck").Checked += VisibilityChanged;
            Find<CheckBox>("VisibleCheck").Unchecked += VisibilityChanged;
            Bind("AddPieceButton", AddPiece);
            Bind("RemovePieceButton", RemovePiece);
            Bind("MoveUpButton", delegate { MovePiece(-1); });
            Bind("MoveDownButton", delegate { MovePiece(1); });
            Bind("AddConditionButton", AddCondition);
            Bind("ZoomInButton", delegate { graph.Zoom(.8); });
            Bind("ZoomOutButton", delegate { graph.Zoom(1.25); });
            Bind("FitButton", graph.Fit);
            Bind("CenterButton", graph.Reset);
            Bind("LoadExampleButton", LoadExample);
            Find<CheckBox>("GridCheck").Checked += ViewOptionsChanged;
            Find<CheckBox>("GridCheck").Unchecked += ViewOptionsChanged;
            Find<CheckBox>("AxesCheck").Checked += ViewOptionsChanged;
            Find<CheckBox>("AxesCheck").Unchecked += ViewOptionsChanged;
            Find<CheckBox>("BlendCheck").Checked += ViewOptionsChanged;
            Find<CheckBox>("BlendCheck").Unchecked += ViewOptionsChanged;
            foreach (string name in ExampleLibrary.Names) Find<ComboBox>("ExamplePicker").Items.Add(name);
            Find<ComboBox>("ExamplePicker").SelectedIndex = 0;
            CreatePalette(); CreateSymbolBar();
            window.InputBindings.Add(new KeyBinding(new ActionCommand(AddPiece), Key.N, ModifierKeys.Control | ModifierKeys.Shift));
            BindFileActions();
            ApplyDocument(ExampleLibrary.Create("Casa por fórmulas"), null);
        }

        T Find<T>(string name) where T : FrameworkElement
        {
            T value = window.FindName(name) as T;
            if (value == null) throw new InvalidOperationException("Controle não encontrado: " + name);
            return value;
        }

        void Bind(string name, Action action)
        {
            Find<Button>(name).Click += delegate { action(); };
        }

        void Status(string message) { Find<TextBlock>("StatusText").Text = message; }

        void MarkDirty()
        {
            if (loading) return;
            dirty = true; UpdateWindowTitle();
        }

        void UpdateWindowTitle()
        {
            if (document == null) return;
            window.Title = (dirty ? "● " : "") + document.Title + " — Grafeq Math";
            Find<TextBlock>("ProjectTitle").Text = document.Title;
        }

        void SyncViewportToDocument()
        {
            if (document == null) return;
            document.CenterX = graph.CenterX; document.CenterY = graph.CenterY;
            document.UnitsPerPixel = graph.UnitsPerPixel;
            document.Grid = graph.ShowGrid; document.Axes = graph.ShowAxes; document.Blend = graph.Blend;
        }

        void ApplyDocument(ProjectDocument value, string path)
        {
            ProjectDocument.Validate(value);
            formulaTimer.Stop(); loading = true;
            try
            {
                document = value; currentPath = path; dirty = false;
                validRelations.Clear(); formulaErrors.Clear();
                graph.CenterX = document.CenterX; graph.CenterY = document.CenterY;
                graph.UnitsPerPixel = document.UnitsPerPixel;
                graph.ShowGrid = document.Grid; graph.ShowAxes = document.Axes; graph.Blend = document.Blend;
                Find<CheckBox>("GridCheck").IsChecked = document.Grid;
                Find<CheckBox>("AxesCheck").IsChecked = document.Axes;
                Find<CheckBox>("BlendCheck").IsChecked = document.Blend;
                selectedPiece = document.Pieces.Count == 0 ? null : document.Pieces[0];
                BuildPieceList(); ShowEditor(); UpdateWindowTitle();
            }
            finally { loading = false; }
            RefreshGraph();
        }

        void BuildPieceList()
        {
            bool before = loading; loading = true;
            try
            {
                ListBox list = Find<ListBox>("PieceList");
                list.Items.Clear(); pieceNames.Clear(); pieceSummaries.Clear(); pieceSwatches.Clear(); pieceRows.Clear();
                foreach (PieceData piece in document.Pieces)
                {
                    Grid row = new Grid();
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    Border swatch = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0), Background = Brush(piece.Color) };
                    row.Children.Add(swatch);
                    StackPanel words = new StackPanel(); Grid.SetColumn(words, 1);
                    TextBlock title = new TextBlock { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
                    TextBlock summary = new TextBlock { FontSize = 11, Foreground = Brush("#536078"), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap };
                    words.Children.Add(title); words.Children.Add(summary); row.Children.Add(words);
                    ListBoxItem item = new ListBoxItem { Tag = piece, Content = row };
                    list.Items.Add(item); pieceNames[piece] = title; pieceSummaries[piece] = summary; pieceSwatches[piece] = swatch; pieceRows[piece] = item;
                    if (piece == selectedPiece) list.SelectedItem = item;
                }
                UpdateListLabels();
            }
            finally { loading = before; }
        }

        void UpdateListLabels()
        {
            foreach (PieceData piece in document.Pieces)
            {
                if (!pieceNames.ContainsKey(piece)) continue;
                string name = string.IsNullOrWhiteSpace(piece.Name) ? "Peça sem nome" : piece.Name;
                pieceNames[piece].Text = name;
                string summary = piece.Conditions.Count + (piece.Conditions.Count == 1 ? " condição" : " condições");
                if (!piece.Visible) summary += "  ·  Oculta";
                if (formulaErrors.ContainsKey(piece)) summary += "  ·  Corrigir fórmula";
                pieceSummaries[piece].Text = summary;
                pieceSummaries[piece].Foreground = Brush(formulaErrors.ContainsKey(piece) ? "#B42332" : "#536078");
                pieceSwatches[piece].Background = Brush(piece.Color);
                pieceSwatches[piece].Opacity = piece.Visible ? 1 : .35;
                AutomationProperties.SetName(pieceRows[piece], name + ", " + summary);
            }
            Find<TextBlock>("PieceCount").Text = document.Pieces.Count.ToString(CultureInfo.InvariantCulture);
            int index = selectedPiece == null ? -1 : document.Pieces.IndexOf(selectedPiece);
            Find<Button>("MoveUpButton").IsEnabled = index > 0;
            Find<Button>("MoveDownButton").IsEnabled = index >= 0 && index < document.Pieces.Count - 1;
            Find<Button>("AddPieceButton").IsEnabled = document.Pieces.Count < 40;
            Find<TextBlock>("ProjectSubtitle").Text = document.Pieces.Count == 0
                ? "Crie uma peça ou escolha um exemplo para começar."
                : "Altere uma fórmula e observe o que muda. Cada peça reúne suas próprias condições.";
        }

        void ShowEditor()
        {
            bool before = loading; loading = true;
            try
            {
                bool hasPiece = selectedPiece != null;
                Find<TextBox>("PieceNameBox").IsEnabled = hasPiece;
                Find<TextBox>("PieceNameBox").Text = hasPiece ? selectedPiece.Name : "";
                Find<CheckBox>("VisibleCheck").IsEnabled = hasPiece;
                Find<CheckBox>("VisibleCheck").IsChecked = hasPiece && selectedPiece.Visible;
                Find<Button>("AddConditionButton").IsEnabled = hasPiece && selectedPiece.Conditions.Count < 16;
                Find<Button>("RemovePieceButton").IsEnabled = hasPiece;
                Find<WrapPanel>("ColorPalette").IsEnabled = hasPiece;
                Find<WrapPanel>("SymbolBar").IsEnabled = hasPiece;
                StackPanel panel = Find<StackPanel>("ConditionsPanel");
                panel.Children.Clear(); formulaBoxes.Clear(); lastFormulaBox = null;
                if (hasPiece)
                {
                    PieceData piece = selectedPiece;
                    for (int i = 0; i < piece.Conditions.Count; i++)
                    {
                        int index = i;
                        Grid line = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                        TextBox box = new TextBox { Text = piece.Conditions[i], FontFamily = new FontFamily("Consolas"), FontSize = 14, MaxLength = 1024, Margin = new Thickness(0, 0, 6, 0) };
                        AutomationProperties.SetName(box, "Condição " + (i + 1) + " da peça " + piece.Name);
                        box.ToolTip = "Condição " + (i + 1) + ". Exemplo: x^2+y^2<=9. Enter aplica a fórmula.";
                        box.GotKeyboardFocus += delegate { lastFormulaBox = box; };
                        box.TextChanged += delegate
                        {
                            if (loading || !document.Pieces.Contains(piece) || index >= piece.Conditions.Count) return;
                            piece.Conditions[index] = box.Text; MarkDirty();
                            formulaTimer.Stop(); formulaTimer.Start();
                        };
                        box.InputBindings.Add(new KeyBinding(new ActionCommand(delegate { formulaTimer.Stop(); RefreshGraph(); }), Key.Enter, ModifierKeys.None));
                        Button remove = new Button { Content = "×", Width = 34, MinHeight = 38, Padding = new Thickness(0), Margin = new Thickness(0), FontSize = 19, IsEnabled = piece.Conditions.Count > 1, ToolTip = "Remover condição " + (i + 1) };
                        AutomationProperties.SetName(remove, "Remover condição " + (i + 1));
                        remove.Click += delegate
                        {
                            if (!document.Pieces.Contains(piece) || piece.Conditions.Count <= 1) return;
                            piece.Conditions.RemoveAt(index); MarkDirty(); ShowEditor(); RefreshGraph();
                        };
                        Grid.SetColumn(remove, 1); line.Children.Add(box); line.Children.Add(remove); panel.Children.Add(line);
                        formulaBoxes.Add(box);
                    }
                    if (formulaBoxes.Count > 0) lastFormulaBox = formulaBoxes[0];
                }
                UpdatePalette(); ShowSelectedError(); UpdateListLabels();
            }
            finally { loading = before; }
        }

        void RefreshGraph()
        {
            if (document == null) return;
            foreach (PieceData piece in document.Pieces)
            {
                try
                {
                    validRelations[piece] = MathEngine.Compile(piece.Conditions);
                    formulaErrors.Remove(piece);
                }
                catch (FormatException ex) { formulaErrors[piece] = ex.Message; }
            }
            List<PlotLayer> layers = new List<PlotLayer>();
            foreach (PieceData piece in document.Pieces)
            {
                CompiledRelation compiled;
                if (!validRelations.TryGetValue(piece, out compiled)) continue;
                Color color = (Color)ColorConverter.ConvertFromString(piece.Color);
                layers.Add(new PlotLayer { Relation = compiled, R = color.R, G = color.G, B = color.B, Visible = piece.Visible });
            }
            graph.SetLayers(layers); UpdateListLabels(); ShowSelectedError();
        }

        void ShowSelectedError()
        {
            TextBlock error = Find<TextBlock>("FormulaError");
            if (selectedPiece == null) { error.Text = ""; return; }
            string message;
            if (formulaErrors.TryGetValue(selectedPiece, out message))
            {
                error.Text = message + (validRelations.ContainsKey(selectedPiece) ? " A última fórmula válida continua no gráfico." : " Corrija a condição para desenhar esta peça.");
            }
            else error.Text = "";
        }

        void AddPiece()
        {
            if (document.Pieces.Count >= 40) { Status("O projeto pode ter até 40 peças."); return; }
            PieceData piece = new PieceData { Name = "Peça " + (document.Pieces.Count + 1), Color = Palette[document.Pieces.Count % Palette.Length], Conditions = new List<string> { "y=x" } };
            document.Pieces.Add(piece); selectedPiece = piece; MarkDirty(); BuildPieceList(); ShowEditor(); RefreshGraph();
            if (formulaBoxes.Count > 0) { formulaBoxes[0].Focus(); formulaBoxes[0].SelectAll(); }
            Status("Nova peça criada. Substitua y=x pela sua fórmula.");
        }

        void AddCondition()
        {
            if (selectedPiece == null || selectedPiece.Conditions.Count >= 16) return;
            selectedPiece.Conditions.Add(""); MarkDirty(); ShowEditor(); RefreshGraph();
            if (formulaBoxes.Count > 0) formulaBoxes[formulaBoxes.Count - 1].Focus();
            Status("Digite a nova condição. A peça deve satisfazer todas as condições ao mesmo tempo.");
        }

        void RemovePiece()
        {
            if (selectedPiece == null) return;
            string name = string.IsNullOrWhiteSpace(selectedPiece.Name) ? "sem nome" : selectedPiece.Name;
            if (MessageBox.Show(window, "Remover a peça “" + name + "” e suas condições?", "Remover peça", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            int index = document.Pieces.IndexOf(selectedPiece);
            validRelations.Remove(selectedPiece); formulaErrors.Remove(selectedPiece); document.Pieces.RemoveAt(index);
            selectedPiece = document.Pieces.Count == 0 ? null : document.Pieces[Math.Min(index, document.Pieces.Count - 1)];
            MarkDirty(); BuildPieceList(); ShowEditor(); RefreshGraph(); Status("Peça removida.");
        }

        void MovePiece(int direction)
        {
            if (selectedPiece == null) return;
            int index = document.Pieces.IndexOf(selectedPiece), target = index + direction;
            if (target < 0 || target >= document.Pieces.Count) return;
            document.Pieces.RemoveAt(index); document.Pieces.Insert(target, selectedPiece);
            MarkDirty(); BuildPieceList(); RefreshGraph();
            Status(direction < 0 ? "Peça movida para trás no desenho." : "Peça movida para a frente no desenho.");
        }

        void VisibilityChanged(object sender, RoutedEventArgs e)
        {
            if (loading || selectedPiece == null) return;
            selectedPiece.Visible = Find<CheckBox>("VisibleCheck").IsChecked == true;
            MarkDirty(); RefreshGraph();
        }

        void ViewOptionsChanged(object sender, RoutedEventArgs e)
        {
            if (loading || document == null) return;
            graph.ShowGrid = Find<CheckBox>("GridCheck").IsChecked == true;
            graph.ShowAxes = Find<CheckBox>("AxesCheck").IsChecked == true;
            graph.Blend = Find<CheckBox>("BlendCheck").IsChecked == true;
            SyncViewportToDocument(); MarkDirty(); graph.Schedule();
        }

        void LoadExample()
        {
            string name = Find<ComboBox>("ExamplePicker").SelectedItem as string;
            if (name == null || !CanReplace()) return;
            ApplyDocument(ExampleLibrary.Create(name), null);
            Status("Exemplo carregado: " + name + ". Edite as condições de cada peça.");
        }

        void CreatePalette()
        {
            WrapPanel palette = Find<WrapPanel>("ColorPalette");
            for (int i = 0; i < Palette.Length; i++)
            {
                string color = Palette[i], name = PaletteNames[i];
                Border dot = new Border { Width = 19, Height = 19, CornerRadius = new CornerRadius(10), Background = Brush(color) };
                Button button = new Button { Tag = color, Content = dot, Width = 40, Height = 38, Padding = new Thickness(0), Margin = new Thickness(0, 0, 7, 5), ToolTip = "Usar cor " + name.ToLowerInvariant() };
                AutomationProperties.SetName(button, "Cor " + name);
                button.Click += delegate
                {
                    if (selectedPiece == null) return;
                    selectedPiece.Color = color; MarkDirty(); UpdatePalette(); RefreshGraph();
                };
                palette.Children.Add(button);
            }
        }

        void UpdatePalette()
        {
            foreach (Button button in Find<WrapPanel>("ColorPalette").Children)
            {
                bool active = selectedPiece != null && string.Equals(selectedPiece.Color, button.Tag as string, StringComparison.OrdinalIgnoreCase);
                button.Background = Brush(active ? "#EEEDFF" : "#FFFFFF");
                button.BorderBrush = Brush(active ? "#4F46E5" : "#D9DFEA");
                button.BorderThickness = new Thickness(active ? 2 : 1);
            }
        }

        void CreateSymbolBar()
        {
            string[] labels = { "x²", "≤", "≥", "|x|", "√", "sin", "π" };
            string[] tokens = { "^2", "<=", ">=", "|x|", "sqrt(x)", "sin(x)", "pi" };
            string[] names = { "Inserir potência ao quadrado", "Inserir menor ou igual", "Inserir maior ou igual", "Inserir valor absoluto", "Inserir raiz quadrada", "Inserir seno", "Inserir constante pi" };
            for (int i = 0; i < labels.Length; i++)
            {
                string token = tokens[i];
                Button button = new Button { Content = labels[i], MinWidth = 36, MinHeight = 34, Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 6, 6), ToolTip = names[i] };
                AutomationProperties.SetName(button, names[i]);
                button.Click += delegate { InsertSymbol(token); };
                Find<WrapPanel>("SymbolBar").Children.Add(button);
            }
        }

        void InsertSymbol(string token)
        {
            if (lastFormulaBox == null) return;
            TextBox box = lastFormulaBox;
            int start = box.SelectionStart;
            string selection = box.SelectedText, insertion = token;
            int placeholder = -1;
            if (token == "|x|")
            {
                insertion = "|" + (selection.Length == 0 ? "x" : selection) + "|";
                if (selection.Length == 0) placeholder = 1;
            }
            else if (token == "sqrt(x)" || token == "sin(x)")
            {
                string prefix = token == "sqrt(x)" ? "sqrt(" : "sin(";
                insertion = prefix + (selection.Length == 0 ? "x" : selection) + ")";
                if (selection.Length == 0) placeholder = prefix.Length;
            }
            else if (token == "^2" && selection.Length > 0) insertion = "(" + selection + ")^2";
            box.SelectedText = insertion; box.Focus();
            box.SelectionStart = start + (placeholder >= 0 ? placeholder : insertion.Length);
            box.SelectionLength = placeholder >= 0 ? 1 : 0;
        }

        static SolidColorBrush Brush(string value)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
            brush.Freeze(); return brush;
        }
    }
}
