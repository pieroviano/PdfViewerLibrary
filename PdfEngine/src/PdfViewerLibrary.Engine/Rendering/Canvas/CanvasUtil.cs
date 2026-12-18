// Helpers of the page renderer: matrices (pdf.js Util.transform and friends, src/shared/util.js), number and colour
// argument conversion, and the canvas blend mode names. PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77,
// Apache-2.0, Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    internal static class CanvasUtil
    {
        public static readonly double[] Identity = { 1, 0, 0, 1, 0, 0 };

        /// <summary>pdf.js Util.transform(m1, m2): the matrix that applies m2 first, then m1.</summary>
        public static double[] Mul(double[] m1, double[] m2)
        {
            return new[]
            {
                m1[0] * m2[0] + m1[2] * m2[1],
                m1[1] * m2[0] + m1[3] * m2[1],
                m1[0] * m2[2] + m1[2] * m2[3],
                m1[1] * m2[2] + m1[3] * m2[3],
                m1[0] * m2[4] + m1[2] * m2[5] + m1[4],
                m1[1] * m2[4] + m1[3] * m2[5] + m1[5],
            };
        }

        /// <summary>pdf.js Util.inverseTransform; null when singular.</summary>
        public static double[] Invert(double[] m)
        {
            double d = m[0] * m[3] - m[1] * m[2];
            if (d == 0 || double.IsNaN(d) || double.IsInfinity(d)) return null;
            return new[]
            {
                m[3] / d, -m[1] / d, -m[2] / d, m[0] / d,
                (m[2] * m[5] - m[4] * m[3]) / d,
                (m[4] * m[1] - m[5] * m[0]) / d,
            };
        }

        public static CfxMatrix ToCfx(double[] m)
        {
            return new CfxMatrix((float)m[0], (float)m[1], (float)m[2], (float)m[3], (float)m[4], (float)m[5]);
        }

        public static double Num(object o)
        {
            if (o == null) return 0;
            if (o is double) return (double)o;
            if (o is int) return (int)o;
            if (o is float) return (float)o;
            if (o is long) return (long)o;
            if (o is byte) return (byte)o;
            if (o is short) return (short)o;
            if (o is uint) return (uint)o;
            try
            {
                return Convert.ToDouble(o, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static double Arg(object[] args, int i)
        {
            return args != null && i < args.Length ? Num(args[i]) : 0;
        }

        /// <summary>Converts a number array (object[], double[], float[], int[], byte[], IList) to double[]; null stays null.</summary>
        public static double[] ToDoubles(object o)
        {
            if (o == null) return null;
            double[] d = o as double[];
            if (d != null) return d;
            var result = new List<double>();
            IEnumerable e = o as IEnumerable;
            if (e == null || o is string) return null;
            foreach (object x in e) result.Add(Num(x));
            return result.ToArray();
        }

        public static double[] ToMatrix(object o)
        {
            double[] d = ToDoubles(o);
            return d != null && d.Length >= 6 ? d : null;
        }

        public static uint ArgbEncode(int a, int r, int g, int b)
        {
            return ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
        }

        public static int ToByte(double v)
        {
            if (!(v > 0)) return 0;
            return v >= 255 ? 255 : (int)Math.Round(v, MidpointRounding.AwayFromZero);
        }

        public static uint WithAlpha(uint argb, double alpha)
        {
            int a = ToByte(alpha * 255) * (int)(argb >> 24) / 255;
            return (argb & 0x00FFFFFFu) | ((uint)a << 24);
        }

        /// <summary>
        /// A colour argument: a "#rrggbb" string (pdf.js <c>Util.makeHexColor</c>), "transparent", or 3 numbers 0..255.
        /// The result is 0xAARRGGBB.
        /// </summary>
        public static uint ParseColor(object o)
        {
            string s = o as string;
            if (s != null)
            {
                if (s.Length == 7 && s[0] == '#')
                {
                    uint v;
                    if (uint.TryParse(s.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v))
                    {
                        return 0xFF000000u | v;
                    }
                }
                if (s.Length == 4 && s[0] == '#')
                {
                    uint v;
                    if (uint.TryParse(s.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v))
                    {
                        int r = (int)(v >> 8) & 0xF, g = (int)(v >> 4) & 0xF, b = (int)v & 0xF;
                        return ArgbEncode(255, r * 17, g * 17, b * 17);
                    }
                }
                return s == "transparent" ? 0u : 0xFF000000u;
            }
            double[] c = ToDoubles(o);
            if (c != null && c.Length >= 3) return ArgbEncode(255, ToByte(c[0]), ToByte(c[1]), ToByte(c[2]));
            if (c != null && c.Length == 1) return ArgbEncode(255, ToByte(c[0]), ToByte(c[0]), ToByte(c[0]));
            return 0xFF000000u;
        }

        /// <summary>The canvas globalCompositeOperation names pdf.js uses for the PDF blend modes.</summary>
        public static BlendMode ParseBlendMode(object o)
        {
            switch (o as string)
            {
                case "multiply": return BlendMode.Multiply;
                case "screen": return BlendMode.Screen;
                case "overlay": return BlendMode.Overlay;
                case "darken": return BlendMode.Darken;
                case "lighten": return BlendMode.Lighten;
                case "color-dodge": return BlendMode.ColorDodge;
                case "color-burn": return BlendMode.ColorBurn;
                case "hard-light": return BlendMode.HardLight;
                case "soft-light": return BlendMode.SoftLight;
                case "difference": return BlendMode.Difference;
                case "exclusion": return BlendMode.Exclusion;
                case "hue": return BlendMode.Hue;
                case "saturation": return BlendMode.Saturation;
                case "color": return BlendMode.Color;
                case "luminosity": return BlendMode.Luminosity;
                default: return BlendMode.Normal;
            }
        }

        /// <summary>pdf.js Util.axialAlignedBoundingBox: the box of [x0 y0 x1 y1] transformed by m.</summary>
        public static double[] TransformBox(double[] r, double[] m)
        {
            double[] x = { r[0], r[2], r[0], r[2] };
            double[] y = { r[1], r[1], r[3], r[3] };
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int i = 0; i < 4; i++)
            {
                double tx = m[0] * x[i] + m[2] * y[i] + m[4];
                double ty = m[1] * x[i] + m[3] * y[i] + m[5];
                minX = Math.Min(minX, tx);
                maxX = Math.Max(maxX, tx);
                minY = Math.Min(minY, ty);
                maxY = Math.Max(maxY, ty);
            }
            return new[] { minX, minY, maxX, maxY };
        }
    }
}
