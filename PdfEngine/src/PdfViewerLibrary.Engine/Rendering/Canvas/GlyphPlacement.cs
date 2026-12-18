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
        /// when the baseline is axis aligned (upright, or turned by a multiple of 90 degrees, sheared or not); other angles are left alone.
        /// The floor is in device space (toward -x or -y) for every direction, so for 180 and 270 degree text it moves the baseline toward the
        /// descender side; only upright text was measured against the references (see ACCEPTANCE.md, "Rotated text is unmeasured").
        /// Returns true if the origin was changed.
        /// </summary>
        internal static bool SnapBaseline(double[] gm)
        {
            double a = Math.Abs(gm[0]), b = Math.Abs(gm[1]);
            double eps = 1e-6 * Math.Max(a, b);
            // The baseline direction is (a, b); a shear (c) does not change it. The tolerance absorbs rounding error
            // in matrix products (a baseline meant for row 21 must not come out as 20.99999999 and floor to 20).
            if (b <= eps && a > 0)
            {
                gm[5] = Math.Floor(gm[5] + 1e-7);
                return true;
            }
            if (a <= eps && b > 0)
            {
                gm[4] = Math.Floor(gm[4] + 1e-7);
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
