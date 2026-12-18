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
        /// Quadratic segments become conic control points followed by an on-curve point (pdf.js always emits the
        /// explicit on-curve point), cubic segments two cubic control points. Fractional coordinates are floored from
        /// 16.16 like the CFF builder. The closing point equal to the start point is dropped. REVERSE_FILL is set when
        /// the outline has PostScript orientation (counter-clockwise outer contours), as the CFF/Type 1 drivers do.
        /// </summary>
        public static FtOutline ToFontUnits(GlyphOutline glyph)
        {
            if (glyph == null) throw new ArgumentNullException("glyph");

            var points = new List<FtVector>();
            var tags = new List<byte>();
            var ends = new List<short>();
            int contourStart = 0;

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
                        EndContour(points, tags, ends, ref contourStart);
                        break;
                    case GlyphCommandType.MoveTo:
                        EndContour(points, tags, ends, ref contourStart);
                        Add(points, tags, current, a[0], a[1], FtConst.CurveTagOn);
                        break;
                    case GlyphCommandType.LineTo:
                        Add(points, tags, current, a[0], a[1], FtConst.CurveTagOn);
                        break;
                    case GlyphCommandType.QuadraticCurveTo:
                        Add(points, tags, current, a[0], a[1], FtConst.CurveTagConic);
                        Add(points, tags, current, a[2], a[3], FtConst.CurveTagOn);
                        break;
                    case GlyphCommandType.CurveTo:
                        Add(points, tags, current, a[0], a[1], FtConst.CurveTagCubic);
                        Add(points, tags, current, a[2], a[3], FtConst.CurveTagCubic);
                        Add(points, tags, current, a[4], a[5], FtConst.CurveTagOn);
                        break;
                }
                first = false;
            }
            EndContour(points, tags, ends, ref contourStart);

            FtOutline outline;
            FtOutline.FT_Outline_New(points.Count, ends.Count, out outline);
            points.CopyTo(outline.Points);
            tags.CopyTo(outline.Tags);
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

        private static void Add(List<FtVector> points, List<byte> tags, double[] m, double x, double y, int tag)
        {
            double tx = x * m[0] + y * m[2] + m[4];
            double ty = x * m[1] + y * m[3] + m[5];
            points.Add(new FtVector(Quantize(tx), Quantize(ty)));
            tags.Add((byte)tag);
        }

        private static void EndContour(List<FtVector> points, List<byte> tags, List<short> ends, ref int start)
        {
            int count = points.Count - start;
            if (count >= 2 && tags[points.Count - 1] == FtConst.CurveTagOn
                && points[points.Count - 1].X == points[start].X && points[points.Count - 1].Y == points[start].Y)
            {
                points.RemoveAt(points.Count - 1);
                tags.RemoveAt(tags.Count - 1);
                count--;
            }
            if (count < 2)
            {
                points.RemoveRange(start, points.Count - start);
                tags.RemoveRange(start, tags.Count - start);
                return;
            }
            ends.Add((short)(points.Count - 1));
            start = points.Count;
        }
    }
}
