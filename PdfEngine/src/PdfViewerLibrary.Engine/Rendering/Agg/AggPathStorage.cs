// Port of: agg_path_storage.h, agg_path_storage.cpp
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
    /// path_storage: vertices (x, y, command). AGG keeps them in blocks of 256; growable
    /// arrays are used here.
    /// </summary>
    public class PathStorage : IVertexSource
    {
        private float[] _coords = new float[512];
        private byte[] _cmds = new byte[256];
        private int _totalVertices;
        private uint _iterator;

        /// <summary>path_storage::vertex_source: an independent read cursor over a path.</summary>
        public class VertexSource : IVertexSource
        {
            private readonly PathStorage _path;
            private uint _vertexIdx;

            public VertexSource(PathStorage p)
            {
                _path = p;
                _vertexIdx = 0;
            }

            public void Rewind(uint pathId)
            {
                _vertexIdx = pathId;
            }

            public uint Vertex(out float x, out float y)
            {
                if (_vertexIdx < _path.TotalVertices)
                {
                    return _path.Vertex((int)_vertexIdx++, out x, out y);
                }
                x = 0;
                y = 0;
                return AggBasics.PathCmdStop;
            }
        }

        public int TotalVertices
        {
            get { return _totalVertices; }
        }

        public uint LastVertex(out float x, out float y)
        {
            if (_totalVertices != 0)
            {
                return Vertex(_totalVertices - 1, out x, out y);
            }
            x = 0;
            y = 0;
            return AggBasics.PathCmdStop;
        }

        public uint PrevVertex(out float x, out float y)
        {
            if (_totalVertices > 1)
            {
                return Vertex(_totalVertices - 2, out x, out y);
            }
            x = 0;
            y = 0;
            return AggBasics.PathCmdStop;
        }

        public void MoveTo(float x, float y)
        {
            AddVertex(x, y, AggBasics.PathCmdMoveTo);
        }

        public void LineTo(float x, float y)
        {
            AddVertex(x, y, AggBasics.PathCmdLineTo);
        }

        public void Curve4(float xCtrl1, float yCtrl1, float xCtrl2, float yCtrl2, float xTo, float yTo)
        {
            AddVertex(xCtrl1, yCtrl1, AggBasics.PathCmdCurve4);
            AddVertex(xCtrl2, yCtrl2, AggBasics.PathCmdCurve4);
            AddVertex(xTo, yTo, AggBasics.PathCmdCurve4);
        }

        public void AddPath(IVertexSource vs, uint pathId = 0, bool solidPath = true)
        {
            float x, y;
            uint cmd;
            vs.Rewind(pathId);
            while (!AggBasics.IsStop(cmd = vs.Vertex(out x, out y)))
            {
                if (AggBasics.IsMoveTo(cmd) && solidPath && _totalVertices != 0)
                {
                    cmd = AggBasics.PathCmdLineTo;
                }
                AddVertex(x, y, cmd);
            }
        }

        public uint Vertex(int idx, out float x, out float y)
        {
            x = _coords[idx << 1];
            y = _coords[(idx << 1) + 1];
            return _cmds[idx];
        }

        public uint Command(int idx)
        {
            return _cmds[idx];
        }

        public uint GetFlag(int idx)
        {
            return _cmds[idx] & AggBasics.PathFlagsJr;
        }

        public void Rewind(uint pathId)
        {
            _iterator = pathId;
        }

        public uint Vertex(out float x, out float y)
        {
            if (_iterator >= (uint)_totalVertices)
            {
                x = 0;
                y = 0;
                return AggBasics.PathCmdStop;
            }
            return Vertex((int)_iterator++, out x, out y);
        }

        public void AddVertex(float x, float y, uint cmd)
        {
            if (_totalVertices == _cmds.Length)
            {
                Array.Resize(ref _cmds, _cmds.Length * 2);
                Array.Resize(ref _coords, _coords.Length * 2);
            }
            _cmds[_totalVertices] = (byte)cmd;
            _coords[_totalVertices << 1] = x;
            _coords[(_totalVertices << 1) + 1] = y;
            _totalVertices++;
        }

        public void EndPoly()
        {
            if (_totalVertices != 0)
            {
                if (AggBasics.IsVertex(Command(_totalVertices - 1)))
                {
                    AddVertex(0, 0, AggBasics.PathCmdEndPoly | AggBasics.PathFlagsClose);
                }
            }
        }
    }
}
