// Helpers of the canvas renderer tests: builds operator lists by hand and reads pixels of the rendered page.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    /// <summary>Records operators the way the evaluator would emit them (numbers are boxed doubles).</summary>
    internal sealed class OpBuilder
    {
        public readonly OperatorList List = new OperatorList(false);

        public OpBuilder Op(int fn, params object[] args)
        {
            List.AddOp(fn, args);
            return this;
        }

        public OpBuilder Fill(string hex) { return Op(Ops.SetFillRGBColor, hex); }

        public OpBuilder StrokeColor(string hex) { return Op(Ops.SetStrokeRGBColor, hex); }

        public OpBuilder Width(double w) { return Op(Ops.SetLineWidth, w); }

        public OpBuilder Cm(double a, double b, double c, double d, double e, double f) { return Op(Ops.Transform, a, b, c, d, e, f); }

        public OpBuilder TextMatrix(double a, double b, double c, double d, double e, double f)
        {
            return Op(Ops.SetTextMatrix, new object[] { new object[] { a, b, c, d, e, f } });
        }

        public OpBuilder Save() { return Op(Ops.Save); }

        public OpBuilder Restore() { return Op(Ops.Restore); }

        public OpBuilder GState(params object[][] states) { return Op(Ops.SetGState, new object[] { states }); }

        /// <summary>constructPath with the painting operator <paramref name="paintOp"/> and a DrawOps buffer.</summary>
        public OpBuilder Path(int paintOp, params float[] buffer)
        {
            return Op(Ops.ConstructPath, paintOp, new object[] { buffer }, new float[] { 0, 0, 0, 0 });
        }

        public OpBuilder Rect(int paintOp, float x, float y, float w, float h)
        {
            return Path(paintOp, RectBuffer(x, y, w, h));
        }

        public static float[] RectBuffer(float x, float y, float w, float h)
        {
            return new float[]
            {
                DrawOps.MoveTo, x, y, DrawOps.LineTo, x + w, y, DrawOps.LineTo, x + w, y + h, DrawOps.LineTo, x, y + h,
                DrawOps.ClosePath,
            };
        }

        public OpBuilder Line(int paintOp, float x0, float y0, float x1, float y1)
        {
            return Path(paintOp, DrawOps.MoveTo, x0, y0, DrawOps.LineTo, x1, y1);
        }

        public static object[] G(string key, object value) { return new object[] { key, value }; }
    }

    internal static class CanvasTestKit
    {
        public const uint White = 0xFFFFFFFF;
        public const uint Red = 0xFFFF0000;
        public const uint Green = 0xFF00FF00;
        public const uint Blue = 0xFF0000FF;
        public const uint Black = 0xFF000000;
        public const uint Yellow = 0xFFFFFF00;

        /// <summary>Renders at 72 dpi on a view box [0 0 w h]: one PDF unit is one pixel.</summary>
        public static DibBitmap Render(OpBuilder b, int w = 100, int h = 100, PageRenderOptions options = null,
            CanvasRenderServices services = null, int rotate = 0)
        {
            if (services == null) services = new CanvasRenderServices { ThrowOnError = true };
            DibBitmap bmp = OperatorListRenderer.Render(b.List, new double[] { 0, 0, w, h }, rotate, 1, options, services);
            return bmp;
        }

        /// <summary>The pixel (ARGB) of the cell x..x+1, y..y+1 of the page (PDF y up), 72 dpi, unrotated.</summary>
        public static uint Cell(DibBitmap bmp, int x, int y)
        {
            return Px.Get(bmp, x, bmp.Height - 1 - y);
        }

        public static int Channel(uint argb, int shift) { return (int)((argb >> shift) & 0xFF); }

        public static bool Near(uint a, uint b, int tolerance = 2)
        {
            for (int s = 0; s <= 24; s += 8)
            {
                if (System.Math.Abs(Channel(a, s) - Channel(b, s)) > tolerance) return false;
            }
            return true;
        }

        public static Dictionary<uint, int> Histogram(DibBitmap bmp)
        {
            var h = new Dictionary<uint, int>();
            for (int y = 0; y < bmp.Height; y++)
            {
                for (int x = 0; x < bmp.Width; x++)
                {
                    uint p = Px.Get(bmp, x, y);
                    int n;
                    h.TryGetValue(p, out n);
                    h[p] = n + 1;
                }
            }
            return h;
        }
    }
}
