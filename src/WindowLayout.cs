using System;
using System.Windows;
using System.Windows.Controls;

namespace GrafeqMath
{
    internal static class WindowLayout
    {
        public static void Attach(Window window)
        {
            Rect area = SystemParameters.WorkArea;
            window.Width = Math.Min(window.Width, area.Width);
            window.Height = Math.Min(window.Height, area.Height);
            var editor = (Border)window.FindName("EditorPane");
            var plot = (Grid)window.FindName("PlotPane");
            var divider = (GridSplitter)window.FindName("Divider");
            var sidebar = (ColumnDefinition)window.FindName("SidebarColumn");
            var dividerColumn = (ColumnDefinition)window.FindName("DividerColumn");
            var tabs = (StackPanel)window.FindName("CompactTabs");
            var editTab = (RadioButton)window.FindName("ShowEditorTab");
            var graphTab = (RadioButton)window.FindName("ShowGraphTab");
            var tools = (WrapPanel)window.FindName("FileTools");
            bool? previousCompact = null;
            GridLength savedWidth = sidebar.Width;
            Action update = delegate
            {
                double width = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
                bool compact = width < 930;
                if (compact != previousCompact)
                {
                    if (compact)
                    {
                        savedWidth = sidebar.Width;
                        sidebar.MinWidth = 0;
                        sidebar.Width = new GridLength(0);
                    }
                    else
                    {
                        sidebar.MinWidth = 296;
                        sidebar.Width = savedWidth;
                    }
                    dividerColumn.Width = new GridLength(compact ? 0 : 5);
                    divider.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
                    tabs.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
                    Grid.SetColumn(editor, compact ? 2 : 0);
                    Grid.SetColumn(tools, compact ? 0 : 1);
                    Grid.SetColumnSpan(tools, compact ? 2 : 1);
                    Grid.SetRow(tools, compact ? 1 : 0);
                    tools.Margin = new Thickness(0,compact ? 8 : 0,0,0);
                    previousCompact = compact;
                }
                bool editOnly = compact && editTab.IsChecked == true;
                editor.Visibility = !compact || editOnly ? Visibility.Visible : Visibility.Collapsed;
                plot.Visibility = editOnly ? Visibility.Collapsed : Visibility.Visible;
            };
            window.SizeChanged += delegate { update(); };
            editTab.Checked += delegate { update(); };
            graphTab.Checked += delegate { update(); };
            update();
        }
    }
}
