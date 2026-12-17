// Port of: agg_math_stroke.h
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
    public enum LineCap
    {
        Butt,
        Square,
        Round
    }

    public enum LineJoin
    {
        Miter = 0,
        MiterRevert = 1,
        MiterRound = 4,
        Round = 2,
        Bevel = 3
    }

    public enum InnerJoin
    {
        Bevel,
        Miter,
        Jag,
        Round
    }

    /// <summary>Stroke geometry: joins, caps and arcs (agg_math_stroke.h).</summary>
    public static class StrokeMath
    {
        public const float StrokeTheta = 1.0f / 1000.0f;

        public static void CalcArc(PodDeque<PointType> outVertices,
                                   float x, float y,
                                   float dx1, float dy1,
                                   float dx2, float dy2,
                                   float width,
                                   float approximationScale)
        {
            float a1 = (float)Math.Atan2(dy1, dx1);
            float a2 = (float)Math.Atan2(dy2, dx2);
            float da = a1 - a2;
            bool ccw = da > 0 && da < AggBasics.Pi;
            if (width < 0)
            {
                width = -width;
            }
            da = (float)Math.Acos(width / (width + ((1.0f / 8) / approximationScale))) * 2;
            outVertices.Add(new PointType(x + dx1, y + dy1));
            if (da > 0)
            {
                if (!ccw)
                {
                    if (a1 > a2)
                    {
                        a2 += 2 * AggBasics.Pi;
                    }
                    a2 -= da / 4;
                    a1 += da;
                    while (a1 < a2)
                    {
                        outVertices.Add(new PointType(x + (width * (float)Math.Cos(a1)),
                                                      y + (width * (float)Math.Sin(a1))));
                        a1 += da;
                    }
                }
                else
                {
                    if (a1 < a2)
                    {
                        a2 -= 2 * AggBasics.Pi;
                    }
                    a2 += da / 4;
                    a1 -= da;
                    while (a1 > a2)
                    {
                        outVertices.Add(new PointType(x + (width * (float)Math.Cos(a1)),
                                                      y + (width * (float)Math.Sin(a1))));
                        a1 -= da;
                    }
                }
            }
            outVertices.Add(new PointType(x + dx2, y + dy2));
        }

        public static void CalcMiter(PodDeque<PointType> outVertices,
                                     VertexDist v0, VertexDist v1, VertexDist v2,
                                     float dx1, float dy1, float dx2, float dy2,
                                     float width,
                                     LineJoin lineJoin,
                                     float miterLimit,
                                     float approximationScale)
        {
            float xi = v1.X;
            float yi = v1.Y;
            bool miterLimitExceeded = true;
            if (AggMath.CalcIntersection(v0.X + dx1, v0.Y - dy1,
                                         v1.X + dx1, v1.Y - dy1,
                                         v1.X + dx2, v1.Y - dy2,
                                         v2.X + dx2, v2.Y - dy2,
                                         out xi, out yi))
            {
                float d1 = AggMath.CalcDistance(v1.X, v1.Y, xi, yi);
                float lim = width * miterLimit;
                if (d1 <= lim)
                {
                    outVertices.Add(new PointType(xi, yi));
                    miterLimitExceeded = false;
                }
            }
            else
            {
                float x2 = v1.X + dx1;
                float y2 = v1.Y - dy1;
                if ((((x2 - v0.X) * dy1) - ((v0.Y - y2) * dx1) < 0) !=
                    (((x2 - v2.X) * dy1) - ((v2.Y - y2) * dx1) < 0))
                {
                    outVertices.Add(new PointType(v1.X + dx1, v1.Y - dy1));
                    miterLimitExceeded = false;
                }
            }
            if (miterLimitExceeded)
            {
                switch (lineJoin)
                {
                    case LineJoin.MiterRevert:
                        outVertices.Add(new PointType(v1.X + dx1, v1.Y - dy1));
                        outVertices.Add(new PointType(v1.X + dx2, v1.Y - dy2));
                        break;
                    case LineJoin.MiterRound:
                        CalcArc(outVertices, v1.X, v1.Y, dx1, -dy1, dx2, -dy2, width, approximationScale);
                        break;
                    default:
                        outVertices.Add(new PointType(v1.X + dx1 + (dy1 * miterLimit),
                                                      v1.Y - dy1 + (dx1 * miterLimit)));
                        outVertices.Add(new PointType(v1.X + dx2 - (dy2 * miterLimit),
                                                      v1.Y - dy2 - (dx2 * miterLimit)));
                        break;
                }
            }
        }

        public static void CalcCap(PodDeque<PointType> outVertices,
                                   VertexDist v0, VertexDist v1,
                                   float len,
                                   LineCap lineCap,
                                   float width,
                                   float approximationScale)
        {
            outVertices.RemoveAll();
            float dx1 = (v1.Y - v0.Y) / len;
            float dy1 = (v1.X - v0.X) / len;
            float dx2 = 0;
            float dy2 = 0;
            dx1 = dx1 * width;
            dy1 = dy1 * width;
            if (lineCap != LineCap.Round)
            {
                if (lineCap == LineCap.Square)
                {
                    dx2 = dy1;
                    dy2 = dx1;
                }
                outVertices.Add(new PointType(v0.X - dx1 - dx2, v0.Y + dy1 - dy2));
                outVertices.Add(new PointType(v0.X + dx1 - dx2, v0.Y - dy1 - dy2));
            }
            else
            {
                float a1 = (float)Math.Atan2(dy1, -dx1);
                float a2 = a1 + AggBasics.Pi;
                float da = (float)Math.Acos(width / (width + ((1.0f / 8) / approximationScale))) * 2;
                if (da < StrokeTheta)
                {
                    da = StrokeTheta;
                }
                outVertices.Add(new PointType(v0.X - dx1, v0.Y + dy1));
                a1 += da;
                a2 -= da / 4;
                while (a1 < a2)
                {
                    outVertices.Add(new PointType(v0.X + (width * (float)Math.Cos(a1)),
                                                  v0.Y + (width * (float)Math.Sin(a1))));
                    a1 += da;
                }
                outVertices.Add(new PointType(v0.X + dx1, v0.Y - dy1));
            }
        }

        public static void CalcJoin(PodDeque<PointType> outVertices,
                                    VertexDist v0, VertexDist v1, VertexDist v2,
                                    float len1, float len2,
                                    float width,
                                    LineJoin lineJoin,
                                    InnerJoin innerJoin,
                                    float miterLimit,
                                    float innerMiterLimit,
                                    float approximationScale)
        {
            float dx1, dy1, dx2, dy2;
            dx1 = width * (v1.Y - v0.Y) / len1;
            dy1 = width * (v1.X - v0.X) / len1;
            dx2 = width * (v2.Y - v1.Y) / len2;
            dy2 = width * (v2.X - v1.X) / len2;
            outVertices.RemoveAll();
            if (AggMath.CalcPointLocation(v0.X, v0.Y, v1.X, v1.Y, v2.X, v2.Y) > 0)
            {
                switch (innerJoin)
                {
                    default:
                        outVertices.Add(new PointType(v1.X + dx1, v1.Y - dy1));
                        outVertices.Add(new PointType(v1.X + dx2, v1.Y - dy2));
                        break;
                    case InnerJoin.Miter:
                        CalcMiter(outVertices, v0, v1, v2, dx1, dy1, dx2, dy2,
                                  width, LineJoin.MiterRevert, innerMiterLimit, 1.0f);
                        break;
                    case InnerJoin.Jag:
                    case InnerJoin.Round:
                        {
                            float d = (dx1 - dx2) * (dx1 - dx2) + (dy1 - dy2) * (dy1 - dy2);
                            if (d < len1 * len1 && d < len2 * len2)
                            {
                                CalcMiter(outVertices, v0, v1, v2, dx1, dy1, dx2, dy2,
                                          width, LineJoin.MiterRevert, innerMiterLimit, 1.0f);
                            }
                            else
                            {
                                if (innerJoin == InnerJoin.Jag)
                                {
                                    outVertices.Add(new PointType(v1.X + dx1, v1.Y - dy1));
                                    outVertices.Add(new PointType(v1.X, v1.Y));
                                    outVertices.Add(new PointType(v1.X + dx2, v1.Y - dy2));
                                }
                                else
                                {
                                    outVertices.Add(new PointType(v1.X + dx1, v1.Y - dy1));
                                    outVertices.Add(new PointType(v1.X, v1.Y));
                                    CalcArc(outVertices, v1.X, v1.Y, dx2, -dy2, dx1, -dy1,
                                            width, approximationScale);
                                    outVertices.Add(new PointType(v1.X, v1.Y));
                                    outVertices.Add(new PointType(v1.X + dx2, v1.Y - dy2));
                                }
                            }
                        }
                        break;
                }
            }
            else
            {
                switch (lineJoin)
                {
                    case LineJoin.Miter:
                    case LineJoin.MiterRevert:
                    case LineJoin.MiterRound:
                        CalcMiter(outVertices, v0, v1, v2, dx1, dy1, dx2, dy2,
                                  width, lineJoin, miterLimit, approximationScale);
                        break;
                    case LineJoin.Round:
                        CalcArc(outVertices, v1.X, v1.Y, dx1, -dy1, dx2, -dy2, width, approximationScale);
                        break;
                    default:
                        outVertices.Add(new PointType(v1.X + dx1, v1.Y - dy1));
                        outVertices.Add(new PointType(v1.X + dx2, v1.Y - dy2));
                        break;
                }
            }
        }
    }
}
