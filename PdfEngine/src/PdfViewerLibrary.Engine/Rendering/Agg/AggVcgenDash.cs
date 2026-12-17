// Port of: agg_vcgen_dash.h, agg_vcgen_dash.cpp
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
    /// vcgen_dash: splits a polyline into dashes, including PDFium's support for negative
    /// dash phases and odd-sized dash arrays.
    /// </summary>
    public class VcgenDash : IVertexGenerator
    {
        private const int MaxDashes = 32;

        private enum Status
        {
            Initial,
            Ready,
            Polyline,
            Stop
        }

        private bool _isDash;
        private readonly float[] _dashes = new float[MaxDashes];
        private float _totalDashLen;
        private int _numDashes;
        private float _dashStart;
        private float _shorten;
        private float _currDashStart;
        private int _currDash;
        private float _currRest;
        private VertexDist _v1;
        private VertexDist _v2;
        private readonly VertexSequence<VertexDist> _srcVertices = new VertexSequence<VertexDist>();
        private uint _closed;
        private Status _status;
        private int _srcVertex;

        public VcgenDash()
        {
            _isDash = true;
            _totalDashLen = 0;
            _numDashes = 0;
            _dashStart = 0;
            _shorten = 0;
            _currDashStart = 0;
            _currDash = 0;
            _closed = 0;
            _status = Status.Initial;
            _srcVertex = 0;
        }

        public float Shorten
        {
            get { return _shorten; }
            set { _shorten = value; }
        }

        public void RemoveAllDashes()
        {
            _isDash = true;
            _totalDashLen = 0;
            _numDashes = 0;
            _currDashStart = 0;
            _currDash = 0;
        }

        /// <summary>Adds a dash or gap length; entries beyond 32 are ignored, as in AGG.</summary>
        public void AddDash(float dashLen)
        {
            if (_numDashes < MaxDashes)
            {
                _totalDashLen += dashLen;
                _dashes[_numDashes++] = dashLen;
            }
        }

        /// <summary>
        /// Sets the dash phase. PDFium aborts (CHECK) when no positive dash length was added
        /// or when the phase is NaN; this port throws <see cref="InvalidOperationException"/>
        /// or <see cref="ArgumentException"/> instead.
        /// </summary>
        public void DashStart(float ds)
        {
            if (!(_totalDashLen > 0))
            {
                throw new InvalidOperationException("The dash array must have a positive total length.");
            }
            // ISO 32000-2:2020 8.4.3.6: a negative phase is incremented by twice the sum of
            // the dash lengths until it is positive.
            if (ds < 0.0f)
            {
                float dashLenSum = _totalDashLen * 2;
                ds += (float)Math.Ceiling(-ds / dashLenSum) * dashLenSum;
            }
            if (!(ds >= 0))
            {
                throw new ArgumentException("The dash phase must be a number.", "ds");
            }
            _dashStart = ds;
            CalcDashStart(ds);
        }

        private void CalcDashStart(float ds)
        {
            float cycleLen = _totalDashLen;
            if (_numDashes % 2 == 1)
            {
                // An odd-sized dash array completes a full cycle only after two passes.
                cycleLen *= 2;
            }
            ds -= (float)Math.Floor(ds / cycleLen) * cycleLen;
            _currDash = 0;
            _currDashStart = 0;
            _isDash = true;
            while (ds > 0)
            {
                if (ds > _dashes[_currDash])
                {
                    ds -= _dashes[_currDash];
                    ToNextDash();
                    _currDashStart = 0;
                }
                else
                {
                    _currDashStart = ds;
                    ds = 0;
                }
            }
        }

        private void ToNextDash()
        {
            ++_currDash;
            if (_currDash >= _numDashes)
            {
                _currDash = 0;
            }
            _isDash = !_isDash;
        }

        public void RemoveAll()
        {
            _status = Status.Initial;
            _srcVertices.RemoveAll();
            _closed = 0;
        }

        public void AddVertex(float x, float y, uint cmd)
        {
            _status = Status.Initial;
            if (AggBasics.IsMoveTo(cmd))
            {
                _srcVertices.ModifyLast(new VertexDist(x, y));
            }
            else
            {
                if (AggBasics.IsVertex(cmd))
                {
                    _srcVertices.Add(new VertexDist(x, y));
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
                ShortenPath.Apply(_srcVertices, _shorten, _closed);
            }
            _status = Status.Ready;
            _srcVertex = 0;
        }

        public uint Vertex(out float x, out float y)
        {
            x = 0;
            y = 0;
            uint cmd = AggBasics.PathCmdMoveTo;
            while (!AggBasics.IsStop(cmd))
            {
                switch (_status)
                {
                    case Status.Initial:
                        Rewind(0);
                        goto case Status.Ready;
                    case Status.Ready:
                        // Deviation: AGG would read an uninitialized dash table when no dash
                        // was added.
                        if (_srcVertices.Size < 2 || _numDashes == 0)
                        {
                            cmd = AggBasics.PathCmdStop;
                            break;
                        }
                        _status = Status.Polyline;
                        _srcVertex = 1;
                        _v1 = _srcVertices[0];
                        _v2 = _srcVertices[1];
                        _currRest = _v1.Dist;
                        x = _v1.X;
                        y = _v1.Y;
                        if (_dashStart >= 0)
                        {
                            CalcDashStart(_dashStart);
                        }
                        return AggBasics.PathCmdMoveTo;
                    case Status.Polyline:
                        {
                            float dashRest = _dashes[_currDash] - _currDashStart;
                            uint outCmd = _isDash ? AggBasics.PathCmdLineTo : AggBasics.PathCmdMoveTo;
                            if (_currRest > dashRest)
                            {
                                _currRest -= dashRest;
                                ToNextDash();
                                _currDashStart = 0;
                                x = _v2.X - (_v2.X - _v1.X) * _currRest / _v1.Dist;
                                y = _v2.Y - (_v2.Y - _v1.Y) * _currRest / _v1.Dist;
                            }
                            else
                            {
                                _currDashStart += _currRest;
                                x = _v2.X;
                                y = _v2.Y;
                                ++_srcVertex;
                                _v1 = _v2;
                                _currRest = _v1.Dist;
                                if (_closed != 0)
                                {
                                    if (_srcVertex > _srcVertices.Size)
                                    {
                                        _status = Status.Stop;
                                    }
                                    else
                                    {
                                        _v2 = _srcVertices[(_srcVertex >= _srcVertices.Size) ? 0 : _srcVertex];
                                    }
                                }
                                else
                                {
                                    if (_srcVertex >= _srcVertices.Size)
                                    {
                                        _status = Status.Stop;
                                    }
                                    else
                                    {
                                        _v2 = _srcVertices[_srcVertex];
                                    }
                                }
                            }
                            return outCmd;
                        }
                    case Status.Stop:
                        cmd = AggBasics.PathCmdStop;
                        break;
                }
            }
            return AggBasics.PathCmdStop;
        }
    }
}
