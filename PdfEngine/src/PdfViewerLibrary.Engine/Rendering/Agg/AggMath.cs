// Port of: agg_math.h
// Project: PdfViewerLibrary.Engine (C# port of the AGG 2.3 rasterizer as vendored by PDFium).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2,
//   third_party/agg23 (AGG 2.3 with PDFium's patches) and core/fxge/agg.
// License: Anti-Grain Geometry permission notice (below) for the AGG parts; PDFium parts:
//   Copyright The PDFium Authors, BSD-3-Clause.
//
// Anti-Grain Geometry - Version 2.3
// Copyright (C) 2002-2005 Maxim Shemanarev (http://www.antigrain.com)
//
// Permission to copy, use, modify, sell and distribute this software
// is granted provided this copyright notice appears in all copies.
// This software is provided "as is" without express or implied
// warranty, and with no claim as to its suitability for any purpose.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    /// <summary>Geometry helpers (agg_math.h, float variants as in PDFium).</summary>
    public static class AggMath
    {
        public const float IntersectionEpsilon = 1.0e-30f;

        public static float CalcPointLocation(float x1, float y1, float x2, float y2, float x, float y)
        {
            return ((x - x2) * (y2 - y1)) - ((y - y2) * (x2 - x1));
        }

        /// <summary>FXSYS_sqrt2: sqrtf(a * a + b * b).</summary>
        public static float Sqrt2(float a, float b)
        {
            return (float)Math.Sqrt(a * a + b * b);
        }

        public static float CalcDistance(float x1, float y1, float x2, float y2)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            return Sqrt2(dx, dy);
        }

        public static float CalcLinePointDistance(float x1, float y1, float x2, float y2, float x, float y)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;
            float d = Sqrt2(dx, dy);
            if (d < IntersectionEpsilon)
            {
                return CalcDistance(x1, y1, x, y);
            }
            return ((x - x2) * dy / d) - ((y - y2) * dx / d);
        }

        public static bool CalcIntersection(float ax, float ay, float bx, float by,
                                            float cx, float cy, float dx, float dy,
                                            out float x, out float y)
        {
            float num = ((ay - cy) * (dx - cx)) - ((ax - cx) * (dy - cy));
            float den = ((bx - ax) * (dy - cy)) - ((by - ay) * (dx - cx));
            if (Math.Abs(den) < IntersectionEpsilon)
            {
                x = 0;
                y = 0;
                return false;
            }
            x = ax + ((bx - ax) * num / den);
            y = ay + ((by - ay) * num / den);
            return true;
        }
    }
}
