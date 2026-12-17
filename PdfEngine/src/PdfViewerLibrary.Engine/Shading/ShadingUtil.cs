// Ported from pdf.js src/shared/util.js (Util.makeHexColor, transform, applyTransform, axialAlignedBoundingBox,
// pointBoundingBox, BBOX_INIT), src/core/core_utils.js (lookupMatrix, lookupRect, isBooleanArray) and
// src/shared/math_clamp.js (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Shading
{
    internal static class ShadingUtil
    {
        public static readonly double[] IdentityMatrix = { 1, 0, 0, 1, 0, 0 };

        public static double[] NewBboxInit()
        {
            return new[] { double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity };
        }

        /// <summary>Float32Array store: the value rounded to single precision.</summary>
        public static double F32(double v)
        {
            return (float)v;
        }

        public static string MakeHexColor(int r, int g, int b)
        {
            return "#" + r.ToString("x2") + g.ToString("x2") + b.ToString("x2");
        }

        public static bool IsBooleanArray(object arr, int len)
        {
            var list = arr as List<object>;
            if (list == null || (len >= 0 && list.Count != len)) return false;
            foreach (object o in list)
            {
                if (!(o is bool)) return false;
            }
            return true;
        }

        /// <summary>The numbers of a list (NaN for other entries), or null when the value is not a list.</summary>
        public static double[] ToDoubles(object arr)
        {
            var list = arr as List<object>;
            if (list == null) return null;
            var result = new double[list.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = PdfNumber.IsNumber(list[i]) ? PdfNumber.ToDouble(list[i]) : double.NaN;
            }
            return result;
        }

        public static double[] LookupMatrix(object arr, double[] fallback)
        {
            return Document.DocumentUtils.IsNumberArray(arr, 6) ? ToDoubles(arr) : fallback;
        }

        public static double[] LookupRect(object arr, double[] fallback)
        {
            return Document.DocumentUtils.IsNumberArray(arr, 4) ? ToDoubles(arr) : fallback;
        }

        /// <summary>JS <c>value | 0</c> for a PDF value (non-numbers give 0).</summary>
        public static int ToInt32(object value)
        {
            if (!PdfNumber.IsNumber(value)) return 0;
            double d = PdfNumber.ToDouble(value);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = Math.Truncate(d);
            double m = d % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return unchecked((int)(uint)m);
        }

        public static double[] Transform(double[] m1, double[] m2)
        {
            double a = m1[0] * m2[0] + m1[2] * m2[1];
            double b = m1[1] * m2[0] + m1[3] * m2[1];
            double c = m1[0] * m2[2] + m1[2] * m2[3];
            double d = m1[1] * m2[2] + m1[3] * m2[3];
            double e = m1[0] * m2[4] + m1[2] * m2[5] + m1[4];
            double f = m1[1] * m2[4] + m1[3] * m2[5] + m1[5];
            return new[] { a, b, c, d, e, f };
        }

        /// <summary>Util.applyTransform on a Float32Array: the point at <c>p[pos]</c> is transformed in place.</summary>
        public static void ApplyTransform(float[] p, double[] m, int pos)
        {
            double p0 = p[pos];
            double p1 = p[pos + 1];
            p[pos] = (float)(p0 * m[0] + p1 * m[2] + m[4]);
            p[pos + 1] = (float)(p0 * m[1] + p1 * m[3] + m[5]);
        }

        public static void PointBoundingBox(double x, double y, double[] minMax)
        {
            minMax[0] = JsMath.Min(minMax[0], x);
            minMax[1] = JsMath.Min(minMax[1], y);
            minMax[2] = JsMath.Max(minMax[2], x);
            minMax[3] = JsMath.Max(minMax[3], y);
        }

        public static void AxialAlignedBoundingBox(double[] rect, double[] transform, double[] output)
        {
            double m0 = transform[0];
            double m1 = transform[1];
            double m2 = transform[2];
            double m3 = transform[3];
            double m4 = transform[4];
            double m5 = transform[5];
            double r0 = rect[0];
            double r1 = rect[1];
            double r2 = rect[2];
            double r3 = rect[3];

            double a0 = m0 * r0 + m4;
            double a2 = a0;
            double a1 = m0 * r2 + m4;
            double a3 = a1;
            double b0 = m3 * r1 + m5;
            double b2 = b0;
            double b1 = m3 * r3 + m5;
            double b3 = b1;

            if (m1 != 0 || m2 != 0)
            {
                // Non-scaling matrix: shouldn't be frequent.
                double m1r0 = m1 * r0;
                double m1r2 = m1 * r2;
                double m2r1 = m2 * r1;
                double m2r3 = m2 * r3;
                a0 += m2r1;
                a3 += m2r1;
                a1 += m2r3;
                a2 += m2r3;
                b0 += m1r0;
                b3 += m1r0;
                b1 += m1r2;
                b2 += m1r2;
            }

            output[0] = JsMath.Min(JsMath.Min(JsMath.Min(output[0], a0), a1), JsMath.Min(a2, a3));
            output[1] = JsMath.Min(JsMath.Min(JsMath.Min(output[1], b0), b1), JsMath.Min(b2, b3));
            output[2] = JsMath.Max(JsMath.Max(JsMath.Max(output[2], a0), a1), JsMath.Max(a2, a3));
            output[3] = JsMath.Max(JsMath.Max(JsMath.Max(output[3], b0), b1), JsMath.Max(b2, b3));
        }

        // Bound temporary buffers; DeviceN component counts come from the PDF.
        private const int MaxSampledColorComponents = 1 << 16;

        public static int GetColorConversionBatchSize(int count, int numComps)
        {
            return (int)JsMath.Clamp(Math.Floor(MaxSampledColorComponents / (double)numComps), 1, count);
        }
    }
}
