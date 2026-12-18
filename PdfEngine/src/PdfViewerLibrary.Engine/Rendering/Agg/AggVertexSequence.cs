// Port of: agg_vertex_sequence.h, agg_shorten_path.h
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
    /// <summary>vertex_dist: a vertex with the distance to the next vertex.</summary>
    public class VertexDist
    {
        public const float VertexDistEpsilon = 1e-14f;

        public float X;
        public float Y;
        public float Dist;

        public VertexDist(float x, float y)
        {
            X = x;
            Y = y;
            Dist = 0;
        }

        /// <summary>
        /// vertex_dist::operator(): computes the distance to <paramref name="val"/>, stores it
        /// in <see cref="Dist"/> and returns whether the two vertices are distinct.
        /// </summary>
        public bool CalcDist(VertexDist val)
        {
            Dist = AggMath.CalcDistance(X, Y, val.X, val.Y);
            return Dist > VertexDistEpsilon;
        }
    }

    /// <summary>vertex_dist_cmd: vertex_dist that also remembers its path command.</summary>
    public class VertexDistCmd : VertexDist
    {
        public uint Cmd;

        public VertexDistCmd(float x, float y, uint cmd)
            : base(x, y)
        {
            Cmd = cmd;
        }
    }

    /// <summary>vertex_sequence: a deque that drops coincident vertices as they are added.</summary>
    public class VertexSequence<T> : PodDeque<T> where T : VertexDist
    {
        public new void Add(T val)
        {
            if (Size > 1)
            {
                if (!this[Size - 2].CalcDist(this[Size - 1]))
                {
                    RemoveLast();
                }
            }
            base.Add(val);
        }

        public new void ModifyLast(T val)
        {
            RemoveLast();
            Add(val);
        }

        public void Close(bool closed)
        {
            while (Size > 1)
            {
                if (this[Size - 2].CalcDist(this[Size - 1]))
                {
                    break;
                }
                T t = this[Size - 1];
                RemoveLast();
                ModifyLast(t);
            }
            if (closed)
            {
                while (Size > 1)
                {
                    if (this[Size - 1].CalcDist(this[0]))
                    {
                        break;
                    }
                    RemoveLast();
                }
            }
        }
    }

    public static class ShortenPath
    {
        /// <summary>shorten_path (agg_shorten_path.h).</summary>
        public static void Apply<T>(VertexSequence<T> vs, float s, uint closed = 0) where T : VertexDist
        {
            if (s > 0 && vs.Size > 1)
            {
                float d;
                int n = vs.Size - 2;
                while (n != 0)
                {
                    d = vs[n].Dist;
                    if (d > s)
                    {
                        break;
                    }
                    vs.RemoveLast();
                    s -= d;
                    --n;
                }
                if (vs.Size < 2)
                {
                    vs.RemoveAll();
                }
                else
                {
                    n = vs.Size - 1;
                    T prev = vs[n - 1];
                    T last = vs[n];
                    d = (prev.Dist - s) / prev.Dist;
                    float x = prev.X + (last.X - prev.X) * d;
                    float y = prev.Y + (last.Y - prev.Y) * d;
                    last.X = x;
                    last.Y = y;
                    if (!prev.CalcDist(last))
                    {
                        vs.RemoveLast();
                    }
                    vs.Close(closed != 0);
                }
            }
        }
    }
}
