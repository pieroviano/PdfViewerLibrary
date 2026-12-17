// Port of: core/fxge/cfx_path.h, cfx_path.cpp, cfx_graphstatedata.h/.cpp, cfx_fillrenderoptions.h
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Left out: the ref-counted CFX_Retainable* wrappers (C# has garbage collection; use Clone()).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering.Agg;

namespace PdfViewerLibrary.Engine.Rendering
{
    /// <summary>The type of a CFX_Path point.</summary>
    public enum CfxPointType : byte
    {
        Line,
        Bezier,
        Move
    }

    /// <summary>CFX_Path::Point.</summary>
    public struct CfxPathPoint
    {
        public CfxPointF Point;
        public CfxPointType Type;
        public bool CloseFigure;

        public CfxPathPoint(CfxPointF point, CfxPointType type, bool close)
        {
            Point = point;
            Type = type;
            CloseFigure = close;
        }

        public bool IsTypeAndOpen(CfxPointType type)
        {
            return Type == type && !CloseFigure;
        }
    }

    /// <summary>CFX_Path.</summary>
    public class CfxPath
    {
        private List<CfxPathPoint> _points = new List<CfxPathPoint>();

        public CfxPath()
        {
        }

        public CfxPath(CfxPath src)
        {
            _points = new List<CfxPathPoint>(src._points);
        }

        public CfxPath Clone()
        {
            return new CfxPath(this);
        }

        public void Clear()
        {
            _points.Clear();
        }

        public int Count { get { return _points.Count; } }

        public CfxPointType GetType(int index) { return _points[index].Type; }
        public bool IsClosingFigure(int index) { return _points[index].CloseFigure; }
        public CfxPointF GetPoint(int index) { return _points[index].Point; }
        public List<CfxPathPoint> GetPoints() { return _points; }

        private static bool FloatZero(float f)
        {
            return f < 0.0001 && f > -0.0001;
        }

        private static bool FloatEqual(float a, float b)
        {
            return FloatZero(a - b);
        }

        private static bool PointsFloatEqual(CfxPointF p1, CfxPointF p2)
        {
            return FloatEqual(p1.X, p2.X) && FloatEqual(p1.Y, p2.Y);
        }

        private static bool IsRectPreTransform(List<CfxPathPoint> points)
        {
            if (points.Count != 5 && points.Count != 4)
            {
                return false;
            }
            if (points.Count == 4 && !points[3].CloseFigure)
            {
                return false;
            }
            if (points.Count == 5 && !PointsFloatEqual(points[0].Point, points[4].Point))
            {
                return false;
            }
            if (PointsFloatEqual(points[0].Point, points[2].Point) ||
                PointsFloatEqual(points[1].Point, points[3].Point))
            {
                return false;
            }
            for (int i = 1; i < points.Count; ++i)
            {
                if (points[i].Type != CfxPointType.Line)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool XYBothNotEqual(CfxPointF p1, CfxPointF p2)
        {
            return !FloatEqual(p1.X, p2.X) && !FloatEqual(p1.Y, p2.Y);
        }

        private static bool IsRectImpl(List<CfxPathPoint> points)
        {
            if (!IsRectPreTransform(points))
            {
                return false;
            }
            for (int i = 1; i < 4; i++)
            {
                if (XYBothNotEqual(points[i].Point, points[i - 1].Point))
                {
                    return false;
                }
            }
            if (XYBothNotEqual(points[0].Point, points[3].Point))
            {
                return false;
            }
            return true;
        }

        private static CfxFloatRect CreateRectFromPoints(CfxPointF p1, CfxPointF p2)
        {
            CfxFloatRect rect = new CfxFloatRect(p1.X, p1.Y, p2.X, p2.Y);
            rect.Normalize();
            return rect;
        }

        private static bool PathPointsNeedNormalization(List<CfxPathPoint> points)
        {
            return points.Count > 5 ||
                   (points.Count == 5 && !PointsFloatEqual(points[0].Point, points[4].Point));
        }

        private static bool IsBetweenOnAxisAlignedLine(CfxPointF prev, CfxPointF point, CfxPointF next)
        {
            if (FloatEqual(prev.Y, point.Y) && FloatEqual(point.Y, next.Y))
            {
                return (prev.X < point.X && point.X < next.X) || (prev.X > point.X && point.X > next.X);
            }
            if (FloatEqual(prev.X, point.X) && FloatEqual(point.X, next.X))
            {
                return (prev.Y < point.Y && point.Y < next.Y) || (prev.Y > point.Y && point.Y > next.Y);
            }
            return false;
        }

        private static List<CfxPathPoint> GetNormalizedPoints(List<CfxPathPoint> points)
        {
            int expectedSize = PointsFloatEqual(points[0].Point, points[points.Count - 1].Point) ? 5 : 4;
            if (expectedSize == 4 && !points[points.Count - 1].CloseFigure)
            {
                return new List<CfxPathPoint>();
            }

            List<CfxPathPoint> normalized = new List<CfxPathPoint>(expectedSize);
            normalized.Add(points[0]);
            for (int it = 1; it < points.Count; ++it)
            {
                // Exactly expectedSize points left: take what is left.
                if (normalized.Count + (points.Count - it) == expectedSize)
                {
                    for (int k = it; k < points.Count; k++)
                    {
                        normalized.Add(points[k]);
                    }
                    break;
                }

                CfxPathPoint point = points[it];
                if (point.Type == CfxPointType.Line && !normalized[normalized.Count - 1].CloseFigure)
                {
                    int next = it + 1;
                    if (!point.CloseFigure)
                    {
                        if (PointsFloatEqual(point.Point, normalized[normalized.Count - 1].Point))
                        {
                            continue;
                        }
                        if (next != points.Count && points[next].Type == CfxPointType.Line &&
                            IsBetweenOnAxisAlignedLine(normalized[normalized.Count - 1].Point, point.Point, points[next].Point))
                        {
                            continue;
                        }
                    }
                    else if (next == points.Count)
                    {
                        if (PointsFloatEqual(point.Point, normalized[normalized.Count - 1].Point) ||
                            IsBetweenOnAxisAlignedLine(normalized[normalized.Count - 1].Point, point.Point, points[0].Point))
                        {
                            CfxPathPoint last = normalized[normalized.Count - 1];
                            last.CloseFigure = true;
                            normalized[normalized.Count - 1] = last;
                            continue;
                        }
                    }
                }

                if (normalized.Count >= expectedSize)
                {
                    return new List<CfxPathPoint>();
                }
                normalized.Add(point);
            }
            return normalized;
        }

        private static void UpdateLineEndPoints(ref CfxFloatRect rect, CfxPointF startPos, CfxPointF endPos, float hw)
        {
            if (startPos.X == endPos.X)
            {
                if (startPos.Y == endPos.Y)
                {
                    rect.UpdateRect(endPos + new CfxPointF(hw, hw));
                    rect.UpdateRect(endPos - new CfxPointF(hw, hw));
                    return;
                }
                float pointY = endPos.Y < startPos.Y ? endPos.Y - hw : endPos.Y + hw;
                rect.UpdateRect(new CfxPointF(endPos.X + hw, pointY));
                rect.UpdateRect(new CfxPointF(endPos.X - hw, pointY));
                return;
            }

            if (startPos.Y == endPos.Y)
            {
                float pointX = endPos.X < startPos.X ? endPos.X - hw : endPos.X + hw;
                rect.UpdateRect(new CfxPointF(pointX, endPos.Y + hw));
                rect.UpdateRect(new CfxPointF(pointX, endPos.Y - hw));
                return;
            }

            CfxPointF diff = endPos - startPos;
            float ll = CfxMath.Hypot(diff.X, diff.Y);
            float mx = endPos.X + hw * diff.X / ll;
            float my = endPos.Y + hw * diff.Y / ll;
            float dx1 = hw * diff.Y / ll;
            float dy1 = hw * diff.X / ll;
            rect.UpdateRect(new CfxPointF(mx - dx1, my + dy1));
            rect.UpdateRect(new CfxPointF(mx + dx1, my - dy1));
        }

        private static void UpdateLineJoinPoints(ref CfxFloatRect rect, CfxPointF startPos, CfxPointF midPos,
                                                 CfxPointF endPos, float halfWidth, float miterLimit)
        {
            float startK = 0, startC = 0, endK = 0, endC = 0;
            float startLen = 0, startDc = 0, endLen = 0, endDc = 0;
            float oneTwentieth = 1.0f / 20;

            bool startVert = Math.Abs(startPos.X - midPos.X) < oneTwentieth;
            bool endVert = Math.Abs(midPos.X - endPos.X) < oneTwentieth;
            if (startVert && endVert)
            {
                int startDir = midPos.Y > startPos.Y ? 1 : -1;
                float pointY = midPos.Y + halfWidth * startDir;
                rect.UpdateRect(new CfxPointF(midPos.X + halfWidth, pointY));
                rect.UpdateRect(new CfxPointF(midPos.X - halfWidth, pointY));
                return;
            }

            if (!startVert)
            {
                CfxPointF startToMid = startPos - midPos;
                startK = (midPos.Y - startPos.Y) / (midPos.X - startPos.X);
                startC = midPos.Y - (startK * midPos.X);
                startLen = CfxMath.Hypot(startToMid.X, startToMid.Y);
                startDc = Math.Abs(halfWidth * startLen / startToMid.X);
            }
            if (!endVert)
            {
                CfxPointF endToMid = endPos - midPos;
                endK = endToMid.Y / endToMid.X;
                endC = midPos.Y - (endK * midPos.X);
                endLen = CfxMath.Hypot(endToMid.X, endToMid.Y);
                endDc = Math.Abs(halfWidth * endLen / endToMid.X);
            }
            if (startVert)
            {
                CfxPointF outside = new CfxPointF(startPos.X, 0);
                if (endPos.X < startPos.X)
                {
                    outside.X += halfWidth;
                }
                else
                {
                    outside.X -= halfWidth;
                }
                if (startPos.Y < (endK * startPos.X) + endC)
                {
                    outside.Y = (endK * outside.X) + endC + endDc;
                }
                else
                {
                    outside.Y = (endK * outside.X) + endC - endDc;
                }
                rect.UpdateRect(outside);
                return;
            }

            if (endVert)
            {
                CfxPointF outside = new CfxPointF(endPos.X, 0);
                if (startPos.X < endPos.X)
                {
                    outside.X += halfWidth;
                }
                else
                {
                    outside.X -= halfWidth;
                }
                if (endPos.Y < (startK * endPos.X) + startC)
                {
                    outside.Y = (startK * outside.X) + startC + startDc;
                }
                else
                {
                    outside.Y = (startK * outside.X) + startC - startDc;
                }
                rect.UpdateRect(outside);
                return;
            }

            if (Math.Abs(startK - endK) < oneTwentieth)
            {
                int startDir = midPos.X > startPos.X ? 1 : -1;
                int endDir = endPos.X > midPos.X ? 1 : -1;
                if (startDir == endDir)
                {
                    UpdateLineEndPoints(ref rect, midPos, endPos, halfWidth);
                }
                else
                {
                    UpdateLineEndPoints(ref rect, startPos, midPos, halfWidth);
                }
                return;
            }

            float startOutsideC = startC;
            if (endPos.Y < (startK * endPos.X) + startC)
            {
                startOutsideC += startDc;
            }
            else
            {
                startOutsideC -= startDc;
            }

            float endOutsideC = endC;
            if (startPos.Y < (endK * startPos.X) + endC)
            {
                endOutsideC += endDc;
            }
            else
            {
                endOutsideC -= endDc;
            }

            float joinX = (endOutsideC - startOutsideC) / (startK - endK);
            float joinY = startK * joinX + startOutsideC;
            rect.UpdateRect(new CfxPointF(joinX, joinY));
        }

        public void ClosePath()
        {
            if (_points.Count == 0)
            {
                return;
            }
            CfxPathPoint p = _points[_points.Count - 1];
            p.CloseFigure = true;
            _points[_points.Count - 1] = p;
        }

        public void Append(CfxPath src, CfxMatrix? matrix)
        {
            if (src._points.Count == 0)
            {
                return;
            }
            int curSize = _points.Count;
            _points.AddRange(src._points);
            if (!matrix.HasValue)
            {
                return;
            }
            for (int i = curSize; i < _points.Count; i++)
            {
                CfxPathPoint p = _points[i];
                p.Point = matrix.Value.Transform(p.Point);
                _points[i] = p;
            }
        }

        public void AppendPoint(CfxPointF point, CfxPointType type)
        {
            _points.Add(new CfxPathPoint(point, type, false));
        }

        public void AppendPointAndClose(CfxPointF point, CfxPointType type)
        {
            _points.Add(new CfxPathPoint(point, type, true));
        }

        public void AppendLine(CfxPointF pt1, CfxPointF pt2)
        {
            if (_points.Count == 0 ||
                Math.Abs(_points[_points.Count - 1].Point.X - pt1.X) > 0.001 ||
                Math.Abs(_points[_points.Count - 1].Point.Y - pt1.Y) > 0.001)
            {
                AppendPoint(pt1, CfxPointType.Move);
            }
            AppendPoint(pt2, CfxPointType.Line);
        }

        public void AppendFloatRect(CfxFloatRect rect)
        {
            AppendRect(rect.Left, rect.Bottom, rect.Right, rect.Top);
        }

        public void AppendRect(float left, float bottom, float right, float top)
        {
            CfxPointF leftBottom = new CfxPointF(left, bottom);
            CfxPointF leftTop = new CfxPointF(left, top);
            CfxPointF rightTop = new CfxPointF(right, top);
            CfxPointF rightBottom = new CfxPointF(right, bottom);
            AppendLine(leftBottom, leftTop);
            AppendLine(leftTop, rightTop);
            AppendLine(rightTop, rightBottom);
            AppendLine(rightBottom, leftBottom);
            ClosePath();
        }

        public CfxFloatRect GetBoundingBox()
        {
            if (_points.Count == 0)
            {
                return new CfxFloatRect();
            }
            CfxFloatRect rect = new CfxFloatRect(_points[0].Point);
            for (int i = 1; i < _points.Count; ++i)
            {
                rect.UpdateRect(_points[i].Point);
            }
            return rect;
        }

        public CfxFloatRect GetBoundingBoxForStrokePath(float lineWidth, float miterLimit)
        {
            CfxFloatRect rect = new CfxFloatRect(100000.0f, 100000.0f, -100000.0f, -100000.0f);
            int iPoint = 0;
            float halfWidth = lineWidth;
            int iStartPoint = 0;
            int iEndPoint = 0;
            int iMiddlePoint = 0;
            bool join;
            while (iPoint < _points.Count)
            {
                if (_points[iPoint].Type == CfxPointType.Move)
                {
                    if (iPoint + 1 == _points.Count)
                    {
                        if (_points[iPoint].CloseFigure)
                        {
                            rect.UpdateRect(_points[iPoint].Point);
                        }
                        break;
                    }
                    iStartPoint = iPoint + 1;
                    iEndPoint = iPoint;
                    join = false;
                }
                else
                {
                    if (_points[iPoint].IsTypeAndOpen(CfxPointType.Bezier))
                    {
                        // Callers are responsible for adding Beziers in sets of 3.
                        if (iPoint + 2 >= _points.Count)
                        {
                            throw new InvalidOperationException("Incomplete Bezier in path.");
                        }
                        rect.UpdateRect(_points[iPoint].Point);
                        rect.UpdateRect(_points[iPoint + 1].Point);
                        iPoint += 2;
                    }
                    if (iPoint + 1 == _points.Count || _points[iPoint + 1].Type == CfxPointType.Move)
                    {
                        iStartPoint = iPoint - 1;
                        iEndPoint = iPoint;
                        join = false;
                    }
                    else
                    {
                        iStartPoint = iPoint - 1;
                        iMiddlePoint = iPoint;
                        iEndPoint = iPoint + 1;
                        join = true;
                    }
                }
                if (join)
                {
                    UpdateLineJoinPoints(ref rect, _points[iStartPoint].Point, _points[iMiddlePoint].Point,
                                         _points[iEndPoint].Point, halfWidth, miterLimit);
                }
                else
                {
                    UpdateLineEndPoints(ref rect, _points[iStartPoint].Point, _points[iEndPoint].Point, halfWidth);
                }
                ++iPoint;
            }
            return rect;
        }

        public void Transform(CfxMatrix matrix)
        {
            for (int i = 0; i < _points.Count; i++)
            {
                CfxPathPoint p = _points[i];
                p.Point = matrix.Transform(p.Point);
                _points[i] = p;
            }
        }

        public bool IsRect()
        {
            if (PathPointsNeedNormalization(_points))
            {
                return IsRectImpl(GetNormalizedPoints(_points));
            }
            return IsRectImpl(_points);
        }

        /// <summary>CFX_Path::GetRectOppositeCorner; null when the path is not a rectangle.</summary>
        public CfxPointF? GetRectOppositeCorner()
        {
            List<CfxPathPoint> pathPoints = PathPointsNeedNormalization(_points) ? GetNormalizedPoints(_points) : _points;
            if (!IsRectImpl(pathPoints))
            {
                return null;
            }
            return pathPoints[2].Point;
        }

        /// <summary>CFX_Path::GetRect; null when the path is not a (transformed) axis-aligned rectangle.</summary>
        public CfxFloatRect? GetRect(CfxMatrix? matrix)
        {
            List<CfxPathPoint> pathPoints = PathPointsNeedNormalization(_points) ? GetNormalizedPoints(_points) : _points;

            if (!matrix.HasValue)
            {
                if (!IsRectImpl(pathPoints))
                {
                    return null;
                }
                return CreateRectFromPoints(pathPoints[0].Point, pathPoints[2].Point);
            }

            if (!IsRectPreTransform(pathPoints))
            {
                return null;
            }

            CfxPointF[] points = new CfxPointF[5];
            for (int i = 0; i < pathPoints.Count; ++i)
            {
                points[i] = matrix.Value.Transform(pathPoints[i].Point);
                if (i == 0)
                {
                    continue;
                }
                if (XYBothNotEqual(points[i], points[i - 1]))
                {
                    return null;
                }
            }
            if (XYBothNotEqual(points[0], points[3]))
            {
                return null;
            }
            return CreateRectFromPoints(points[0], points[2]);
        }

        /// <summary>Converts the points to the form consumed by the AGG path builder.</summary>
        public List<AggPathPoint> ToAggPoints()
        {
            List<AggPathPoint> result = new List<AggPathPoint>(_points.Count);
            foreach (CfxPathPoint p in _points)
            {
                AggPathPointType t = p.Type == CfxPointType.Move ? AggPathPointType.Move
                                   : (p.Type == CfxPointType.Bezier ? AggPathPointType.Bezier : AggPathPointType.Line);
                result.Add(new AggPathPoint(p.Point.X, p.Point.Y, t, p.CloseFigure));
            }
            return result;
        }
    }

    /// <summary>CFX_GraphStateData::LineCap.</summary>
    public enum CfxLineCap : byte
    {
        Butt = 0,
        Round = 1,
        Square = 2
    }

    /// <summary>CFX_GraphStateData::LineJoin.</summary>
    public enum CfxLineJoin : byte
    {
        Miter = 0,
        Round = 1,
        Bevel = 2
    }

    /// <summary>CFX_GraphStateData.</summary>
    public class CfxGraphStateData
    {
        public CfxLineCap LineCap = CfxLineCap.Butt;
        public CfxLineJoin LineJoin = CfxLineJoin.Miter;
        public float MiterLimit = 10.0f;
        public float LineWidth = 1.0f;
        public float DashPhase = 0.0f;
        public float[] DashArray = new float[0];

        public CfxGraphStateData()
        {
        }

        public CfxGraphStateData(CfxGraphStateData src)
        {
            LineCap = src.LineCap;
            LineJoin = src.LineJoin;
            MiterLimit = src.MiterLimit;
            LineWidth = src.LineWidth;
            DashPhase = src.DashPhase;
            DashArray = (float[])src.DashArray.Clone();
        }

        public CfxGraphStateData Clone()
        {
            return new CfxGraphStateData(this);
        }

        /// <summary>The stroke parameters in the form consumed by AggPathHelpers.RasterizeStroke.</summary>
        public AggStrokeState ToAggStrokeState()
        {
            AggStrokeState s = new AggStrokeState();
            s.LineCap = (AggStrokeCap)(int)LineCap;
            s.LineJoin = (AggStrokeJoin)(int)LineJoin;
            s.LineWidth = LineWidth;
            s.MiterLimit = MiterLimit;
            s.DashPhase = DashPhase;
            s.DashArray = DashArray;
            return s;
        }
    }

    /// <summary>CFX_FillRenderOptions::FillType.</summary>
    public enum CfxFillType : byte
    {
        NoFill = 0,
        EvenOdd = 1,
        Winding = 2
    }

    /// <summary>CFX_FillRenderOptions.</summary>
    public struct CfxFillRenderOptions
    {
        public CfxFillType FillType;
        public bool AdjustStroke;
        public bool AliasedPath;
        public bool FullCover;
        public bool RectAa;
        public bool Stroke;
        public bool StrokeTextMode;
        public bool TextMode;
        public bool ZeroArea;

        public CfxFillRenderOptions(CfxFillType fillType)
        {
            FillType = fillType;
            AdjustStroke = false;
            AliasedPath = false;
            FullCover = false;
            RectAa = false;
            Stroke = false;
            StrokeTextMode = false;
            TextMode = false;
            ZeroArea = false;
        }

        public static CfxFillRenderOptions EvenOddOptions()
        {
            return new CfxFillRenderOptions(CfxFillType.EvenOdd);
        }

        public static CfxFillRenderOptions WindingOptions()
        {
            return new CfxFillRenderOptions(CfxFillType.Winding);
        }

        public bool Equals(CfxFillRenderOptions o)
        {
            return FillType == o.FillType && AdjustStroke == o.AdjustStroke && AliasedPath == o.AliasedPath &&
                   FullCover == o.FullCover && RectAa == o.RectAa && Stroke == o.Stroke &&
                   StrokeTextMode == o.StrokeTextMode && TextMode == o.TextMode && ZeroArea == o.ZeroArea;
        }
    }
}
