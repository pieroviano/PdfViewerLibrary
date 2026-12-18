// Adapter between the engine's glyph outlines (Fonts/GlyphOutline.cs: pdf.js command lists in font units) and FreeType's
// FT_Outline. Not a port of FreeType code; it uses the FreeType scale computation (FtSize, from ftobjs.c 2.4.3,
// commit a5a32c15) and FT_MulFix (ftcalc.c) so scaled coordinates match what FreeType would produce for the same
// font-unit points.
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.FreeType
{
    public static class OutlineConversion
    {
        /// <summary>The unitsPerEm implied by a font matrix (1/fontMatrix[0], rounded); 1000 when unusable.</summary>
        public static int UnitsPerEmFromFontMatrix(double[] fontMatrix)
        {
            if (fontMatrix == null || fontMatrix.Length < 1 || fontMatrix[0] == 0 || double.IsNaN(fontMatrix[0])) return 1000;
            return (int)Math.Round(1.0 / Math.Abs(fontMatrix[0]));
        }

        /// <summary>
        /// Converts the glyph to an FT_Outline in font units (integers, like a TrueType/CFF loader before scaling).
        /// The leading font matrix transform is dropped; later Save/Transform/Restore (composites, seac) are applied.
        /// Quadratic segments become a conic control point and an on-curve point, cubic segments two cubic control
        /// points and an on-curve point; the on-curve points pdf.js writes between two consecutive conic controls
        /// (TrueType leaves them implicit) are dropped again when they have a fractional coordinate, which proves they
        /// were not stored in the font (see EndContour). Fractional coordinates are floored from
        /// 16.16 like the CFF builder. The closing point equal to the start point is dropped. REVERSE_FILL is set when
        /// the outline has PostScript orientation (counter-clockwise outer contours), as the CFF/Type 1 drivers do.
        /// </summary>
        public static FtOutline ToFontUnits(GlyphOutline glyph)
        {
            if (glyph == null) throw new ArgumentNullException("glyph");

            var xs = new List<double>();
            var ys = new List<double>();
            var tags = new List<byte>();
            var ends = new List<short>();
            var points = new List<FtVector>();
            var outTags = new List<byte>();

            double[] fm = glyph.FontMatrix;
            double[] current = { 1, 0, 0, 1, 0, 0 };
            var stack = new List<double[]>();
            bool first = true;

            foreach (GlyphCommand c in glyph.Commands)
            {
                double[] a = c.Args;
                switch (c.Type)
                {
                    case GlyphCommandType.Save:
                        stack.Add((double[])current.Clone());
                        break;
                    case GlyphCommandType.Restore:
                        if (stack.Count > 0) { current = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1); }
                        else current = new double[] { 1, 0, 0, 1, 0, 0 };
                        break;
                    case GlyphCommandType.Transform:
                        if (!(first && SameMatrix(a, fm))) current = GlyphOutline.Multiply(current, a);
                        break;
                    case GlyphCommandType.Scale:
                        current = GlyphOutline.Multiply(current, new double[] { a[0], 0, 0, a[1], 0, 0 });
                        break;
                    case GlyphCommandType.ClosePath:
                        EndContour(xs, ys, tags, points, outTags, ends);
                        break;
                    case GlyphCommandType.MoveTo:
                        EndContour(xs, ys, tags, points, outTags, ends);
                        Add(xs, ys, tags, current, a[0], a[1], FtConst.CurveTagOn);
                        break;
                    case GlyphCommandType.LineTo:
                        Add(xs, ys, tags, current, a[0], a[1], FtConst.CurveTagOn);
                        break;
                    case GlyphCommandType.QuadraticCurveTo:
                        Add(xs, ys, tags, current, a[0], a[1], FtConst.CurveTagConic);
                        Add(xs, ys, tags, current, a[2], a[3], FtConst.CurveTagOn);
                        break;
                    case GlyphCommandType.CurveTo:
                        Add(xs, ys, tags, current, a[0], a[1], FtConst.CurveTagCubic);
                        Add(xs, ys, tags, current, a[2], a[3], FtConst.CurveTagCubic);
                        Add(xs, ys, tags, current, a[4], a[5], FtConst.CurveTagOn);
                        break;
                }
                first = false;
            }
            EndContour(xs, ys, tags, points, outTags, ends);

            FtOutline outline;
            FtOutline.FT_Outline_New(points.Count, ends.Count, out outline);
            points.CopyTo(outline.Points);
            outTags.CopyTo(outline.Tags);
            ends.CopyTo(outline.Contours);

            if (FtOutlineOps.FT_Outline_Get_Orientation(outline) == FtOrientation.PostScript)
                outline.Flags |= FtConst.OutlineReverseFill;
            return outline;
        }

        /// <summary>A scaled copy: every coordinate is FT_MulFix(value, scale) (16.16 scale giving 26.6 values).</summary>
        public static FtOutline Scale(FtOutline unitsOutline, int xScale, int yScale)
        {
            if (unitsOutline == null) throw new ArgumentNullException("unitsOutline");
            FtOutline o = unitsOutline.Clone();
            for (int i = 0; i < o.NPoints; i++)
            {
                o.Points[i].X = FtCalc.FT_MulFix(o.Points[i].X, xScale);
                o.Points[i].Y = FtCalc.FT_MulFix(o.Points[i].Y, yScale);
            }
            return o;
        }

        /// <summary>Converts to 26.6 coordinates for the given size metrics (see <see cref="FtSize"/>).</summary>
        public static FtOutline ToFtOutline(GlyphOutline glyph, FtSizeMetrics metrics)
        {
            return Scale(ToFontUnits(glyph), metrics.XScale, metrics.YScale);
        }

        /// <summary>
        /// Converts to 26.6 coordinates as FT_Set_Char_Size(charSize26Dot6, charSize26Dot6, dpi, dpi) followed by a
        /// loader that scales with FT_MulFix would. At 72 dpi a char size of 12*64 means 12 ppem.
        /// </summary>
        public static FtOutline ToFtOutline(GlyphOutline glyph, int unitsPerEm, int charSize26Dot6, uint dpi)
        {
            var face = new FtFaceInfo { UnitsPerEM = unitsPerEm };
            FtSizeMetrics m;
            int err = FtSize.FT_Set_Char_Size(ref face, charSize26Dot6, charSize26Dot6, dpi, dpi, out m);
            if (err != FtErr.Ok) throw new ArgumentException("Invalid size request.");
            return ToFtOutline(glyph, m);
        }

        private static bool SameMatrix(double[] a, double[] b)
        {
            if (a.Length != 6 || b == null || b.Length != 6) return false;
            for (int i = 0; i < 6; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        private static int Quantize(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0;
            long q = (long)Math.Round(v * 65536.0);
            return (int)(q >> 16);
        }

        private static void Add(List<double> xs, List<double> ys, List<byte> tags, double[] m, double x, double y, int tag)
        {
            xs.Add(x * m[0] + y * m[2] + m[4]);
            ys.Add(x * m[1] + y * m[3] + m[5]);
            tags.Add((byte)tag);
        }

        private static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-6; }

        // Finishes the current contour held in xs/ys/tags (cleared on return) and appends it, quantized, to the output.
        private static void EndContour(List<double> xs, List<double> ys, List<byte> tags, List<FtVector> points,
            List<byte> outTags, List<short> ends)
        {
            int n = xs.Count;
            // Closing points equal to the start point are redundant (pdf.js can emit two for TrueType contours).
            while (n >= 2 && tags[n - 1] == FtConst.CurveTagOn && Quantize(xs[n - 1]) == Quantize(xs[0])
                && Quantize(ys[n - 1]) == Quantize(ys[0]))
                n--;

            // pdf.js writes the on-curve point implied between two consecutive conic controls explicitly; TrueType
            // (and so FreeType) does not store it. Raw TrueType coordinates are integers, so an on-curve point that is
            // the exact midpoint of its conic neighbours and has a fractional coordinate can only be such an implied
            // point and is dropped. An integer midpoint may be a stored point and is kept (the geometry is the same).
            var keep = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (tags[i] == FtConst.CurveTagOn && n >= 3)
                {
                    int p = (i + n - 1) % n, q = (i + 1) % n;
                    if (tags[p] == FtConst.CurveTagConic && tags[q] == FtConst.CurveTagConic
                        && Near(xs[i], (xs[p] + xs[q]) / 2) && Near(ys[i], (ys[p] + ys[q]) / 2)
                        && (!Near(xs[i], Math.Round(xs[i])) || !Near(ys[i], Math.Round(ys[i]))))
                        continue;
                }
                keep.Add(i);
            }

            if (keep.Count >= 2)
            {
                foreach (int i in keep)
                {
                    points.Add(new FtVector(Quantize(xs[i]), Quantize(ys[i])));
                    outTags.Add(tags[i]);
                }
                ends.Add((short)(points.Count - 1));
            }
            xs.Clear();
            ys.Clear();
            tags.Clear();
        }
    }
}
