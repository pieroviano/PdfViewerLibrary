// Port of: core/fxge/agg/cfx_agg_devicedriver.cpp (HardClip, BuildAggPath, RasterizeStroke, GetAlternateOrWindingFillType)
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
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    public enum AggPathPointType
    {
        Line,
        Bezier,
        Move
    }

    /// <summary>The part of CFX_Path::Point used to build AGG paths.</summary>
    public struct AggPathPoint
    {
        public float X;
        public float Y;
        public AggPathPointType Type;
        public bool CloseFigure;

        public AggPathPoint(float x, float y, AggPathPointType type, bool closeFigure)
        {
            X = x;
            Y = y;
            Type = type;
            CloseFigure = closeFigure;
        }

        /// <summary>CFX_Path::Point::IsTypeAndOpen.</summary>
        public bool IsTypeAndOpen(AggPathPointType type)
        {
            return Type == type && !CloseFigure;
        }
    }

    /// <summary>The line cap of a stroke (CFX_GraphStateData::LineCap).</summary>
    public enum AggStrokeCap
    {
        Butt,
        Round,
        Square
    }

    /// <summary>The line join of a stroke (CFX_GraphStateData::LineJoin).</summary>
    public enum AggStrokeJoin
    {
        Miter,
        Round,
        Bevel
    }

    /// <summary>The stroke parameters of CFX_GraphStateData that RasterizeStroke reads.</summary>
    public class AggStrokeState
    {
        public AggStrokeCap LineCap = AggStrokeCap.Butt;
        public AggStrokeJoin LineJoin = AggStrokeJoin.Miter;
        public float LineWidth = 1.0f;
        public float MiterLimit = 10.0f;
        public float DashPhase;

        /// <summary>Dash lengths (on, off, ...); null or empty for a solid line.</summary>
        public float[] DashArray;
    }

    /// <summary>
    /// Self-contained helpers that PDFium's AGG device driver uses to feed the rasterizer:
    /// path conversion with hard clipping, and stroke rasterization with its dash guards.
    /// </summary>
    public static class AggPathHelpers
    {
        private const float MaxPos = 32000.0f;

        private static float Clamp(float v)
        {
            // std::clamp: NaN compares false and passes through.
            return v < -MaxPos ? -MaxPos : (MaxPos < v ? MaxPos : v);
        }

        /// <summary>HardClip: clamps a coordinate to +-32000.</summary>
        public static void HardClip(ref float x, ref float y)
        {
            x = Clamp(x);
            y = Clamp(y);
        }

        public static FillingRule GetAlternateOrWindingFillType(bool winding)
        {
            return winding ? FillingRule.NonZero : FillingRule.EvenOdd;
        }

        /// <summary>
        /// BuildAggPath: converts points (optionally transformed) to an AGG path. A lone
        /// zero-length line segment is widened by one unit so it stays visible, and
        /// Beziers are flattened with <see cref="Curve4"/>.
        /// </summary>
        public static PathStorage BuildAggPath(IList<AggPathPoint> points, AggMatrix object2Device)
        {
            PathStorage aggPath = new PathStorage();
            for (int i = 0; i < points.Count; ++i)
            {
                float px = points[i].X;
                float py = points[i].Y;
                if (object2Device != null)
                {
                    object2Device.Transform(px, py, out px, out py);
                }
                HardClip(ref px, ref py);
                AggPathPointType pointType = points[i].Type;
                if (pointType == AggPathPointType.Move)
                {
                    aggPath.MoveTo(px, py);
                }
                else if (pointType == AggPathPointType.Line)
                {
                    if (i > 0 && points[i - 1].IsTypeAndOpen(AggPathPointType.Move) &&
                        (i + 1 == points.Count || points[i + 1].IsTypeAndOpen(AggPathPointType.Move)) &&
                        points[i].X == points[i - 1].X && points[i].Y == points[i - 1].Y)
                    {
                        px += 1;
                    }
                    aggPath.LineTo(px, py);
                }
                else if (pointType == AggPathPointType.Bezier)
                {
                    if (i > 0 && i + 2 < points.Count)
                    {
                        float x0 = points[i - 1].X, y0 = points[i - 1].Y;
                        float x2 = points[i + 1].X, y2 = points[i + 1].Y;
                        float x3 = points[i + 2].X, y3 = points[i + 2].Y;
                        if (object2Device != null)
                        {
                            object2Device.Transform(x0, y0, out x0, out y0);
                            object2Device.Transform(x2, y2, out x2, out y2);
                            object2Device.Transform(x3, y3, out x3, out y3);
                        }
                        HardClip(ref x0, ref y0);
                        HardClip(ref x2, ref y2);
                        HardClip(ref x3, ref y3);
                        Curve4 curve = new Curve4(x0, y0, px, py, x2, y2, x3, y3);
                        i += 2;
                        aggPath.AddPath(curve);
                    }
                }
                if (points[i].CloseFigure)
                {
                    aggPath.EndPoly();
                }
            }
            return aggPath;
        }

        /// <summary>
        /// RasterizeStroke: strokes (and, with a dash array, dashes) the path and adds the
        /// outline to the rasterizer. <paramref name="scale"/> multiplies the line width and
        /// the dash lengths; <paramref name="object2Device"/> (may be null) is applied to the
        /// generated outline. A dash cycle shorter than 0.1 device pixel, or a non-finite
        /// dash length, renders a solid line.
        /// </summary>
        public static void RasterizeStroke(RasterizerScanlineAa rasterizer,
                                           PathStorage pathData,
                                           AggMatrix object2Device,
                                           AggStrokeState graphState,
                                           float scale,
                                           bool textMode)
        {
            LineCap cap;
            switch (graphState.LineCap)
            {
                case AggStrokeCap.Round:
                    cap = LineCap.Round;
                    break;
                case AggStrokeCap.Square:
                    cap = LineCap.Square;
                    break;
                default:
                    cap = LineCap.Butt;
                    break;
            }
            LineJoin join;
            switch (graphState.LineJoin)
            {
                case AggStrokeJoin.Round:
                    join = LineJoin.Round;
                    break;
                case AggStrokeJoin.Bevel:
                    join = LineJoin.Bevel;
                    break;
                default:
                    join = LineJoin.MiterRevert;
                    break;
            }
            float width = graphState.LineWidth * scale;
            float unit = 1.0f;
            if (object2Device != null)
            {
                unit = 1.0f / ((object2Device.GetXUnit() + object2Device.GetYUnit()) / 2);
            }
            width = Math.Max(width, unit);
            float[] dashArray = graphState.DashArray;

            // If the dash pattern cycle is too small (< 0.1 device pixels), render as a
            // solid line instead. This prevents performance issues in AGG.
            bool shouldApplyDashPattern = dashArray != null && dashArray.Length != 0;
            if (shouldApplyDashPattern)
            {
                float dashCycleLen = 0.0f;
                foreach (float val in dashArray)
                {
                    // Reject non-finite values (NaN, Infinity).
                    if (float.IsNaN(val) || float.IsInfinity(val))
                    {
                        shouldApplyDashPattern = false;
                        break;
                    }
                    // Clamp negatives (non-negative expected).
                    dashCycleLen += Math.Max(0.0f, val);
                }

                const float kMinDashCycleThreshold = 0.1f;
                if (dashCycleLen * scale < kMinDashCycleThreshold)
                {
                    shouldApplyDashPattern = false;
                }
            }

            if (shouldApplyDashPattern)
            {
                ConvDash dash = new ConvDash(pathData);
                foreach (float v in dashArray)
                {
                    float dashLen = v;
                    if (dashLen <= 0.000001f)
                    {
                        dashLen = 0.1f;
                    }
                    dash.AddDash(Math.Abs(dashLen * scale));
                }
                dash.DashStart(graphState.DashPhase * scale);
                ConvStroke dashStroke = new ConvStroke(dash);
                dashStroke.LineJoin = join;
                dashStroke.LineCap = cap;
                dashStroke.MiterLimit = graphState.MiterLimit;
                dashStroke.Width = width;
                rasterizer.AddPathTransformed(dashStroke, object2Device);
                return;
            }
            ConvStroke stroke = new ConvStroke(pathData);
            stroke.LineJoin = join;
            stroke.LineCap = cap;
            stroke.MiterLimit = graphState.MiterLimit;
            stroke.Width = width;
            rasterizer.AddPathTransformed(stroke, object2Device);
        }
    }
}
