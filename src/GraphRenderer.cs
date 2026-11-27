using System;
using System.Collections.Generic;
using System.Threading;

namespace GrafeqMath
{
    public sealed class PlotLayer
    {
        public CompiledRelation Relation;
        public byte R;
        public byte G;
        public byte B;
        public bool Visible = true;
    }

    public sealed class PlotViewport
    {
        public double CenterX = 0;
        public double CenterY = 0;
        public double UnitsPerPixel = 0.015;
        public int Width;
        public int Height;
    }

    /// <summary>
    /// CPU rasterizer for the independent Grafeq Math implementation.
    /// Coordinates use one world unit scale for both axes. Output is opaque BGRA32.
    /// Inequality regions are sampled at pixel centers; equation contours use a
    /// two-pixel marching grid, refined edge roots and antialiased line segments.
    /// This is numerical sampling, not the certified interval engine of GrafEq.
    /// </summary>
    public static class GraphRenderer
    {
        private const int MaximumPixels = 8388608;
        private const int MaximumLayers = 64;
        private const int CellSize = 2;

        public static byte[] Render(IList<PlotLayer> layers, PlotViewport viewport, bool blend, CancellationToken token)
        {
            if (layers == null) throw new ArgumentNullException("layers");
            Validate(viewport);
            if (layers.Count > MaximumLayers)
                throw new ArgumentException("O gráfico pode conter no máximo 64 peças.");
            token.ThrowIfCancellationRequested();
            int width = viewport.Width;
            int height = viewport.Height;
            byte[] pixels = new byte[width * height * 4];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = 255;
            for (int i = 0; i < layers.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                PlotLayer layer = layers[i];
                if (layer == null || !layer.Visible || layer.Relation == null) continue;
                if (layer.Relation.Constraints == null || layer.Relation.Constraints.Count == 0) continue;
                if (!layer.Relation.HasEquality)
                    FillRegion(pixels, layer, viewport, blend, token);
                else
                    DrawContours(pixels, layer, viewport, token);
            }
            token.ThrowIfCancellationRequested();
            return pixels;
        }

        private static void Validate(PlotViewport viewport)
        {
            if (viewport == null) throw new ArgumentNullException("viewport");
            if (viewport.Width < 1 || viewport.Height < 1 || viewport.Width > 4096 || viewport.Height > 4096 ||
                (long)viewport.Width * viewport.Height > MaximumPixels)
                throw new ArgumentException("A vista deve ter entre 1 e 4096 pixels por eixo e até 8 milhões de pixels.");
            if (!Finite(viewport.UnitsPerPixel) || viewport.UnitsPerPixel < 1e-12 || viewport.UnitsPerPixel > 1e9)
                throw new ArgumentException("A escala da vista deve ser um número positivo entre 10^-12 e 10^9.");
            if (!Finite(viewport.CenterX) || !Finite(viewport.CenterY))
                throw new ArgumentException("O centro da vista deve conter números finitos.");
            if (!Finite(viewport.CenterX + viewport.UnitsPerPixel * viewport.Width) ||
                !Finite(viewport.CenterY + viewport.UnitsPerPixel * viewport.Height))
                throw new ArgumentException("Os limites da vista são grandes demais.");
        }

        private static bool Finite(double value)
        {
            return !Double.IsNaN(value) && !Double.IsInfinity(value);
        }

        private static double WorldX(double pixel, PlotViewport viewport)
        {
            return viewport.CenterX + (pixel - viewport.Width * 0.5) * viewport.UnitsPerPixel;
        }

        private static double WorldY(double pixel, PlotViewport viewport)
        {
            return viewport.CenterY - (pixel - viewport.Height * 0.5) * viewport.UnitsPerPixel;
        }

        private static void FillRegion(byte[] pixels, PlotLayer layer, PlotViewport viewport, bool blend, CancellationToken token)
        {
            int width = viewport.Width;
            int height = viewport.Height;
            double alpha = blend ? 0.43 : 0.66;
            byte flatR = (byte)Math.Round(255 * (1 - alpha) + layer.R * alpha);
            byte flatG = (byte)Math.Round(255 * (1 - alpha) + layer.G * alpha);
            byte flatB = (byte)Math.Round(255 * (1 - alpha) + layer.B * alpha);
            for (int y = 0; y < height; y++)
            {
                if ((y & 7) == 0) token.ThrowIfCancellationRequested();
                double worldY = WorldY(y + 0.5, viewport);
                for (int x = 0; x < width; x++)
                {
                    if (!layer.Relation.Contains(WorldX(x + 0.5, viewport), worldY, 0)) continue;
                    int p = (y * width + x) * 4;
                    if (blend)
                    {
                        pixels[p] = Mix(pixels[p], layer.B, alpha);
                        pixels[p + 1] = Mix(pixels[p + 1], layer.G, alpha);
                        pixels[p + 2] = Mix(pixels[p + 2], layer.R, alpha);
                    }
                    else
                    {
                        pixels[p] = flatB;
                        pixels[p + 1] = flatG;
                        pixels[p + 2] = flatR;
                    }
                }
            }
        }

        private struct Point
        {
            public double X;
            public double Y;
            public Point(double x, double y) { X = x; Y = y; }
        }

        private static double Evaluate(Constraint constraint, double px, double py, PlotViewport viewport)
        {
            return constraint.Evaluate(WorldX(px, viewport), WorldY(py, viewport));
        }

        private static void DrawContours(byte[] pixels, PlotLayer layer, PlotViewport viewport, CancellationToken token)
        {
            // A single equality traces the curve. Other constraints only clip it.
            // Several independent equalities can reduce the result to isolated
            // intersections; sampling of such degenerate sets is not guaranteed.
            Constraint primary = null;
            for (int i = 0; i < layer.Relation.Constraints.Count; i++)
                if (layer.Relation.Constraints[i].IsEquality) { primary = layer.Relation.Constraints[i]; break; }
            if (primary == null) return;
            int cols = (viewport.Width + CellSize - 1) / CellSize + 1;
            int rows = (viewport.Height + CellSize - 1) / CellSize + 1;
            double[] top = new double[cols];
            double[] bottom = new double[cols];
            for (int x = 0; x < cols; x++)
                top[x] = Evaluate(primary, Math.Min(x * CellSize, viewport.Width), 0, viewport);
            Point[] crossings = new Point[4];
            for (int row = 0; row < rows - 1; row++)
            {
                token.ThrowIfCancellationRequested();
                double y0 = Math.Min(row * CellSize, viewport.Height);
                double y1 = Math.Min((row + 1) * CellSize, viewport.Height);
                for (int x = 0; x < cols; x++)
                    bottom[x] = Evaluate(primary, Math.Min(x * CellSize, viewport.Width), y1, viewport);
                for (int col = 0; col < cols - 1; col++)
                {
                    if ((col & 127) == 0) token.ThrowIfCancellationRequested();
                    double a = top[col], b = top[col + 1], d = bottom[col], e = bottom[col + 1];
                    if (!Finite(a) || !Finite(b) || !Finite(d) || !Finite(e)) continue;
                    bool sa = a >= 0, sb = b >= 0, sd = d >= 0, se = e >= 0;
                    if (sa == sb && sa == sd && sa == se) continue;
                    double x0 = col * CellSize;
                    double x1 = Math.Min((col + 1) * CellSize, viewport.Width);
                    int n = 0;
                    Point result;
                    if (sa != sb && EdgeRoot(primary, new Point(x0, y0), new Point(x1, y0), a, b, viewport, out result)) crossings[n++] = result;
                    if (sb != se && EdgeRoot(primary, new Point(x1, y0), new Point(x1, y1), b, e, viewport, out result)) crossings[n++] = result;
                    if (se != sd && EdgeRoot(primary, new Point(x1, y1), new Point(x0, y1), e, d, viewport, out result)) crossings[n++] = result;
                    if (sd != sa && EdgeRoot(primary, new Point(x0, y1), new Point(x0, y0), d, a, viewport, out result)) crossings[n++] = result;
                    if (n == 2)
                        Stroke(pixels, layer, primary, viewport, crossings[0], crossings[1]);
                    else if (n == 4)
                    {
                        double center = Evaluate(primary, (x0 + x1) * 0.5, (y0 + y1) * 0.5, viewport);
                        if (Finite(center) && (center >= 0) == sa)
                        {
                            Stroke(pixels, layer, primary, viewport, crossings[0], crossings[1]);
                            Stroke(pixels, layer, primary, viewport, crossings[2], crossings[3]);
                        }
                        else if (Finite(center))
                        {
                            Stroke(pixels, layer, primary, viewport, crossings[0], crossings[3]);
                            Stroke(pixels, layer, primary, viewport, crossings[1], crossings[2]);
                        }
                    }
                }
                double[] swap = top; top = bottom; bottom = swap;
            }
        }

        private static bool EdgeRoot(Constraint constraint, Point a, Point b, double fa, double fb, PlotViewport viewport, out Point result)
        {
            result = a;
            if (fa == 0) return true;
            if (fb == 0) { result = b; return true; }
            double startingMinimum = Math.Min(Math.Abs(fa), Math.Abs(fb));
            double bestValue = startingMinimum;
            Point best = Math.Abs(fa) < Math.Abs(fb) ? a : b;
            // A sign change alone is not sufficient: a pole also changes signs.
            // Require an actual large reduction in the residual at an interior
            // point, rejecting discontinuities such as y=1/x at x=0.
            double fraction = fa / (fa - fb);
            if (Finite(fraction) && fraction > 0 && fraction < 1)
            {
                Point candidate = new Point(a.X + (b.X - a.X) * fraction, a.Y + (b.Y - a.Y) * fraction);
                double fc = Evaluate(constraint, candidate.X, candidate.Y, viewport);
                if (Finite(fc) && Math.Abs(fc) < bestValue) { best = candidate; bestValue = Math.Abs(fc); }
                if (fc == 0) { result = candidate; return true; }
            }
            for (int iteration = 0; iteration < 15; iteration++)
            {
                Point mid = new Point((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5);
                double fm = Evaluate(constraint, mid.X, mid.Y, viewport);
                if (!Finite(fm)) return false;
                if (Math.Abs(fm) < bestValue) { bestValue = Math.Abs(fm); best = mid; }
                if (fm == 0) { result = mid; return true; }
                if ((fm >= 0) == (fa >= 0)) { a = mid; fa = fm; }
                else { b = mid; fb = fm; }
            }
            if (bestValue <= startingMinimum * 0.025)
            {
                result = best;
                return true;
            }
            return false;
        }

        private static bool AcceptClipping(CompiledRelation relation, Constraint primary, double x, double y, double unit)
        {
            for (int i = 0; i < relation.Constraints.Count; i++)
            {
                Constraint constraint = relation.Constraints[i];
                if (Object.ReferenceEquals(constraint, primary)) continue;
                if (constraint.IsEquality)
                {
                    double v = constraint.Evaluate(x, y);
                    double vx = constraint.Evaluate(x + unit * 0.5, y);
                    double vy = constraint.Evaluate(x, y + unit * 0.5);
                    if (!Finite(v) || !Finite(vx) || !Finite(vy)) return false;
                    double residualTolerance = (Math.Abs(vx - v) + Math.Abs(vy - v)) * 1.4;
                    if (Math.Abs(v) > residualTolerance) return false;
                }
                else if (!constraint.Accept(x, y, 0)) return false;
            }
            return true;
        }

        private static void Stroke(byte[] pixels, PlotLayer layer, Constraint primary, PlotViewport viewport, Point a, Point b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double lengthSquared = dx * dx + dy * dy;
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(a.X, b.X) - 2));
            int maxX = Math.Min(viewport.Width - 1, (int)Math.Ceiling(Math.Max(a.X, b.X) + 2));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, b.Y) - 2));
            int maxY = Math.Min(viewport.Height - 1, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + 2));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    double t = lengthSquared < 1e-20 ? 0 : ((x + 0.5 - a.X) * dx + (y + 0.5 - a.Y) * dy) / lengthSquared;
                    t = Math.Max(0, Math.Min(1, t));
                    double projectedX = a.X + t * dx;
                    double projectedY = a.Y + t * dy;
                    double distance = Math.Sqrt((x + 0.5 - projectedX) * (x + 0.5 - projectedX) + (y + 0.5 - projectedY) * (y + 0.5 - projectedY));
                    double coverage = Math.Max(0, Math.Min(1, 1.55 - distance));
                    if (coverage <= 0) continue;
                    if (!AcceptClipping(layer.Relation, primary, WorldX(projectedX, viewport), WorldY(projectedY, viewport), viewport.UnitsPerPixel)) continue;
                    int index = (y * viewport.Width + x) * 4;
                    pixels[index] = Mix(pixels[index], layer.B, coverage);
                    pixels[index + 1] = Mix(pixels[index + 1], layer.G, coverage);
                    pixels[index + 2] = Mix(pixels[index + 2], layer.R, coverage);
                }
            }
        }

        private static byte Mix(byte background, byte foreground, double alpha)
        {
            return (byte)Math.Max(0, Math.Min(255, Math.Round(background * (1 - alpha) + foreground * alpha)));
        }
    }
}
