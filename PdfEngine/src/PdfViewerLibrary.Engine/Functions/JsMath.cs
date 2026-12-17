// Helpers reproducing JavaScript number semantics used by the pdf.js ports (Math.pow, Math.min/max, Math.round,
// typed-array clamping). pdf.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0 semantics.
using System;

namespace PdfViewerLibrary.Engine.Functions
{
    internal static class JsMath
    {
        /// <summary>JS <c>x ** y</c>: differs from Math.Pow for NaN exponents and +-1 raised to an infinity.</summary>
        public static double Pow(double x, double y)
        {
            if (double.IsNaN(y)) return double.NaN;
            if (double.IsInfinity(y) && (x == 1 || x == -1)) return double.NaN;
            return Math.Pow(x, y);
        }

        public static double Min(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            return Math.Min(a, b);
        }

        public static double Max(double a, double b)
        {
            if (double.IsNaN(a) || double.IsNaN(b)) return double.NaN;
            return Math.Max(a, b);
        }

        /// <summary>pdf.js <c>MathClamp</c>: <c>Math.min(Math.max(v, min), max)</c>.</summary>
        public static double Clamp(double v, double min, double max)
        {
            return Min(Max(v, min), max);
        }

        /// <summary>JS <c>Math.round</c> (halves round toward +infinity).</summary>
        public static double Round(double x)
        {
            if (double.IsNaN(x) || double.IsInfinity(x)) return x;
            return Math.Floor(x + 0.5);
        }

        /// <summary>Uint8ClampedArray store conversion: NaN gives 0, clamp to [0, 255], round half to even.</summary>
        public static byte ToUint8Clamped(double v)
        {
            if (!(v > 0)) return 0;
            if (v >= 255) return 255;
            double f = Math.Floor(v);
            double d = v - f;
            if (d < 0.5) return (byte)f;
            if (d > 0.5) return (byte)(f + 1);
            return (byte)(((int)f & 1) == 0 ? f : f + 1);
        }

        /// <summary>Uint32Array store conversion for a sample index (NaN and negatives give 0).</summary>
        public static int ToIndex(double v)
        {
            if (!(v > 0)) return 0;
            if (v >= int.MaxValue) return int.MaxValue;
            return (int)v;
        }
    }
}
