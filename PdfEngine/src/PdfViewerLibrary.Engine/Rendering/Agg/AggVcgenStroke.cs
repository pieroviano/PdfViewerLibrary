// Port of: agg_vcgen_stroke.h, agg_vcgen_stroke.cpp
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
    /// The vertex generator protocol of conv_adaptor_vcgen (remove_all / add_vertex /
    /// rewind / vertex).
    /// </summary>
    public interface IVertexGenerator
    {
        void RemoveAll();
        void AddVertex(float x, float y, uint cmd);
        void Rewind(uint pathId);
        uint Vertex(out float x, out float y);
    }

    /// <summary>vcgen_stroke: turns a polyline into the outline of its stroke.</summary>
    public class VcgenStroke : IVertexGenerator
    {
        private enum Status
        {
            Initial,
            Ready,
            Cap1,
            Cap2,
            Outline1,
            CloseFirst,
            Outline2,
            OutVertices,
            EndPoly1,
            EndPoly2,
            Stop
        }

        private readonly VertexSequence<VertexDistCmd> _srcVertices = new VertexSequence<VertexDistCmd>();
        private readonly PodDeque<PointType> _outVertices = new PodDeque<PointType>();
        private float _width;
        private float _miterLimit;
        private float _innerMiterLimit;
        private float _approxScale;
        private LineCap _lineCap;
        private LineJoin _lineJoin;
        private InnerJoin _innerJoin;
        private uint _closed;
        private Status _status;
        private Status _prevStatus;
        private int _srcVertex;
        private int _outVertex;

        public VcgenStroke()
        {
            _width = 0.5f;
            _miterLimit = 4 * 1.0f;
            _innerMiterLimit = 1.0f + 1.0f / 100;
            _approxScale = 1.0f;
            _lineCap = LineCap.Butt;
            _lineJoin = LineJoin.Miter;
            _innerJoin = InnerJoin.Miter;
            _closed = 0;
            _status = Status.Initial;
            _srcVertex = 0;
            _outVertex = 0;
        }

        public LineCap LineCap
        {
            get { return _lineCap; }
            set { _lineCap = value; }
        }

        public LineJoin LineJoin
        {
            get { return _lineJoin; }
            set { _lineJoin = value; }
        }

        public InnerJoin InnerJoin
        {
            get { return _innerJoin; }
            set { _innerJoin = value; }
        }

        /// <summary>The full stroke width (AGG stores half of it).</summary>
        public float Width
        {
            get { return _width * 2; }
            set { _width = value / 2; }
        }

        public float MiterLimit
        {
            get { return _miterLimit; }
            set { _miterLimit = value; }
        }

        public float InnerMiterLimit
        {
            get { return _innerMiterLimit; }
            set { _innerMiterLimit = value; }
        }

        public float ApproximationScale
        {
            get { return _approxScale; }
            set { _approxScale = value; }
        }

        public void RemoveAll()
        {
            _srcVertices.RemoveAll();
            _closed = 0;
            _status = Status.Initial;
        }

        public void AddVertex(float x, float y, uint cmd)
        {
            _status = Status.Initial;
            if (AggBasics.IsMoveTo(cmd))
            {
                _srcVertices.ModifyLast(new VertexDistCmd(x, y, cmd));
            }
            else
            {
                if (AggBasics.IsVertex(cmd))
                {
                    _srcVertices.Add(new VertexDistCmd(x, y, cmd));
                }
                else
                {
                    _closed = AggBasics.GetCloseFlag(cmd);
                }
            }
        }

        public void Rewind(uint pathId)
        {
            if (_status == Status.Initial)
            {
                _srcVertices.Close(_closed != 0);
                if (_srcVertices.Size < 3)
                {
                    _closed = 0;
                }
            }
            _status = Status.Ready;
            _srcVertex = 0;
            _outVertex = 0;
        }

        public uint Vertex(out float x, out float y)
        {
            x = 0;
            y = 0;
            uint cmd = AggBasics.PathCmdLineTo;
            LineJoin curj;
            while (!AggBasics.IsStop(cmd))
            {
                switch (_status)
                {
                    case Status.Initial:
                        Rewind(0);
                        goto case Status.Ready;
                    case Status.Ready:
                        if (_srcVertices.Size < 2 + (_closed != 0 ? 1 : 0))
                        {
                            cmd = AggBasics.PathCmdStop;
                            break;
                        }
                        _status = _closed != 0 ? Status.Outline1 : Status.Cap1;
                        cmd = AggBasics.PathCmdMoveTo;
                        _srcVertex = 0;
                        _outVertex = 0;
                        break;
                    case Status.Cap1:
                        StrokeMath.CalcCap(_outVertices,
                                           _srcVertices[0],
                                           _srcVertices[1],
                                           _srcVertices[0].Dist,
                                           _lineCap,
                                           _width,
                                           _approxScale);
                        _srcVertex = 1;
                        _prevStatus = Status.Outline1;
                        _status = Status.OutVertices;
                        _outVertex = 0;
                        break;
                    case Status.Cap2:
                        StrokeMath.CalcCap(_outVertices,
                                           _srcVertices[_srcVertices.Size - 1],
                                           _srcVertices[_srcVertices.Size - 2],
                                           _srcVertices[_srcVertices.Size - 2].Dist,
                                           _lineCap,
                                           _width,
                                           _approxScale);
                        _prevStatus = Status.Outline2;
                        _status = Status.OutVertices;
                        _outVertex = 0;
                        break;
                    case Status.Outline1:
                        if (_closed != 0)
                        {
                            if (_srcVertex >= _srcVertices.Size)
                            {
                                _prevStatus = Status.CloseFirst;
                                _status = Status.EndPoly1;
                                break;
                            }
                        }
                        else
                        {
                            if (_srcVertex >= _srcVertices.Size - 1)
                            {
                                _status = Status.Cap2;
                                break;
                            }
                        }
                        curj = (_srcVertices[_srcVertex].Cmd & AggBasics.PathFlagsJr) != 0 ? LineJoin.MiterRound : _lineJoin;
                        StrokeMath.CalcJoin(_outVertices,
                                            _srcVertices.Prev(_srcVertex),
                                            _srcVertices.Curr(_srcVertex),
                                            _srcVertices.Next(_srcVertex),
                                            _srcVertices.Prev(_srcVertex).Dist,
                                            _srcVertices.Curr(_srcVertex).Dist,
                                            _width,
                                            curj,
                                            _innerJoin,
                                            _miterLimit,
                                            _innerMiterLimit,
                                            _approxScale);
                        ++_srcVertex;
                        _prevStatus = _status;
                        _status = Status.OutVertices;
                        _outVertex = 0;
                        break;
                    case Status.CloseFirst:
                        _status = Status.Outline2;
                        cmd = AggBasics.PathCmdMoveTo;
                        goto case Status.Outline2;
                    case Status.Outline2:
                        if (_srcVertex <= (_closed == 0 ? 1 : 0))
                        {
                            _status = Status.EndPoly2;
                            _prevStatus = Status.Stop;
                            break;
                        }
                        --_srcVertex;
                        curj = (_srcVertices[_srcVertex].Cmd & AggBasics.PathFlagsJr) != 0 ? LineJoin.MiterRound : _lineJoin;
                        StrokeMath.CalcJoin(_outVertices,
                                            _srcVertices.Next(_srcVertex),
                                            _srcVertices.Curr(_srcVertex),
                                            _srcVertices.Prev(_srcVertex),
                                            _srcVertices.Curr(_srcVertex).Dist,
                                            _srcVertices.Prev(_srcVertex).Dist,
                                            _width,
                                            curj,
                                            _innerJoin,
                                            _miterLimit,
                                            _innerMiterLimit,
                                            _approxScale);
                        _prevStatus = _status;
                        _status = Status.OutVertices;
                        _outVertex = 0;
                        break;
                    case Status.OutVertices:
                        if (_outVertex >= _outVertices.Size)
                        {
                            _status = _prevStatus;
                        }
                        else
                        {
                            PointType c = _outVertices[_outVertex++];
                            x = c.X;
                            y = c.Y;
                            return cmd;
                        }
                        break;
                    case Status.EndPoly1:
                        _status = _prevStatus;
                        return AggBasics.PathCmdEndPoly | AggBasics.PathFlagsClose | AggBasics.PathFlagsCcw;
                    case Status.EndPoly2:
                        _status = _prevStatus;
                        return AggBasics.PathCmdEndPoly | AggBasics.PathFlagsClose | AggBasics.PathFlagsCw;
                    case Status.Stop:
                        cmd = AggBasics.PathCmdStop;
                        break;
                }
            }
            return cmd;
        }
    }
}
