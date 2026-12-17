// Port of: agg_basics.h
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
    /// <summary>Constants and path command helpers (agg_basics.h).</summary>
    public static class AggBasics
    {
        public const int CoverShift = 8;
        public const int CoverSize = 1 << CoverShift;
        public const int CoverMask = CoverSize - 1;
        public const int CoverNone = 0;
        public const int CoverFull = CoverMask;

        /// <summary>FXSYS_PI of PDFium (a float).</summary>
        public const float Pi = 3.1415926535897932384626433832795f;

        public const uint PathCmdStop = 0;
        public const uint PathCmdMoveTo = 1;
        public const uint PathCmdLineTo = 2;
        public const uint PathCmdCurve3 = 3;
        public const uint PathCmdCurve4 = 4;
        public const uint PathCmdCurveN = 5;
        public const uint PathCmdCatrom = 6;
        public const uint PathCmdUbspline = 7;
        public const uint PathCmdEndPoly = 0x0F;
        public const uint PathCmdMask = 0x0F;

        public const uint PathFlagsNone = 0;
        public const uint PathFlagsCcw = 0x10;
        public const uint PathFlagsCw = 0x20;
        public const uint PathFlagsClose = 0x40;
        public const uint PathFlagsJr = 0x80;
        public const uint PathFlagsMask = 0xF0;

        public static bool IsVertex(uint c)
        {
            c &= ~PathFlagsJr;
            return c >= PathCmdMoveTo && c < PathCmdEndPoly;
        }

        public static bool IsDrawing(uint c)
        {
            c &= ~PathFlagsJr;
            return c >= PathCmdLineTo && c < PathCmdEndPoly;
        }

        public static bool IsStop(uint c)
        {
            c &= ~PathFlagsJr;
            return c == PathCmdStop;
        }

        public static bool IsMoveTo(uint c)
        {
            c &= ~PathFlagsJr;
            return c == PathCmdMoveTo;
        }

        public static bool IsLineTo(uint c)
        {
            c &= ~PathFlagsJr;
            return c == PathCmdLineTo;
        }

        public static bool IsCurve(uint c)
        {
            c &= ~PathFlagsJr;
            return c == PathCmdCurve3 || c == PathCmdCurve4;
        }

        public static bool IsCurve3(uint c)
        {
            c &= ~PathFlagsJr;
            return c == PathCmdCurve3;
        }

        public static bool IsCurve4(uint c)
        {
            c &= ~PathFlagsJr;
            return c == PathCmdCurve4;
        }

        public static bool IsEndPoly(uint c)
        {
            c &= ~PathFlagsJr;
            return (c & PathCmdMask) == PathCmdEndPoly;
        }

        public static bool IsClose(uint c)
        {
            c &= ~PathFlagsJr;
            return (c & ~(PathFlagsCw | PathFlagsCcw)) == (PathCmdEndPoly | PathFlagsClose);
        }

        public static bool IsNextPoly(uint c)
        {
            c &= ~PathFlagsJr;
            return IsStop(c) || IsMoveTo(c) || IsEndPoly(c);
        }

        public static bool IsCw(uint c)
        {
            c &= ~PathFlagsJr;
            return (c & PathFlagsCw) != 0;
        }

        public static bool IsCcw(uint c)
        {
            c &= ~PathFlagsJr;
            return (c & PathFlagsCcw) != 0;
        }

        public static bool IsOriented(uint c)
        {
            c &= ~PathFlagsJr;
            return (c & (PathFlagsCw | PathFlagsCcw)) != 0;
        }

        public static bool IsClosed(uint c)
        {
            c &= ~PathFlagsJr;
            return (c & PathFlagsClose) != 0;
        }

        public static uint GetCloseFlag(uint c)
        {
            c &= ~PathFlagsJr;
            return c & PathFlagsClose;
        }

        public static uint ClearOrientation(uint c)
        {
            c &= ~PathFlagsJr;
            return c & ~(PathFlagsCw | PathFlagsCcw);
        }

        public static uint GetOrientation(uint c)
        {
            c &= ~PathFlagsJr;
            return c & (PathFlagsCw | PathFlagsCcw);
        }

        public static uint SetOrientation(uint c, uint o)
        {
            c &= ~PathFlagsJr;
            return ClearOrientation(c) | o;
        }

        /// <summary>
        /// PDFium's saturated_cast&lt;int&gt;(float): saturates on overflow, NaN becomes 0.
        /// </summary>
        public static int SaturatedCastInt(float v)
        {
            if (float.IsNaN(v))
            {
                return 0;
            }
            if (v >= 2147483648f)
            {
                return int.MaxValue;
            }
            if (v <= -2147483648f)
            {
                return int.MinValue;
            }
            return (int)v;
        }
    }

    /// <summary>rect_base&lt;int&gt;.</summary>
    public struct RectInt
    {
        public int X1, Y1, X2, Y2;

        public RectInt(int x1, int y1, int x2, int y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }

        public void Normalize()
        {
            int t;
            if (X1 > X2)
            {
                t = X1;
                X1 = X2;
                X2 = t;
            }
            if (Y1 > Y2)
            {
                t = Y1;
                Y1 = Y2;
                Y2 = t;
            }
        }

        public bool Clip(RectInt r)
        {
            if (X2 > r.X2) X2 = r.X2;
            if (Y2 > r.Y2) Y2 = r.Y2;
            if (X1 < r.X1) X1 = r.X1;
            if (Y1 < r.Y1) Y1 = r.Y1;
            return X1 <= X2 && Y1 <= Y2;
        }

        public bool IsValid()
        {
            return X1 <= X2 && Y1 <= Y2;
        }

        public static RectInt Intersect(RectInt r1, RectInt r2)
        {
            RectInt r = r1;
            if (r.X2 > r2.X2) r.X2 = r2.X2;
            if (r.Y2 > r2.Y2) r.Y2 = r2.Y2;
            if (r.X1 < r2.X1) r.X1 = r2.X1;
            if (r.Y1 < r2.Y1) r.Y1 = r2.Y1;
            return r;
        }

        public static RectInt Unite(RectInt r1, RectInt r2)
        {
            RectInt r = r1;
            if (r.X2 < r2.X2) r.X2 = r2.X2;
            if (r.Y2 < r2.Y2) r.Y2 = r2.Y2;
            if (r.X1 > r2.X1) r.X1 = r2.X1;
            if (r.Y1 > r2.Y1) r.Y1 = r2.Y1;
            return r;
        }
    }

    /// <summary>rect_base&lt;float&gt; (rect_d).</summary>
    public struct RectFloat
    {
        public float X1, Y1, X2, Y2;

        public RectFloat(float x1, float y1, float x2, float y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }

        public void Normalize()
        {
            float t;
            if (X1 > X2)
            {
                t = X1;
                X1 = X2;
                X2 = t;
            }
            if (Y1 > Y2)
            {
                t = Y1;
                Y1 = Y2;
                Y2 = t;
            }
        }

        public bool Clip(RectFloat r)
        {
            if (X2 > r.X2) X2 = r.X2;
            if (Y2 > r.Y2) Y2 = r.Y2;
            if (X1 < r.X1) X1 = r.X1;
            if (Y1 < r.Y1) Y1 = r.Y1;
            return X1 <= X2 && Y1 <= Y2;
        }

        public bool IsValid()
        {
            return X1 <= X2 && Y1 <= Y2;
        }

        public static RectFloat Intersect(RectFloat r1, RectFloat r2)
        {
            RectFloat r = r1;
            if (r.X2 > r2.X2) r.X2 = r2.X2;
            if (r.Y2 > r2.Y2) r.Y2 = r2.Y2;
            if (r.X1 < r2.X1) r.X1 = r2.X1;
            if (r.Y1 < r2.Y1) r.Y1 = r2.Y1;
            return r;
        }

        public static RectFloat Unite(RectFloat r1, RectFloat r2)
        {
            RectFloat r = r1;
            if (r.X2 < r2.X2) r.X2 = r2.X2;
            if (r.Y2 < r2.Y2) r.Y2 = r2.Y2;
            if (r.X1 > r2.X1) r.X1 = r2.X1;
            if (r.Y1 > r2.Y1) r.Y1 = r2.Y1;
            return r;
        }
    }

    /// <summary>point_type: a point with a flag.</summary>
    public struct PointType
    {
        public float X, Y;
        public uint Flag;

        public PointType(float x, float y, uint flag = 0)
        {
            X = x;
            Y = y;
            Flag = flag;
        }
    }

    /// <summary>vertex_type: a point with a path command.</summary>
    public struct VertexType
    {
        public float X, Y;
        public uint Cmd;

        public VertexType(float x, float y, uint cmd)
        {
            X = x;
            Y = y;
            Cmd = cmd;
        }
    }

    /// <summary>
    /// The vertex source protocol shared by path_storage, curves and the converters
    /// (rewind / vertex in AGG).
    /// </summary>
    public interface IVertexSource
    {
        void Rewind(uint pathId);

        /// <summary>Returns a path command; x and y are meaningful only for vertex commands.</summary>
        uint Vertex(out float x, out float y);
    }

    /// <summary>
    /// Minimal affine matrix, the part of PDFium's CFX_Matrix that the AGG layer uses
    /// (x' = a*x + c*y + e, y' = b*x + d*y + f).
    /// </summary>
    public sealed class AggMatrix
    {
        public readonly float A, B, C, D, E, F;

        public AggMatrix(float a, float b, float c, float d, float e, float f)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            F = f;
        }

        public void Transform(float x, float y, out float ox, out float oy)
        {
            ox = A * x + C * y + E;
            oy = B * x + D * y + F;
        }

        /// <summary>CFX_Matrix::GetXUnit.</summary>
        public float GetXUnit()
        {
            if (B == 0) return A > 0 ? A : -A;
            if (A == 0) return B > 0 ? B : -B;
            return (float)Math.Sqrt((double)A * A + (double)B * B);
        }

        /// <summary>CFX_Matrix::GetYUnit.</summary>
        public float GetYUnit()
        {
            if (C == 0) return D > 0 ? D : -D;
            if (D == 0) return C > 0 ? C : -C;
            return (float)Math.Sqrt((double)C * C + (double)D * D);
        }
    }
}
