// Port of: agg_curves.h, agg_curves.cpp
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
    /// <summary>curve4_points: the eight coordinates of a cubic Bezier.</summary>
    public struct Curve4Points
    {
        public float[] Cp;

        public Curve4Points(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            Cp = new float[] { x1, y1, x2, y2, x3, y3, x4, y4 };
        }

        public float this[int i]
        {
            get { return Cp[i]; }
            set { Cp[i] = value; }
        }
    }

    /// <summary>curve4_div: recursive subdivision of a cubic Bezier with PDFium's tolerances.</summary>
    public class Curve4Div : IVertexSource
    {
        private const float CurveCollinearityEpsilon = 1e-30f;
        private const int CurveRecursionLimit = 16;

        private float _distanceToleranceSquare;
        private float _distanceToleranceManhattan;
        private int _count;
        private readonly PodDeque<PointType> _points = new PodDeque<PointType>();

        public Curve4Div()
        {
        }

        public Curve4Div(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            Init(x1, y1, x2, y2, x3, y3, x4, y4);
        }

        public Curve4Div(Curve4Points cp)
        {
            Init(cp);
        }

        public void Reset()
        {
            _points.RemoveAll();
            _count = 0;
        }

        public void Init(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            _points.RemoveAll();
            _distanceToleranceSquare = 1.0f / 4;
            _distanceToleranceManhattan = 1.0f * 4;
            Bezier(x1, y1, x2, y2, x3, y3, x4, y4);
            _count = 0;
        }

        public void Init(Curve4Points cp)
        {
            Init(cp[0], cp[1], cp[2], cp[3], cp[4], cp[5], cp[6], cp[7]);
        }

        public void Rewind(uint pathId)
        {
            _count = 0;
        }

        public uint Vertex(out float x, out float y)
        {
            if (_count >= _points.Size)
            {
                x = 0;
                y = 0;
                return AggBasics.PathCmdStop;
            }
            PointType p = _points[_count++];
            x = p.X;
            y = p.Y;
            return (_count == 1) ? AggBasics.PathCmdMoveTo : AggBasics.PathCmdLineTo;
        }

        private void Bezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            _points.Add(new PointType(x1, y1));
            RecursiveBezier(x1, y1, x2, y2, x3, y3, x4, y4, 0);
            _points.Add(new PointType(x4, y4));
        }

        private void RecursiveBezier(float x1, float y1, float x2, float y2,
                                     float x3, float y3, float x4, float y4, int level)
        {
            if (level > CurveRecursionLimit)
            {
                return;
            }
            float x12 = (x1 + x2) / 2;
            float y12 = (y1 + y2) / 2;
            float x23 = (x2 + x3) / 2;
            float y23 = (y2 + y3) / 2;
            float x34 = (x3 + x4) / 2;
            float y34 = (y3 + y4) / 2;
            float x123 = (x12 + x23) / 2;
            float y123 = (y12 + y23) / 2;
            float x234 = (x23 + x34) / 2;
            float y234 = (y23 + y34) / 2;
            float x1234 = (x123 + x234) / 2;
            float y1234 = (y123 + y234) / 2;
            float dx = x4 - x1;
            float dy = y4 - y1;
            float d2 = Math.Abs(((x2 - x4) * dy) - ((y2 - y4) * dx));
            float d3 = Math.Abs(((x3 - x4) * dy) - ((y3 - y4) * dx));
            switch (((d2 > CurveCollinearityEpsilon ? 1 : 0) << 1) + (d3 > CurveCollinearityEpsilon ? 1 : 0))
            {
                case 0:
                    if (Math.Abs(x1 + x3 - x2 - x2) + Math.Abs(y1 + y3 - y2 - y2) +
                        Math.Abs(x2 + x4 - x3 - x3) + Math.Abs(y2 + y4 - y3 - y3) <=
                        _distanceToleranceManhattan)
                    {
                        _points.Add(new PointType(x1234, y1234, AggBasics.PathFlagsJr));
                        return;
                    }
                    break;
                case 1:
                    if ((d3 * d3) <= (_distanceToleranceSquare * ((dx * dx) + (dy * dy))))
                    {
                        _points.Add(new PointType(x23, y23, AggBasics.PathFlagsJr));
                        return;
                    }
                    break;
                case 2:
                    if ((d2 * d2) <= (_distanceToleranceSquare * ((dx * dx) + (dy * dy))))
                    {
                        _points.Add(new PointType(x23, y23, AggBasics.PathFlagsJr));
                        return;
                    }
                    break;
                case 3:
                    if (((d2 + d3) * (d2 + d3)) <= (_distanceToleranceSquare * ((dx * dx) + (dy * dy))))
                    {
                        _points.Add(new PointType(x23, y23, AggBasics.PathFlagsJr));
                        return;
                    }
                    break;
            }
            RecursiveBezier(x1, y1, x12, y12, x123, y123, x1234, y1234, level + 1);
            RecursiveBezier(x1234, y1234, x234, y234, x34, y34, x4, y4, level + 1);
        }
    }

    /// <summary>curve4: a cubic Bezier vertex source (wraps curve4_div).</summary>
    public class Curve4 : IVertexSource
    {
        private readonly Curve4Div _curveDiv = new Curve4Div();

        public Curve4()
        {
        }

        public Curve4(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            Init(x1, y1, x2, y2, x3, y3, x4, y4);
        }

        public Curve4(Curve4Points cp)
        {
            Init(cp);
        }

        public void Reset()
        {
            _curveDiv.Reset();
        }

        public void Init(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4)
        {
            _curveDiv.Init(x1, y1, x2, y2, x3, y3, x4, y4);
        }

        public void Init(Curve4Points cp)
        {
            Init(cp[0], cp[1], cp[2], cp[3], cp[4], cp[5], cp[6], cp[7]);
        }

        public void Rewind(uint pathId)
        {
            _curveDiv.Rewind(pathId);
        }

        public uint Vertex(out float x, out float y)
        {
            return _curveDiv.Vertex(out x, out y);
        }
    }
}
