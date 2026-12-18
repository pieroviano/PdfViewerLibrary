// Part of PdfViewerLibrary.Engine, the C# PDF engine: where a glyph outline lands on the device pixel grid.
//
// Not a port. PDFium rounds glyph origins to whole pixels and draws cached FreeType bitmaps; the reference renders
// (see corpus/ACCEPTANCE.md, "Glyph fidelity") do not: measured against them, rounding x is clearly worse than the exact
// position, while truncating the baseline (the origin along the text's "up" axis) to the pixel row is clearly better. So the
// outline is drawn at its exact horizontal position and the baseline snaps to the row above (floor), which keeps the
// baseline and the bottom of the letters crisp, as the reference's hinted glyphs are.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    internal static class GlyphPlacement
    {
        /// <summary>
        /// Snaps the origin of the glyph matrix (a, b, c, d, e, f: outline units to device pixels) along the baseline normal
        /// when the text is axis aligned (upright, or turned by a multiple of 90 degrees); other angles are left alone.
        /// Returns true if the origin was changed.
        /// </summary>
        internal static bool SnapBaseline(double[] gm)
        {
            double a = Math.Abs(gm[0]), b = Math.Abs(gm[1]), c = Math.Abs(gm[2]), d = Math.Abs(gm[3]);
            double eps = 1e-6 * Math.Max(Math.Max(a, b), Math.Max(c, d));
            if (b <= eps && c <= eps)
            {
                gm[5] = Math.Floor(gm[5]);
                return true;
            }
            if (a <= eps && d <= eps)
            {
                gm[4] = Math.Floor(gm[4]);
                return true;
            }
            return false;
        }

        /// <summary>The glyph matrix of a glyph: snapped baseline (optional) plus the text offsets, in device pixels.</summary>
        internal static void Place(double[] gm, bool snapBaseline, double offsetX, double offsetY)
        {
            if (snapBaseline) SnapBaseline(gm);
            gm[4] += offsetX;
            gm[5] += offsetY;
        }
    }
}
