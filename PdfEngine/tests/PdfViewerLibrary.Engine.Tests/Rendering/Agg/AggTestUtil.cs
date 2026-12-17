using System;
using PdfViewerLibrary.Engine.Rendering.Agg;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Agg
{
    /// <summary>A renderer that stores the cover of every pixel it is given (0..255).</summary>
    internal sealed class CoverageSink : IScanlineRenderer
    {
        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Cov;
        public int Scanlines;

        public CoverageSink(int w, int h)
        {
            Width = w;
            Height = h;
            Cov = new byte[w * h];
        }

        public void Prepare(uint maxSpanLen)
        {
        }

        public void Render(ScanlineU8 sl)
        {
            Scanlines++;
            int y = sl.Y;
            for (int n = 0; n < sl.NumSpans; n++)
            {
                ScanlineU8.Span s = sl.Spans[sl.Begin + n];
                int len = Math.Abs((int)s.Len);
                for (int i = 0; i < len; i++)
                {
                    int x = s.X + i;
                    if (x >= 0 && x < Width && y >= 0 && y < Height)
                    {
                        Cov[y * Width + x] = sl.Covers[s.CoversOffset + (s.Len < 0 ? 0 : i)];
                    }
                }
            }
        }

        public double Area()
        {
            double sum = 0;
            for (int i = 0; i < Cov.Length; i++)
            {
                sum += Cov[i];
            }
            return sum / 255.0;
        }

        public int At(int x, int y)
        {
            return Cov[y * Width + x];
        }
    }

    internal static class AggTestUtil
    {
        public static PathStorage Poly(params float[] xy)
        {
            PathStorage p = new PathStorage();
            p.MoveTo(xy[0], xy[1]);
            for (int i = 2; i < xy.Length; i += 2)
            {
                p.LineTo(xy[i], xy[i + 1]);
            }
            p.EndPoly();
            return p;
        }

        public static PathStorage Rect(float x1, float y1, float x2, float y2)
        {
            return Poly(x1, y1, x2, y1, x2, y2, x1, y2);
        }

        public static PathStorage Circle(float cx, float cy, float r)
        {
            const float k = 0.5522847498f;
            PathStorage p = new PathStorage();
            p.MoveTo(cx + r, cy);
            p.AddPath(new Curve4(cx + r, cy, cx + r, cy + k * r, cx + k * r, cy + r, cx, cy + r));
            p.AddPath(new Curve4(cx, cy + r, cx - k * r, cy + r, cx - r, cy + k * r, cx - r, cy));
            p.AddPath(new Curve4(cx - r, cy, cx - r, cy - k * r, cx - k * r, cy - r, cx, cy - r));
            p.AddPath(new Curve4(cx, cy - r, cx + k * r, cy - r, cx + r, cy - k * r, cx + r, cy));
            p.EndPoly();
            return p;
        }

        /// <summary>Rasterizes into a w x h coverage grid, clipped to the grid.</summary>
        public static CoverageSink Fill(IVertexSource path, FillingRule rule, int w, int h,
                                        bool noSmooth = false, bool clip = true)
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            if (clip)
            {
                ras.ClipBox(0, 0, w, h);
            }
            ras.FillingRule = rule;
            ras.AddPath(path);
            CoverageSink sink = new CoverageSink(w, h);
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), sink, noSmooth);
            return sink;
        }

        public static CoverageSink FillRasterizer(RasterizerScanlineAa ras, int w, int h, bool noSmooth = false)
        {
            CoverageSink sink = new CoverageSink(w, h);
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), sink, noSmooth);
            return sink;
        }

        /// <summary>Strokes a path with the given parameters and fills the outline (non-zero).</summary>
        public static CoverageSink Stroke(IVertexSource path, float width, LineCap cap, LineJoin join,
                                          float miterLimit, int w, int h)
        {
            ConvStroke stroke = new ConvStroke(path);
            stroke.Width = width;
            stroke.LineCap = cap;
            stroke.LineJoin = join;
            stroke.MiterLimit = miterLimit;
            return Fill(stroke, FillingRule.NonZero, w, h);
        }

        public static System.Collections.Generic.List<float[]> Collect(IVertexSource vs)
        {
            System.Collections.Generic.List<float[]> list = new System.Collections.Generic.List<float[]>();
            vs.Rewind(0);
            float x, y;
            uint cmd;
            int guard = 0;
            while (!AggBasics.IsStop(cmd = vs.Vertex(out x, out y)))
            {
                list.Add(new float[] { cmd, x, y });
                if (++guard > 100000)
                {
                    throw new InvalidOperationException("runaway vertex source");
                }
            }
            return list;
        }
    }
}
