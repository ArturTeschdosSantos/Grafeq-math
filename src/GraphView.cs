using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GrafeqMath
{
    public sealed class ActionCommand : ICommand
    {
        readonly Action action;
        public ActionCommand(Action action) { this.action = action; }
        public bool CanExecute(object parameter) { return true; }
        public void Execute(object parameter) { action(); }
        public event EventHandler CanExecuteChanged { add { } remove { } }
    }

    public sealed class GraphView : FrameworkElement
    {
        public double CenterX, CenterY;
        public double UnitsPerPixel = 0.017;
        public bool ShowGrid = true, ShowAxes = true, Blend;
        public Action<string> StatusChanged;
        public Action<double, double> CoordinatesChanged;
        public event Action ViewChanged;
        // A transformed previous bitmap remains visible while the next frame is
        // pending. It must never be mistaken for the current exportable frame.
        public bool IsRendering { get { return pendingFrame || isFitting; } }
        public bool HasBitmap { get { return bitmap != null && bitmapVersion == renderVersion && !IsRendering; } }
        public bool IsFrameCurrent { get { return HasBitmap; } }
        public bool HasPendingFrame { get { return IsRendering || bitmapVersion != renderVersion; } }
        readonly DispatcherTimer timer;
        CancellationTokenSource cancellation;
        CancellationTokenSource fitCancellation;
        List<PlotLayer> layers = new List<PlotLayer>();
        BitmapSource bitmap;
        PlotViewport bitmapViewport;
        Point? drag;
        int renderVersion;
        int bitmapVersion = -1;
        int fitVersion;
        bool pendingFrame;
        bool isFitting;
        string pendingNotice;
        public GraphView()
        {
            Focusable = true; ClipToBounds = true; Cursor = Cursors.Cross;
            AutomationProperties.SetName(this, "Plano cartesiano. Use as setas para mover, mais e menos para ampliar e Home para ajustar.");
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(130) };
            timer.Tick += delegate { timer.Stop(); RenderNow(); };
            SizeChanged += delegate { Schedule(); };
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Zoom(0.8); }), Key.Add, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Zoom(1.25); }), Key.Subtract, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Zoom(0.8); }), Key.OemPlus, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Zoom(1.25); }), Key.OemMinus, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Pan(-75, 0); }), Key.Left, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Pan(75, 0); }), Key.Right, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Pan(0, 75); }), Key.Up, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(delegate { Pan(0, -75); }), Key.Down, ModifierKeys.None));
            InputBindings.Add(new KeyBinding(new ActionCommand(Fit), Key.Home, ModifierKeys.None));
        }
        public void SetLayers(List<PlotLayer> value) { layers = value ?? new List<PlotLayer>(); Schedule(); }
        public void Schedule()
        {
            CancelFit();
            pendingNotice = null;
            QueueRender();
        }
        void QueueRender()
        {
            if (cancellation != null) cancellation.Cancel();
            renderVersion++; pendingFrame = true;
            timer.Stop(); timer.Start(); InvalidateVisual();
            Notify("Atualização agendada…");
        }
        void Notify(string message) { if (StatusChanged != null) StatusChanged(message); }
        void CancelFit()
        {
            fitVersion++;
            if (fitCancellation != null) fitCancellation.Cancel();
            isFitting = false;
        }
        public void Stop()
        {
            timer.Stop(); CancelFit();
            if (cancellation != null) cancellation.Cancel();
            renderVersion++; pendingFrame = false;
        }
        public void Zoom(double factor)
        {
            UnitsPerPixel = ZoomScale(factor); Changed();
        }
        double ZoomScale(double factor) { return Math.Max(ProjectDocument.MinimumScale, Math.Min(ProjectDocument.MaximumScale, UnitsPerPixel * factor)); }
        public void Pan(double x, double y) { CenterX += x * UnitsPerPixel; CenterY += y * UnitsPerPixel; Changed(); }
        public void Reset() { CenterX = CenterY = 0; UnitsPerPixel = 12.0 / Math.Max(400, Math.Min(ActualWidth, ActualHeight)); Changed(); }
        void Changed()
        {
            CenterX = Math.Max(-ProjectDocument.MaximumCenter, Math.Min(ProjectDocument.MaximumCenter, CenterX));
            CenterY = Math.Max(-ProjectDocument.MaximumCenter, Math.Min(ProjectDocument.MaximumCenter, CenterY));
            Schedule(); if (ViewChanged != null) ViewChanged();
        }
        public void SetBounds(double xmin, double xmax, double ymin, double ymax)
        {
            ApplyBounds(xmin, xmax, ymin, ymax); Changed();
        }
        static bool Finite(double value) { return !Double.IsNaN(value) && !Double.IsInfinity(value); }
        void ApplyBounds(double xmin, double xmax, double ymin, double ymax)
        {
            double dx = xmax - xmin, dy = ymax - ymin;
            if (!Finite(xmin) || !Finite(xmax) || !Finite(ymin) || !Finite(ymax) ||
                !Finite(dx) || !Finite(dy) || dx <= 0 || dy <= 0)
                throw new ArgumentException("Os limites precisam ser números finitos, com mínimo menor que máximo.");
            double width = ActualWidth >= 100 ? ActualWidth : 640;
            double height = ActualHeight >= 100 ? ActualHeight : 480;
            double unit = Math.Max(dx / Math.Max(40, width - 80), dy / Math.Max(40, height - 65));
            if (!Finite(unit) || unit < ProjectDocument.MinimumScale || unit > ProjectDocument.MaximumScale)
                throw new ArgumentException("Os limites ultrapassam a escala numérica disponível.");
            double cx = xmin + dx * 0.5, cy = ymin + dy * 0.5;
            if (!ProjectDocument.ValidCenter(cx) || !ProjectDocument.ValidCenter(cy))
                throw new ArgumentException("O centro da vista precisa estar entre −10¹² e 10¹² em cada eixo.");
            CenterX = cx; CenterY = cy; UnitsPerPixel = unit;
        }
        List<PlotLayer> SnapshotLayers()
        {
            List<PlotLayer> snapshot = new List<PlotLayer>();
            foreach (PlotLayer layer in layers)
            {
                if (layer == null) continue;
                snapshot.Add(new PlotLayer { Relation = layer.Relation, Visible = layer.Visible, R = layer.R, G = layer.G, B = layer.B });
            }
            return snapshot;
        }
        sealed class FitBounds
        {
            public double MinX = Double.PositiveInfinity, MaxX = Double.NegativeInfinity;
            public double MinY = Double.PositiveInfinity, MaxY = Double.NegativeInfinity;
            public bool Found;
            public int Missing, Clipped, Active;
            public void Include(FitBounds other)
            {
                if (other == null || !other.Found) return;
                Found = true; MinX = Math.Min(MinX, other.MinX); MaxX = Math.Max(MaxX, other.MaxX);
                MinY = Math.Min(MinY, other.MinY); MaxY = Math.Max(MaxY, other.MaxY);
            }
        }
        // Numerical fit is deliberately bounded and centered on the user's
        // viewport. It is not a global solver for arbitrary or unbounded sets.
        static FitBounds FindBounds(List<PlotLayer> snapshot, double width, double height,
            double centerX, double centerY, double unit, CancellationToken token)
        {
            FitBounds total = new FitBounds();
            double rasterScale = Math.Max(1, Math.Max(width / 320, height / 260));
            int rw = Math.Max(48, (int)Math.Ceiling(width / rasterScale));
            int rh = Math.Max(48, (int)Math.Ceiling(height / rasterScale));
            foreach (PlotLayer original in snapshot)
            {
                token.ThrowIfCancellationRequested();
                if (!original.Visible || original.Relation == null) continue;
                total.Active++;
                if (total.Active > 64) throw new ArgumentException("O ajuste admite no máximo 64 peças visíveis.");
                PlotLayer probe = new PlotLayer { Relation = original.Relation, Visible = true, R = 0, G = 0, B = 0 };
                FitBounds firstDetected = null;
                FitBounds bounded = null;
                double expansion = 1;
                for (int pass = 0; pass < 4; pass++, expansion *= 4)
                {
                    token.ThrowIfCancellationRequested();
                    // Refine the widest probe so a modest distant circle is
                    // not lost merely because the search region became wider.
                    int refinement = pass == 3 ? 2 : 1;
                    int sampleWidth = rw * refinement, sampleHeight = rh * refinement;
                    double sampleUnit = unit * rasterScale * expansion / refinement;
                    if (!Finite(sampleUnit) || sampleUnit < 1e-12 || sampleUnit > 1e9) break;
                    PlotViewport view = new PlotViewport { Width = sampleWidth, Height = sampleHeight, CenterX = centerX, CenterY = centerY, UnitsPerPixel = sampleUnit };
                    byte[] raster = GraphRenderer.Render(new PlotLayer[] { probe }, view, false, token);
                    int minX = sampleWidth, maxX = -1, minY = sampleHeight, maxY = -1;
                    for (int py = 0; py < sampleHeight; py++)
                    {
                        if ((py & 15) == 0) token.ThrowIfCancellationRequested();
                        for (int px = 0; px < sampleWidth; px++)
                        {
                            int offset = (py * sampleWidth + px) * 4;
                            if (raster[offset] >= 250 && raster[offset + 1] >= 250 && raster[offset + 2] >= 250) continue;
                            minX = Math.Min(minX, px); maxX = Math.Max(maxX, px);
                            minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
                        }
                    }
                    if (maxX < minX) continue;
                    FitBounds detected = new FitBounds {
                        Found = true,
                        MinX = centerX + (minX - sampleWidth * 0.5) * sampleUnit,
                        MaxX = centerX + (maxX + 1 - sampleWidth * 0.5) * sampleUnit,
                        MinY = centerY - (maxY + 1 - sampleHeight * 0.5) * sampleUnit,
                        MaxY = centerY - (minY - sampleHeight * 0.5) * sampleUnit
                    };
                    if (firstDetected == null) firstDetected = detected;
                    if (minX > 2 && minY > 2 && maxX < sampleWidth - 3 && maxY < sampleHeight - 3)
                    { bounded = detected; break; }
                }
                if (bounded != null) total.Include(bounded);
                else if (firstDetected != null) { total.Include(firstDetected); total.Clipped++; }
                else total.Missing++;
            }
            return total;
        }
        public async void Fit()
        {
            CancelFit(); timer.Stop();
            if (cancellation != null) cancellation.Cancel();
            renderVersion++; pendingFrame = true; isFitting = true;
            int version = fitVersion;
            CancellationTokenSource source = new CancellationTokenSource(); fitCancellation = source;
            List<PlotLayer> snapshot = SnapshotLayers();
            double width = ActualWidth >= 100 ? ActualWidth : 640;
            double height = ActualHeight >= 100 ? ActualHeight : 480;
            double centerX = CenterX, centerY = CenterY, unit = UnitsPerPixel;
            Notify("Procurando as peças na região da vista…"); InvalidateVisual();
            try
            {
                FitBounds bounds = await Task.Run(delegate { return FindBounds(snapshot, width, height, centerX, centerY, unit, source.Token); }, source.Token);
                if (source.IsCancellationRequested || version != fitVersion) return;
                fitCancellation = null; isFitting = false;
                if (bounds.Found)
                {
                    double dx = Math.Max(1e-10, bounds.MaxX - bounds.MinX), dy = Math.Max(1e-10, bounds.MaxY - bounds.MinY);
                    double cx = bounds.MinX + dx * 0.5, cy = bounds.MinY + dy * 0.5;
                    ApplyBounds(cx - dx * .59, cx + dx * .59, cy - dy * .59, cy + dy * .59);
                    pendingNotice = "Ajuste aproximado";
                    if (bounds.Clipped > 0) pendingNotice += "; " + bounds.Clipped + " peça(s) aberta(s) ou cortada(s) pela busca";
                    if (bounds.Missing > 0) pendingNotice += "; " + bounds.Missing + " peça(s) não encontrada(s): mova a vista ou defina limites";
                    if (ViewChanged != null) ViewChanged();
                }
                else pendingNotice = bounds.Active == 0 ? "Ative ou adicione uma peça para ajustar" : "Nenhum traço encontrado na busca até 64 vezes a vista; mova a vista ou defina limites";
                QueueRender();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (version == fitVersion)
                {
                    fitCancellation = null; isFitting = false;
                    pendingNotice = "Não foi possível ajustar: " + ex.Message;
                    QueueRender();
                }
            }
            finally
            {
                if (fitCancellation == source) fitCancellation = null;
                if (version == fitVersion) isFitting = false;
                source.Dispose();
            }
        }
        async void RenderNow()
        {
            if (ActualWidth < 50 || ActualHeight < 50)
            { pendingFrame = false; Notify("Aguardando espaço para desenhar o gráfico."); return; }
            int version=renderVersion;
            if(cancellation!=null) cancellation.Cancel();
            CancellationTokenSource source=new CancellationTokenSource(); cancellation=source;
            double scale=Math.Max(1, Math.Max(ActualWidth/1100,ActualHeight/800));
            PlotViewport view=new PlotViewport { Width=Math.Max(32,(int)(ActualWidth/scale)),Height=Math.Max(32,(int)(ActualHeight/scale)),CenterX=CenterX,CenterY=CenterY,UnitsPerPixel=UnitsPerPixel*scale };
            List<PlotLayer> snapshot=SnapshotLayers();
            bool blend=Blend;
            string notice = pendingNotice;
            Notify("Atualizando gráfico…");
            try
            {
                byte[] pixels=await Task.Run(delegate { return GraphRenderer.Render(snapshot,view,blend,source.Token); },source.Token);
                if(source.IsCancellationRequested||version!=renderVersion) return;
                BitmapSource frame=BitmapSource.Create(view.Width,view.Height,96,96,PixelFormats.Bgra32,null,pixels,view.Width*4);
                frame.Freeze(); bitmap=frame; bitmapViewport=view; bitmapVersion=version; pendingFrame=false; InvalidateVisual();
                Notify((String.IsNullOrEmpty(notice) ? "Gráfico atualizado" : notice) + "  ·  "+snapshot.FindAll(delegate(PlotLayer l){return l.Visible && l.Relation != null;}).Count+" peça(s) visível(is)");
            }
            catch(OperationCanceledException) { }
            catch(Exception ex) { if(version==renderVersion) { pendingFrame=false; Notify("Não foi possível desenhar: "+ex.Message); } }
            finally { if(version==renderVersion)pendingFrame=false; source.Dispose(); if(cancellation==source)cancellation=null; }
        }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            Point pos=e.GetPosition(this); double x=CenterX+(pos.X-ActualWidth/2)*UnitsPerPixel,y=CenterY-(pos.Y-ActualHeight/2)*UnitsPerPixel;
            UnitsPerPixel=ZoomScale(e.Delta>0?.82:1/.82);
            CenterX=x-(pos.X-ActualWidth/2)*UnitsPerPixel; CenterY=y+(pos.Y-ActualHeight/2)*UnitsPerPixel; Changed(); e.Handled=true;
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); drag=e.GetPosition(this); Cursor=Cursors.SizeAll; CaptureMouse(); e.Handled=true; }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { drag=null;Cursor=Cursors.Cross;ReleaseMouseCapture(); }
        protected override void OnLostMouseCapture(MouseEventArgs e) { drag=null;Cursor=Cursors.Cross; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point pos=e.GetPosition(this);
            if(drag.HasValue&&e.LeftButton==MouseButtonState.Pressed)
            { Point before=drag.Value;CenterX-=(pos.X-before.X)*UnitsPerPixel;CenterY+=(pos.Y-before.Y)*UnitsPerPixel;drag=pos;Changed(); }
            if(CoordinatesChanged!=null)CoordinatesChanged(CenterX+(pos.X-ActualWidth/2)*UnitsPerPixel,CenterY-(pos.Y-ActualHeight/2)*UnitsPerPixel);
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w=ActualWidth,h=ActualHeight;if(w<=0||h<=0)return;
            dc.DrawRectangle(Brushes.White,null,new Rect(0,0,w,h));
            if(!Finite(UnitsPerPixel)||UnitsPerPixel<=0||!Finite(CenterX)||!Finite(CenterY))
            { Label(dc,"Defina limites válidos para a vista.",18,18); return; }
            if(bitmap!=null)
            {
                double oldW=bitmapViewport.Width*bitmapViewport.UnitsPerPixel,oldH=bitmapViewport.Height*bitmapViewport.UnitsPerPixel;
                double left=(bitmapViewport.CenterX-oldW/2-CenterX)/UnitsPerPixel+w/2;
                double top=(CenterY-(bitmapViewport.CenterY+oldH/2))/UnitsPerPixel+h/2;
                dc.DrawImage(bitmap,new Rect(left,top,oldW/UnitsPerPixel,oldH/UnitsPerPixel));
            }
            double raw=UnitsPerPixel*75,baseStep=Math.Pow(10,Math.Floor(Math.Log10(raw))),ratio=raw/baseStep;
            double step=baseStep*(ratio>5?10:ratio>2?5:ratio>1?2:1);
            double xmin=CenterX-w*UnitsPerPixel/2,xmax=CenterX+w*UnitsPerPixel/2;
            double ymin=CenterY-h*UnitsPerPixel/2,ymax=CenterY+h*UnitsPerPixel/2;
            Pen grid=new Pen(new SolidColorBrush(Color.FromArgb(130,212,219,231)),.65);
            Pen axis=new Pen(new SolidColorBrush(Color.FromRgb(137,149,170)),1.05);
            double zeroX=w/2-CenterX/UnitsPerPixel,zeroY=h/2+CenterY/UnitsPerPixel;
            // Integer iteration is bounded even when a very large center makes
            // adding a small double step stop advancing at machine precision.
            int maxXTicks = Math.Min(256, (int)Math.Ceiling(w / 50) + 6);
            int maxYTicks = Math.Min(256, (int)Math.Ceiling(h / 50) + 6);
            double firstX = Math.Ceiling(xmin / step) * step;
            double previousX = Double.NegativeInfinity;
            for(int i=0;Finite(firstX)&&Finite(step)&&step>0&&i<maxXTicks;i++)
            {
                double x=firstX+i*step;
                if(!Finite(x)||x>xmax||x<=previousX)break;
                previousX=x;
                double px=(x-CenterX)/UnitsPerPixel+w/2;
                if(ShowGrid)dc.DrawLine(grid,new Point(px,0),new Point(px,h));
                if(ShowAxes&&Math.Abs(x)>step*.001)Label(dc,Format(x),px+4,Math.Min(h-22,Math.Max(5,zeroY+5)));
            }
            double firstY = Math.Ceiling(ymin / step) * step;
            double previousY = Double.NegativeInfinity;
            for(int i=0;Finite(firstY)&&Finite(step)&&step>0&&i<maxYTicks;i++)
            {
                double y=firstY+i*step;
                if(!Finite(y)||y>ymax||y<=previousY)break;
                previousY=y;
                double py=(CenterY-y)/UnitsPerPixel+h/2;
                if(ShowGrid)dc.DrawLine(grid,new Point(0,py),new Point(w,py));
                if(ShowAxes&&Math.Abs(y)>step*.001)Label(dc,Format(y),Math.Min(w-44,Math.Max(6,zeroX+6)),py+3);
            }
            if(ShowAxes)
            {
                if(zeroX>=0&&zeroX<=w)dc.DrawLine(axis,new Point(zeroX,0),new Point(zeroX,h));
                if(zeroY>=0&&zeroY<=h)dc.DrawLine(axis,new Point(0,zeroY),new Point(w,zeroY));
                Label(dc,"x",w-19,Math.Min(h-25,Math.Max(5,zeroY-21)));
                Label(dc,"y",Math.Min(w-20,Math.Max(5,zeroX+8)),8);
            }
            if(IsKeyboardFocused)dc.DrawRectangle(null,new Pen(new SolidColorBrush(Color.FromRgb(79,70,229)),2),new Rect(1,1,w-2,h-2));
        }
        static string Format(double value)
        {
            double magnitude=Math.Abs(value);
            return magnitude!=0&&(magnitude<0.0001||magnitude>=100000)?value.ToString("0.0E+0",CultureInfo.InvariantCulture):value.ToString("0.####",CultureInfo.InvariantCulture);
        }
        void Label(DrawingContext dc,string text,double x,double y)
        {
            FormattedText ft=new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),11,new SolidColorBrush(Color.FromRgb(83,96,120)),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(225,255,255,255)),null,new Rect(x-1,y,ft.Width+2,ft.Height));dc.DrawText(ft,new Point(x,y));
        }
    }
}
