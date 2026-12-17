// Ported from pdf.js src/shared/util.js (Util.singularValueDecompose2dScale, Util.transform helpers)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Project: PdfViewerLibrary.Engine. Small affine helpers (double precision) shared by the shading, tiling and
// transparency painters.
using System;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Paint
{
    internal static class PaintMath
    {
        public static double[] ToArray(CfxMatrix m)
        {
            return new double[] { m.A, m.B, m.C, m.D, m.E, m.F };
        }

        /// <summary>Applies <paramref name="first"/>, then <paramref name="second"/> (PDF row-vector order).</summary>
        public static double[] Multiply(double[] first, double[] second)
        {
            return new[]
            {
                first[0] * second[0] + first[1] * second[2],
                first[0] * second[1] + first[1] * second[3],
                first[2] * second[0] + first[3] * second[2],
                first[2] * second[1] + first[3] * second[3],
                first[4] * second[0] + first[5] * second[2] + second[4],
                first[4] * second[1] + first[5] * second[3] + second[5]
            };
        }

        /// <summary>The inverse matrix, or null when it is singular or not finite.</summary>
        public static double[] Invert(double[] m)
        {
            double det = m[0] * m[3] - m[1] * m[2];
            if (det == 0 || double.IsNaN(det) || double.IsInfinity(det))
            {
                return null;
            }
            return new[]
            {
                m[3] / det, -m[1] / det, -m[2] / det, m[0] / det,
                (m[2] * m[5] - m[3] * m[4]) / det,
                (m[1] * m[4] - m[0] * m[5]) / det
            };
        }

        public static void Apply(double[] m, double x, double y, out double ox, out double oy)
        {
            ox = m[0] * x + m[2] * y + m[4];
            oy = m[1] * x + m[3] * y + m[5];
        }

        /// <summary>pdf.js <c>Util.singularValueDecompose2dScale</c>.</summary>
        public static void SingularScale(double[] m, out double s0, out double s1)
        {
            double a = m[0] * m[0] + m[1] * m[1];
            double b = m[0] * m[2] + m[1] * m[3];
            double c = m[2] * m[2] + m[3] * m[3];
            double first = (a + c) / 2;
            double second = Math.Sqrt(first * first - (a * c - b * b));
            double v0 = first + second;
            double v1 = first - second;
            s0 = Math.Sqrt(v0 == 0 || double.IsNaN(v0) ? 1 : v0);
            s1 = Math.Sqrt(v1 == 0 || double.IsNaN(v1) ? 1 : v1);
        }

        /// <summary>JS <c>Math.round</c>.</summary>
        public static double JsRound(double v)
        {
            return Math.Floor(v + 0.5);
        }

        /// <summary>The device pixel box (outset by one pixel) of a rectangle [x0, y0, x1, y1] transformed by <paramref name="m"/>.</summary>
        public static FxRect DeviceBounds(double[] m, double x0, double y0, double x1, double y1)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                double ox, oy;
                Apply(m, (i & 1) == 0 ? x0 : x1, (i & 2) == 0 ? y0 : y1, out ox, out oy);
                minX = Math.Min(minX, ox);
                maxX = Math.Max(maxX, ox);
                minY = Math.Min(minY, oy);
                maxY = Math.Max(maxY, oy);
            }
            if (double.IsNaN(minX) || double.IsNaN(minY) || double.IsNaN(maxX) || double.IsNaN(maxY))
            {
                return new FxRect(0, 0, 0, 0);
            }
            const double Limit = 1e9;
            return new FxRect((int)Math.Max(-Limit, Math.Floor(minX) - 1), (int)Math.Max(-Limit, Math.Floor(minY) - 1),
                (int)Math.Min(Limit, Math.Ceiling(maxX) + 1), (int)Math.Min(Limit, Math.Ceiling(maxY) + 1));
        }

        public static byte ClampByte(double v)
        {
            if (!(v > 0))
            {
                return 0;
            }
            return v >= 255 ? (byte)255 : (byte)v;
        }

        /// <summary>Source-over of non-premultiplied RGBA (0..255 channels); result written to the dst* values.</summary>
        public static void Over(int sr, int sg, int sb, int sa, ref int dr, ref int dg, ref int db, ref int da)
        {
            if (sa == 255 || da == 0)
            {
                dr = sr; dg = sg; db = sb; da = sa;
                return;
            }
            if (sa == 0)
            {
                return;
            }
            int outA = sa * 255 + da * (255 - sa);
            // outA is scaled by 255.
            double fs = sa * 255.0 / outA;
            double fd = 1 - fs;
            dr = (int)Math.Round(sr * fs + dr * fd);
            dg = (int)Math.Round(sg * fs + dg * fd);
            db = (int)Math.Round(sb * fs + db * fd);
            da = (int)Math.Round(outA / 255.0);
        }
    }

    /// <summary>Clips a painting to a rectangle [x0, y0, x1, y1] given in the space that <c>deviceToSpace</c> maps to.</summary>
    internal sealed class BoxClip
    {
        private readonly double[] _inv;
        private readonly double _x0, _y0, _x1, _y1;
        private readonly bool _aa;

        public BoxClip(double[] deviceToSpace, double[] bbox, bool antiAlias)
        {
            _inv = deviceToSpace;
            _x0 = Math.Min(bbox[0], bbox[2]);
            _x1 = Math.Max(bbox[0], bbox[2]);
            _y0 = Math.Min(bbox[1], bbox[3]);
            _y1 = Math.Max(bbox[1], bbox[3]);
            _aa = antiAlias;
        }

        private bool Inside(double dx, double dy)
        {
            double x, y;
            PaintMath.Apply(_inv, dx, dy, out x, out y);
            return x >= _x0 && x <= _x1 && y >= _y0 && y <= _y1;
        }

        /// <summary>Coverage 0..1 of the device pixel (px, py).</summary>
        public double Coverage(int px, int py)
        {
            bool center = Inside(px + 0.5, py + 0.5);
            if (!_aa)
            {
                return center ? 1 : 0;
            }
            int corners = 0;
            if (Inside(px, py)) corners++;
            if (Inside(px + 1, py)) corners++;
            if (Inside(px, py + 1)) corners++;
            if (Inside(px + 1, py + 1)) corners++;
            if (corners == 4)
            {
                return 1;
            }
            if (corners == 0 && !center)
            {
                return 0;
            }
            int hits = 0;
            for (int j = 0; j < 4; j++)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (Inside(px + (i + 0.5) / 4, py + (j + 0.5) / 4))
                    {
                        hits++;
                    }
                }
            }
            return hits / 16.0;
        }
    }

    /// <summary>The shared last step of the painters: composites an ARGB layer over a target through a clip.</summary>
    internal static class LayerCompositor
    {
        public static DibBitmap CreateLayer(int width, int height)
        {
            var layer = new DibBitmap();
            if (!layer.Create(width, height, FxDibFormat.Bgra))
            {
                throw new InvalidOperationException("Cannot allocate a " + width + "x" + height + " layer.");
            }
            return layer;
        }

        public static FxRect Region(DibBitmap target, Agg.AggClipRgn clip)
        {
            FxRect region = clip.Box;
            region.Intersect(0, 0, target.Width, target.Height);
            return region;
        }

        public static void Composite(DibBitmap target, DibBitmap layer, FxRect region, Agg.AggClipRgn clip, double alpha)
        {
            if (alpha < 1)
            {
                layer.MultiplyAlpha((float)alpha);
            }
            FxRect box = clip.Box;
            target.CompositeBitmap(region.Left, region.Top, region.Width, region.Height, layer, 0, 0, BlendMode.Normal, box,
                clip.Mask, false);
        }
    }
}
