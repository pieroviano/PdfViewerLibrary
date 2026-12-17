// Ported from pdf.js src/shared/util.js (Util.transform, applyTransform, normalizeRect, pointBoundingBox,
// rectBoundingBox, bezierBoundingBox, BBOX_INIT, FONT_IDENTITY_MATRIX) and src/core/core_utils.js (isNumberArray,
// lookupMatrix, IDENTITY_MATRIX) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Float32Array matrices and bounding boxes are float[]; the results are computed in double precision and rounded to
// float on the store, as the typed array does. Plain JavaScript arrays are double[].
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal static class EvalUtil
    {
        public static readonly double[] IdentityMatrix = { 1, 0, 0, 1, 0, 0 };
        public static readonly double[] FontIdentityMatrix = { 0.001, 0, 0, 0.001, 0, 0 };

        public static double[] NewBBoxInit()
        {
            return new[] { double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity };
        }

        public static float[] NewF32BBoxInit()
        {
            return new[] { float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, float.NegativeInfinity };
        }

        public static double[] Transform(double[] m1, double[] m2)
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

        // Concatenation into a Float32Array result, which can also be one of the inputs.
        public static void Transform(float[] m1, float[] m2, float[] result)
        {
            double a = (double)m1[0] * m2[0] + (double)m1[2] * m2[1];
            double b = (double)m1[1] * m2[0] + (double)m1[3] * m2[1];
            double c = (double)m1[0] * m2[2] + (double)m1[2] * m2[3];
            double d = (double)m1[1] * m2[2] + (double)m1[3] * m2[3];
            double e = (double)m1[0] * m2[4] + (double)m1[2] * m2[5] + m1[4];
            double f = (double)m1[1] * m2[4] + (double)m1[3] * m2[5] + m1[5];
            result[0] = (float)a;
            result[1] = (float)b;
            result[2] = (float)c;
            result[3] = (float)d;
            result[4] = (float)e;
            result[5] = (float)f;
        }

        // ctm (a plain array) times a Float32Array, stored in a Float32Array.
        public static void Transform(double[] m1, float[] m2, float[] result)
        {
            double a = m1[0] * m2[0] + m1[2] * m2[1];
            double b = m1[1] * m2[0] + m1[3] * m2[1];
            double c = m1[0] * m2[2] + m1[2] * m2[3];
            double d = m1[1] * m2[2] + m1[3] * m2[3];
            double e = m1[0] * m2[4] + m1[2] * m2[5] + m1[4];
            double f = m1[1] * m2[4] + m1[3] * m2[5] + m1[5];
            result[0] = (float)a;
            result[1] = (float)b;
            result[2] = (float)c;
            result[3] = (float)d;
            result[4] = (float)e;
            result[5] = (float)f;
        }

        public static double[] NormalizeRect(double[] rect)
        {
            double[] r = (double[])rect.Clone();
            if (rect[0] > rect[2])
            {
                r[0] = rect[2];
                r[2] = rect[0];
            }
            if (rect[1] > rect[3])
            {
                r[1] = rect[3];
                r[3] = rect[1];
            }
            return r;
        }

        public static void PointBoundingBox(double x, double y, float[] minMax)
        {
            minMax[0] = (float)JsMath.Min(minMax[0], x);
            minMax[1] = (float)JsMath.Min(minMax[1], y);
            minMax[2] = (float)JsMath.Max(minMax[2], x);
            minMax[3] = (float)JsMath.Max(minMax[3], y);
        }

        public static void RectBoundingBox(double x0, double y0, double x1, double y1, float[] minMax)
        {
            minMax[0] = (float)JsMath.Min(JsMath.Min(minMax[0], x0), x1);
            minMax[1] = (float)JsMath.Min(JsMath.Min(minMax[1], y0), y1);
            minMax[2] = (float)JsMath.Max(JsMath.Max(minMax[2], x0), x1);
            minMax[3] = (float)JsMath.Max(JsMath.Max(minMax[3], y0), y1);
        }

        public static void RectBoundingBox(double x0, double y0, double x1, double y1, double[] minMax)
        {
            minMax[0] = JsMath.Min(JsMath.Min(minMax[0], x0), x1);
            minMax[1] = JsMath.Min(JsMath.Min(minMax[1], y0), y1);
            minMax[2] = JsMath.Max(JsMath.Max(minMax[2], x0), x1);
            minMax[3] = JsMath.Max(JsMath.Max(minMax[3], y0), y1);
        }

        private static void ExtremumOnCurve(double x0, double x1, double x2, double x3, double y0, double y1, double y2,
            double y3, double t, float[] minMax)
        {
            if (t <= 0 || t >= 1)
            {
                return;
            }
            double mt = 1 - t;
            double tt = t * t;
            double ttt = tt * t;
            double x = mt * (mt * (mt * x0 + 3 * t * x1) + 3 * tt * x2) + ttt * x3;
            double y = mt * (mt * (mt * y0 + 3 * t * y1) + 3 * tt * y2) + ttt * y3;
            minMax[0] = (float)JsMath.Min(minMax[0], x);
            minMax[1] = (float)JsMath.Min(minMax[1], y);
            minMax[2] = (float)JsMath.Max(minMax[2], x);
            minMax[3] = (float)JsMath.Max(minMax[3], y);
        }

        private static void Extremum(double x0, double x1, double x2, double x3, double y0, double y1, double y2, double y3,
            double a, double b, double c, float[] minMax)
        {
            if (Math.Abs(a) < 1e-12)
            {
                if (Math.Abs(b) >= 1e-12)
                {
                    ExtremumOnCurve(x0, x1, x2, x3, y0, y1, y2, y3, -c / b, minMax);
                }
                return;
            }

            double delta = b * b - 4 * c * a;
            if (delta < 0)
            {
                return;
            }
            double sqrtDelta = Math.Sqrt(delta);
            double a2 = 2 * a;
            ExtremumOnCurve(x0, x1, x2, x3, y0, y1, y2, y3, (-b + sqrtDelta) / a2, minMax);
            ExtremumOnCurve(x0, x1, x2, x3, y0, y1, y2, y3, (-b - sqrtDelta) / a2, minMax);
        }

        public static void BezierBoundingBox(double x0, double y0, double x1, double y1, double x2, double y2, double x3,
            double y3, float[] minMax)
        {
            minMax[0] = (float)JsMath.Min(JsMath.Min(minMax[0], x0), x3);
            minMax[1] = (float)JsMath.Min(JsMath.Min(minMax[1], y0), y3);
            minMax[2] = (float)JsMath.Max(JsMath.Max(minMax[2], x0), x3);
            minMax[3] = (float)JsMath.Max(JsMath.Max(minMax[3], y0), y3);

            Extremum(x0, x1, x2, x3, y0, y1, y2, y3, 3 * (-x0 + 3 * (x1 - x2) + x3), 6 * (x0 - 2 * x1 + x2),
                3 * (x1 - x0), minMax);
            Extremum(x0, x1, x2, x3, y0, y1, y2, y3, 3 * (-y0 + 3 * (y1 - y2) + y3), 6 * (y0 - 2 * y1 + y2),
                3 * (y1 - y0), minMax);
        }

        /// <summary>pdf.js lookupMatrix: the 6 numbers of the array, else the fallback.</summary>
        public static double[] LookupMatrix(object arr, double[] fallback)
        {
            if (!DocumentUtils.IsNumberArray(arr, 6))
            {
                return fallback;
            }
            var list = (List<object>)arr;
            var m = new double[6];
            for (int i = 0; i < 6; i++)
            {
                m[i] = PdfNumber.ToDouble(list[i]);
            }
            return m;
        }

        /// <summary>pdf.js isNumberArray(arr, null): every entry is a number.</summary>
        public static bool IsNumberArray(IList<object> arr)
        {
            if (arr == null)
            {
                return false;
            }
            for (int i = 0; i < arr.Count; i++)
            {
                if (!PdfNumber.IsNumber(arr[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public static double[] ToDoubles(IList<object> arr)
        {
            var result = new double[arr.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = PdfNumber.ToDouble(arr[i]);
            }
            return result;
        }

        public static float[] ToFloats(IList<object> arr)
        {
            var result = new float[arr.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = (float)PdfNumber.ToDouble(arr[i]);
            }
            return result;
        }

        public static object[] ToBoxedDoubles(double[] values)
        {
            var result = new object[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                result[i] = values[i];
            }
            return result;
        }

        public static bool ArrayEquals(double[] a, double[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
