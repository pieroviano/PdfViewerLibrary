// Port of: agg_clip_liang_barsky.h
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
    /// <summary>
    /// Liang-Barsky clipping (agg_clip_liang_barsky.h). PDFium instantiates the template
    /// for int coordinates only (the rasterizer works in 24.8 fixed point), so only that
    /// instantiation is ported.
    /// </summary>
    public static class ClipLiangBarsky
    {
        public static uint ClippingFlags(int x, int y, RectInt clipBox)
        {
            return (x > clipBox.X2 ? 1u : 0u) |
                   ((y > clipBox.Y2 ? 1u : 0u) << 1) |
                   ((x < clipBox.X1 ? 1u : 0u) << 2) |
                   ((y < clipBox.Y1 ? 1u : 0u) << 3);
        }

        /// <summary>
        /// Clips the segment (x1,y1)-(x2,y2) to <paramref name="clipBox"/>; writes up to
        /// four points to x/y and returns their count. A non-finite delta returns 0.
        /// </summary>
        public static uint Clip(int x1, int y1, int x2, int y2, RectInt clipBox, int[] x, int[] y)
        {
            const float nearzero = 1e-30f;

            float deltax = (float)x2 - (float)x1;
            if (float.IsNaN(deltax) || float.IsInfinity(deltax))
            {
                return 0;
            }
            float deltay = (float)y2 - (float)y1;
            if (float.IsNaN(deltay) || float.IsInfinity(deltay))
            {
                return 0;
            }

            int o = 0;
            uint np = 0;
            if (deltax == 0)
            {
                deltax = (x1 > clipBox.X1) ? -nearzero : nearzero;
            }
            float xin, xout;
            if (deltax > 0)
            {
                xin = clipBox.X1;
                xout = clipBox.X2;
            }
            else
            {
                xin = clipBox.X2;
                xout = clipBox.X1;
            }
            float tinx = (xin - x1) / deltax;
            if (deltay == 0)
            {
                deltay = (y1 > clipBox.Y1) ? -nearzero : nearzero;
            }
            float yin, yout;
            if (deltay > 0)
            {
                yin = clipBox.Y1;
                yout = clipBox.Y2;
            }
            else
            {
                yin = clipBox.Y2;
                yout = clipBox.Y1;
            }
            float tiny = (yin - y1) / deltay;
            float tin1, tin2;
            if (tinx < tiny)
            {
                tin1 = tinx;
                tin2 = tiny;
            }
            else
            {
                tin1 = tiny;
                tin2 = tinx;
            }
            if (tin1 <= 1.0f)
            {
                if (0 < tin1)
                {
                    x[o] = AggBasics.SaturatedCastInt(xin);
                    y[o++] = AggBasics.SaturatedCastInt(yin);
                    ++np;
                }
                if (tin2 <= 1.0f)
                {
                    float toutx = (xout - x1) / deltax;
                    float touty = (yout - y1) / deltay;
                    float tout1 = (toutx < touty) ? toutx : touty;
                    if (tin2 > 0 || tout1 > 0)
                    {
                        if (tin2 <= tout1)
                        {
                            if (tin2 > 0)
                            {
                                if (tinx > tiny)
                                {
                                    x[o] = AggBasics.SaturatedCastInt(xin);
                                    y[o++] = AggBasics.SaturatedCastInt(y1 + (deltay * tinx));
                                }
                                else
                                {
                                    x[o] = AggBasics.SaturatedCastInt(x1 + (deltax * tiny));
                                    y[o++] = AggBasics.SaturatedCastInt(yin);
                                }
                                ++np;
                            }
                            if (tout1 < 1.0f)
                            {
                                if (toutx < touty)
                                {
                                    x[o] = AggBasics.SaturatedCastInt(xout);
                                    y[o++] = AggBasics.SaturatedCastInt(y1 + (deltay * toutx));
                                }
                                else
                                {
                                    x[o] = AggBasics.SaturatedCastInt(x1 + (deltax * touty));
                                    y[o++] = AggBasics.SaturatedCastInt(yout);
                                }
                            }
                            else
                            {
                                x[o] = x2;
                                y[o++] = y2;
                            }
                            ++np;
                        }
                        else
                        {
                            if (tinx > tiny)
                            {
                                x[o] = AggBasics.SaturatedCastInt(xin);
                                y[o++] = AggBasics.SaturatedCastInt(yout);
                            }
                            else
                            {
                                x[o] = AggBasics.SaturatedCastInt(xout);
                                y[o++] = AggBasics.SaturatedCastInt(yin);
                            }
                            ++np;
                        }
                    }
                }
            }
            return np;
        }
    }
}
