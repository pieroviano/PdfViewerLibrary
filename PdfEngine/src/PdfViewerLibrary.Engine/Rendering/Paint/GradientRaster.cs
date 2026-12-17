// Ported from pdf.js src/display/pattern_helper.js (RadialAxialShadingPattern: _createGradient, _createReversedGradient,
// areConic) (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// pdf.js hands the colour stops to a canvas linear/radial gradient. The canvas gradient rule (HTML canvas spec, "paint
// a gradient": for each pixel, the largest t whose circle contains the pixel and has a non-negative radius; colour
// stops interpolated in non-premultiplied RGBA, clamped outside [first, last]) is evaluated here per device pixel in
// the shading space. Left out: the raster fallback and the canvas transform approximations (the evaluation is exact
// under any affine map), the transfer-map fallback.
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering.Paint
{
    /// <summary>The colour stops of a canvas gradient with their parsed colours.</summary>
    internal sealed class GradientStops
    {
        public readonly double[] Offsets;
        public readonly byte[] R, G, B, A;

        public GradientStops(IList<ColorStop> stops, bool reversed)
        {
            int n = stops.Count;
            Offsets = new double[n];
            R = new byte[n];
            G = new byte[n];
            B = new byte[n];
            A = new byte[n];
            for (int i = 0; i < n; i++)
            {
                ColorStop s = stops[reversed ? n - 1 - i : i];
                Offsets[i] = reversed ? 1 - s.Offset : s.Offset;
                ParseColor(s.Color, out R[i], out G[i], out B[i], out A[i]);
            }
        }

        public static void ParseColor(string color, out byte r, out byte g, out byte b, out byte a)
        {
            r = g = b = a = 0;
            if (color == null || color.Length != 7 || color[0] != '#')
            {
                // "transparent" (or anything unknown): transparent black.
                return;
            }
            r = byte.Parse(color.Substring(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            g = byte.Parse(color.Substring(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            b = byte.Parse(color.Substring(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            a = 255;
        }

        /// <summary>The gradient colour at <paramref name="t"/> (clamped to the first and last stop).</summary>
        public void Evaluate(double t, out int r, out int g, out int b, out int a)
        {
            int n = Offsets.Length;
            if (n == 0)
            {
                r = g = b = a = 0;
                return;
            }
            if (!(t >= Offsets[0]))
            {
                r = R[0]; g = G[0]; b = B[0]; a = A[0];
                return;
            }
            if (t >= Offsets[n - 1])
            {
                r = R[n - 1]; g = G[n - 1]; b = B[n - 1]; a = A[n - 1];
                return;
            }
            // Largest i with Offsets[i] <= t; Offsets[i + 1] > t.
            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (Offsets[mid] <= t) lo = mid; else hi = mid;
            }
            int i0 = lo;
            double f = (t - Offsets[i0]) / (Offsets[i0 + 1] - Offsets[i0]);
            r = (int)Math.Round(R[i0] + (R[i0 + 1] - R[i0]) * f);
            g = (int)Math.Round(G[i0] + (G[i0 + 1] - G[i0]) * f);
            b = (int)Math.Round(B[i0] + (B[i0 + 1] - B[i0]) * f);
            a = (int)Math.Round(A[i0] + (A[i0 + 1] - A[i0]) * f);
        }
    }

    /// <summary>Paints axial and radial shadings into a BGRA buffer.</summary>
    internal static class GradientRaster
    {
        /// <summary>pdf.js <c>areConic</c>.</summary>
        public static bool AreConic(RadialAxialShadingIR ir)
        {
            if (ir.Type != "radial")
            {
                return false;
            }
            double dist = Hypot(ir.P0[0] - ir.P1[0], ir.P0[1] - ir.P1[1]);
            double r0 = ir.R0.Value, r1 = ir.R1.Value;
            return dist + r1 > r0 && dist + r0 > r1;
        }

        private static double Hypot(double x, double y)
        {
            return Math.Sqrt(x * x + y * y);
        }

        /// <summary>
        /// Fills <paramref name="buf"/> (BGRA rows of <paramref name="pitch"/> bytes) for the device pixels of
        /// <paramref name="region"/>; <paramref name="deviceToShading"/> maps device pixels to the shading space.
        /// </summary>
        public static void Fill(RadialAxialShadingIR ir, double[] deviceToShading, FxRect region, byte[] buf, int pitch,
            bool antiAlias)
        {
            bool radial = ir.Type == "radial";
            var stops = new GradientStops(ir.ColorStops, false);
            GradientStops reversed = radial && AreConic(ir) ? new GradientStops(ir.ColorStops, true) : null;
            BoxClip clip = ir.Bbox != null ? new BoxClip(deviceToShading, ir.Bbox, antiAlias) : null;

            double x0 = ir.P0[0], y0 = ir.P0[1], x1 = ir.P1[0], y1 = ir.P1[1];
            double r0 = radial ? ir.R0.Value : 0, r1 = radial ? ir.R1.Value : 0;
            double cdx = x1 - x0, cdy = y1 - y0, dr = r1 - r0;
            double axialLen2 = cdx * cdx + cdy * cdy;
            // A degenerate gradient (same start and end) paints nothing.
            if (radial ? (cdx == 0 && cdy == 0 && r0 == r1) : axialLen2 == 0)
            {
                return;
            }
            double radialA = cdx * cdx + cdy * cdy - dr * dr;

            for (int py = region.Top; py < region.Bottom; py++)
            {
                int rowOffset = (py - region.Top) * pitch;
                for (int px = region.Left; px < region.Right; px++)
                {
                    double cover = clip != null ? clip.Coverage(px, py) : 1;
                    if (cover <= 0)
                    {
                        continue;
                    }
                    double sx, sy;
                    PaintMath.Apply(deviceToShading, px + 0.5, py + 0.5, out sx, out sy);
                    int dR = 0, dG = 0, dB = 0, dA = 0;
                    double t;
                    if (!radial)
                    {
                        t = ((sx - x0) * cdx + (sy - y0) * cdy) / axialLen2;
                        stops.Evaluate(t, out dR, out dG, out dB, out dA);
                    }
                    else
                    {
                        if (reversed != null && RadialT(sx, sy, x1, y1, r1, -cdx, -cdy, -dr, radialA, out t))
                        {
                            reversed.Evaluate(t, out dR, out dG, out dB, out dA);
                        }
                        if (RadialT(sx, sy, x0, y0, r0, cdx, cdy, dr, radialA, out t))
                        {
                            int nr, ng, nb, na;
                            stops.Evaluate(t, out nr, out ng, out nb, out na);
                            PaintMath.Over(nr, ng, nb, na, ref dR, ref dG, ref dB, ref dA);
                        }
                    }
                    if (dA == 0)
                    {
                        continue;
                    }
                    if (cover < 1)
                    {
                        dA = (int)Math.Round(dA * cover);
                    }
                    int o = rowOffset + (px - region.Left) * 4;
                    buf[o] = (byte)dB;
                    buf[o + 1] = (byte)dG;
                    buf[o + 2] = (byte)dR;
                    buf[o + 3] = (byte)dA;
                }
            }
        }

        /// <summary>
        /// The canvas radial gradient rule: the largest t for which the circle (c0 + t d, r0 + t dr) passes through the
        /// point and has a non-negative radius.
        /// </summary>
        public static bool RadialT(double px, double py, double cx, double cy, double r0, double cdx, double cdy, double dr,
            double a, out double t)
        {
            t = 0;
            double dx = px - cx, dy = py - cy;
            double b = dx * cdx + dy * cdy + r0 * dr;
            double c = dx * dx + dy * dy - r0 * r0;
            if (a == 0)
            {
                if (b == 0)
                {
                    return false;
                }
                double w = c / (2 * b);
                if (r0 + w * dr < 0)
                {
                    return false;
                }
                t = w;
                return true;
            }
            double disc = b * b - a * c;
            if (disc < 0)
            {
                return false;
            }
            double sq = Math.Sqrt(disc);
            double w1 = (b + sq) / a, w2 = (b - sq) / a;
            if (w1 < w2)
            {
                double tmp = w1;
                w1 = w2;
                w2 = tmp;
            }
            if (r0 + w1 * dr >= 0)
            {
                t = w1;
                return true;
            }
            if (r0 + w2 * dr >= 0)
            {
                t = w2;
                return true;
            }
            return false;
        }
    }
}
