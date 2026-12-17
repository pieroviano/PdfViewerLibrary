// Port of: agg_conv_adaptor_vcgen.h, agg_conv_stroke.h, agg_conv_dash.h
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
    /// conv_adaptor_vcgen: feeds a vertex source into a vertex generator, one sub-path at
    /// a time. AGG's marker template parameter is always null_markers in PDFium and is
    /// left out.
    /// </summary>
    public class ConvAdaptorVcgen<TGenerator> : IVertexSource where TGenerator : class, IVertexGenerator, new()
    {
        private enum Status
        {
            Initial,
            Accumulate,
            Generate
        }

        private IVertexSource _source;
        private readonly TGenerator _generator = new TGenerator();
        private Status _status;
        private uint _lastCmd;
        private float _startX;
        private float _startY;

        public ConvAdaptorVcgen(IVertexSource source)
        {
            _source = source;
            _status = Status.Initial;
        }

        public void SetSource(IVertexSource source)
        {
            _source = source;
        }

        public TGenerator Generator
        {
            get { return _generator; }
        }

        public void Rewind(uint pathId)
        {
            _source.Rewind(pathId);
            _status = Status.Initial;
        }

        public uint Vertex(out float x, out float y)
        {
            x = 0;
            y = 0;
            uint cmd = AggBasics.PathCmdStop;
            bool done = false;
            while (!done)
            {
                switch (_status)
                {
                    case Status.Initial:
                        _lastCmd = _source.Vertex(out _startX, out _startY);
                        _status = Status.Accumulate;
                        goto case Status.Accumulate;
                    case Status.Accumulate:
                        if (AggBasics.IsStop(_lastCmd))
                        {
                            return AggBasics.PathCmdStop;
                        }
                        _generator.RemoveAll();
                        _generator.AddVertex(_startX, _startY, AggBasics.PathCmdMoveTo);
                        for (; ; )
                        {
                            cmd = _source.Vertex(out x, out y);
                            if (AggBasics.IsVertex(cmd))
                            {
                                _lastCmd = cmd;
                                if (AggBasics.IsMoveTo(cmd))
                                {
                                    _startX = x;
                                    _startY = y;
                                    break;
                                }
                                _generator.AddVertex(x, y, cmd);
                            }
                            else
                            {
                                if (AggBasics.IsStop(cmd))
                                {
                                    _lastCmd = AggBasics.PathCmdStop;
                                    break;
                                }
                                if (AggBasics.IsEndPoly(cmd))
                                {
                                    _generator.AddVertex(x, y, cmd);
                                    break;
                                }
                            }
                        }
                        _generator.Rewind(0);
                        _status = Status.Generate;
                        goto case Status.Generate;
                    case Status.Generate:
                        cmd = _generator.Vertex(out x, out y);
                        if (AggBasics.IsStop(cmd))
                        {
                            _status = Status.Accumulate;
                            break;
                        }
                        done = true;
                        break;
                }
            }
            return cmd;
        }
    }

    /// <summary>conv_stroke: the outline of a stroked path.</summary>
    public class ConvStroke : ConvAdaptorVcgen<VcgenStroke>
    {
        public ConvStroke(IVertexSource vs)
            : base(vs)
        {
        }

        public LineCap LineCap
        {
            get { return Generator.LineCap; }
            set { Generator.LineCap = value; }
        }

        public LineJoin LineJoin
        {
            get { return Generator.LineJoin; }
            set { Generator.LineJoin = value; }
        }

        public InnerJoin InnerJoin
        {
            get { return Generator.InnerJoin; }
            set { Generator.InnerJoin = value; }
        }

        public float Width
        {
            get { return Generator.Width; }
            set { Generator.Width = value; }
        }

        public float MiterLimit
        {
            get { return Generator.MiterLimit; }
            set { Generator.MiterLimit = value; }
        }

        public float InnerMiterLimit
        {
            get { return Generator.InnerMiterLimit; }
            set { Generator.InnerMiterLimit = value; }
        }

        public float ApproximationScale
        {
            get { return Generator.ApproximationScale; }
            set { Generator.ApproximationScale = value; }
        }
    }

    /// <summary>conv_dash: a dashed version of a path.</summary>
    public class ConvDash : ConvAdaptorVcgen<VcgenDash>
    {
        public ConvDash(IVertexSource vs)
            : base(vs)
        {
        }

        public void RemoveAllDashes()
        {
            Generator.RemoveAllDashes();
        }

        public void AddDash(float dashLen)
        {
            Generator.AddDash(dashLen);
        }

        public void DashStart(float ds)
        {
            Generator.DashStart(ds);
        }

        public float Shorten
        {
            get { return Generator.Shorten; }
            set { Generator.Shorten = value; }
        }
    }
}
