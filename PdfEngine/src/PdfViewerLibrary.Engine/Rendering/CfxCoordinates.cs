// Port of: core/fxcrt/fx_coordinates.h, core/fxcrt/fx_coordinates.cpp (and FXSYS_roundf of fx_system.cpp)
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
using System;
using PdfViewerLibrary.Engine.Rendering.Agg;

namespace PdfViewerLibrary.Engine.Rendering
{
    /// <summary>CFX_PointF.</summary>
    public struct CfxPointF : IEquatable<CfxPointF>
    {
        public float X;
        public float Y;

        public CfxPointF(float x, float y)
        {
            X = x;
            Y = y;
        }

        public static CfxPointF operator +(CfxPointF a, CfxPointF b) { return new CfxPointF(a.X + b.X, a.Y + b.Y); }
        public static CfxPointF operator -(CfxPointF a, CfxPointF b) { return new CfxPointF(a.X - b.X, a.Y - b.Y); }
        public static CfxPointF operator *(float f, CfxPointF p) { return new CfxPointF(f * p.X, f * p.Y); }
        public static bool operator ==(CfxPointF a, CfxPointF b) { return a.X == b.X && a.Y == b.Y; }
        public static bool operator !=(CfxPointF a, CfxPointF b) { return !(a == b); }
        public bool Equals(CfxPointF other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxPointF && this == (CfxPointF)obj; }
        public override int GetHashCode() { return X.GetHashCode() * 31 + Y.GetHashCode(); }
        public override string ToString() { return "(" + X + ", " + Y + ")"; }
    }

    /// <summary>CFX_Point (int32 coordinates).</summary>
    public struct CfxPoint : IEquatable<CfxPoint>
    {
        public int X;
        public int Y;

        public CfxPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public static CfxPoint operator +(CfxPoint a, CfxPoint b) { return new CfxPoint(a.X + b.X, a.Y + b.Y); }
        public static CfxPoint operator -(CfxPoint a, CfxPoint b) { return new CfxPoint(a.X - b.X, a.Y - b.Y); }
        public static bool operator ==(CfxPoint a, CfxPoint b) { return a.X == b.X && a.Y == b.Y; }
        public static bool operator !=(CfxPoint a, CfxPoint b) { return !(a == b); }
        public bool Equals(CfxPoint other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxPoint && this == (CfxPoint)obj; }
        public override int GetHashCode() { return X * 31 + Y; }
    }

    /// <summary>CFX_Size (int32).</summary>
    public struct CfxSize : IEquatable<CfxSize>
    {
        public int Width;
        public int Height;

        public CfxSize(int width, int height)
        {
            Width = width;
            Height = height;
        }

        public static bool operator ==(CfxSize a, CfxSize b) { return a.Width == b.Width && a.Height == b.Height; }
        public static bool operator !=(CfxSize a, CfxSize b) { return !(a == b); }
        public bool Equals(CfxSize other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxSize && this == (CfxSize)obj; }
        public override int GetHashCode() { return Width * 31 + Height; }
    }

    /// <summary>CFX_SizeF.</summary>
    public struct CfxSizeF : IEquatable<CfxSizeF>
    {
        public float Width;
        public float Height;

        public CfxSizeF(float width, float height)
        {
            Width = width;
            Height = height;
        }

        public static bool operator ==(CfxSizeF a, CfxSizeF b) { return a.Width == b.Width && a.Height == b.Height; }
        public static bool operator !=(CfxSizeF a, CfxSizeF b) { return !(a == b); }
        public bool Equals(CfxSizeF other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxSizeF && this == (CfxSizeF)obj; }
        public override int GetHashCode() { return Width.GetHashCode() * 31 + Height.GetHashCode(); }
    }

    /// <summary>CFX_VectorF.</summary>
    public struct CfxVectorF
    {
        public float X;
        public float Y;

        public CfxVectorF(float x, float y)
        {
            X = x;
            Y = y;
        }

        public CfxVectorF(CfxPointF point1, CfxPointF point2)
        {
            X = point2.X - point1.X;
            Y = point2.Y - point1.Y;
        }

        public float Length()
        {
            return CfxMath.Hypot(X, Y);
        }

        public void Normalize()
        {
            float len = Length();
            if (len < 0.0001f)
            {
                return;
            }
            X /= len;
            Y /= len;
        }
    }

    /// <summary>Small numeric helpers (hypotf, FXSYS_roundf, saturated_cast).</summary>
    public static class CfxMath
    {
        public static float Hypot(float x, float y)
        {
            return (float)Math.Sqrt((double)x * x + (double)y * y);
        }

        /// <summary>FXSYS_roundf: NaN gives 0, saturates, rounds half away from zero.</summary>
        public static int RoundF(float f)
        {
            if (float.IsNaN(f)) return 0;
            if (f < -2147483648.0f) return int.MinValue;
            if (f >= 2147483648.0f) return int.MaxValue;
            return (int)Math.Round((double)f, MidpointRounding.AwayFromZero);
        }

        /// <summary>FXSYS_round: NaN gives 0, saturates, rounds half away from zero.</summary>
        public static int Round(double d)
        {
            if (double.IsNaN(d)) return 0;
            if (d <= -2147483648.0) return int.MinValue;
            if (d >= 2147483647.0) return int.MaxValue;
            return (int)Math.Round(d, MidpointRounding.AwayFromZero);
        }

        /// <summary>pdfium::saturated_cast&lt;int&gt;(double): NaN gives 0.</summary>
        public static int SaturatedInt(double d)
        {
            if (double.IsNaN(d)) return 0;
            if (d <= -2147483648.0) return int.MinValue;
            if (d >= 2147483647.0) return int.MaxValue;
            return (int)d;
        }
    }

    /// <summary>FX_RECT: integer rectangle with the Y axis running down.</summary>
    public struct FxRect : IEquatable<FxRect>
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public FxRect(int l, int t, int r, int b)
        {
            Left = l;
            Top = t;
            Right = r;
            Bottom = b;
        }

        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
        public bool IsEmpty { get { return Right <= Left || Bottom <= Top; } }

        public bool Valid()
        {
            long w = (long)Right - Left;
            long h = (long)Bottom - Top;
            return w >= int.MinValue && w <= int.MaxValue && h >= int.MinValue && h <= int.MaxValue;
        }

        public void Normalize()
        {
            if (Left > Right)
            {
                int t = Left; Left = Right; Right = t;
            }
            if (Top > Bottom)
            {
                int t = Top; Top = Bottom; Bottom = t;
            }
        }

        public void Intersect(FxRect src)
        {
            src.Normalize();
            Normalize();
            Left = Math.Max(Left, src.Left);
            Top = Math.Max(Top, src.Top);
            Right = Math.Min(Right, src.Right);
            Bottom = Math.Min(Bottom, src.Bottom);
            if (Left > Right || Top > Bottom)
            {
                Left = Top = Right = Bottom = 0;
            }
        }

        public void Intersect(int l, int t, int r, int b)
        {
            Intersect(new FxRect(l, t, r, b));
        }

        public FxRect SwappedClipBox(int width, int height, bool flipX, bool flipY)
        {
            FxRect rect = new FxRect();
            if (flipY)
            {
                rect.Left = height - Top;
                rect.Right = height - Bottom;
            }
            else
            {
                rect.Left = Top;
                rect.Right = Bottom;
            }
            if (flipX)
            {
                rect.Top = width - Left;
                rect.Bottom = width - Right;
            }
            else
            {
                rect.Top = Left;
                rect.Bottom = Right;
            }
            rect.Normalize();
            return rect;
        }

        public void Offset(int dx, int dy)
        {
            Left += dx;
            Right += dx;
            Top += dy;
            Bottom += dy;
        }

        public bool Near(FxRect other, int tolerance)
        {
            return Math.Abs(Left - other.Left) <= tolerance &&
                   Math.Abs(Top - other.Top) <= tolerance &&
                   Math.Abs(Right - other.Right) <= tolerance &&
                   Math.Abs(Bottom - other.Bottom) <= tolerance;
        }

        public bool Contains(int x, int y)
        {
            return x >= Left && x < Right && y >= Top && y < Bottom;
        }

        public static bool operator ==(FxRect a, FxRect b)
        {
            return a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
        }

        public static bool operator !=(FxRect a, FxRect b) { return !(a == b); }
        public bool Equals(FxRect other) { return this == other; }
        public override bool Equals(object obj) { return obj is FxRect && this == (FxRect)obj; }
        public override int GetHashCode() { return ((Left * 31 + Top) * 31 + Right) * 31 + Bottom; }
        public override string ToString() { return "(" + Left + ", " + Top + ", " + Right + ", " + Bottom + ")"; }
    }

    /// <summary>CFX_FloatRect: a rectangle with the Y axis running up (bottom &lt; top).</summary>
    public struct CfxFloatRect : IEquatable<CfxFloatRect>
    {
        public float Left;
        public float Bottom;
        public float Right;
        public float Top;

        public CfxFloatRect(float l, float b, float r, float t)
        {
            Left = l;
            Bottom = b;
            Right = r;
            Top = t;
        }

        /// <summary>The Y axis runs the opposite way in FX_RECT.</summary>
        public CfxFloatRect(FxRect rect)
        {
            Left = rect.Left;
            Bottom = rect.Top;
            Right = rect.Right;
            Top = rect.Bottom;
        }

        public CfxFloatRect(CfxPointF point)
        {
            Left = point.X;
            Bottom = point.Y;
            Right = point.X;
            Top = point.Y;
        }

        public static CfxFloatRect GetBBox(CfxPointF[] points)
        {
            if (points == null || points.Length == 0)
            {
                return new CfxFloatRect();
            }
            float minX = points[0].X, maxX = points[0].X, minY = points[0].Y, maxY = points[0].Y;
            for (int i = 1; i < points.Length; i++)
            {
                minX = Math.Min(minX, points[i].X);
                maxX = Math.Max(maxX, points[i].X);
                minY = Math.Min(minY, points[i].Y);
                maxY = Math.Max(maxY, points[i].Y);
            }
            return new CfxFloatRect(minX, minY, maxX, maxY);
        }

        public float Width { get { return Right - Left; } }
        public float Height { get { return Top - Bottom; } }
        public bool IsEmpty { get { return Left >= Right || Bottom >= Top; } }

        public void Normalize()
        {
            if (Left > Right)
            {
                float t = Left; Left = Right; Right = t;
            }
            if (Bottom > Top)
            {
                float t = Top; Top = Bottom; Bottom = t;
            }
        }

        public bool Contains(CfxPointF point)
        {
            CfxFloatRect n1 = this;
            n1.Normalize();
            return point.X <= n1.Right && point.X >= n1.Left && point.Y <= n1.Top && point.Y >= n1.Bottom;
        }

        public bool Contains(CfxFloatRect other)
        {
            CfxFloatRect n1 = this;
            CfxFloatRect n2 = other;
            n1.Normalize();
            n2.Normalize();
            return n2.Left >= n1.Left && n2.Right <= n1.Right && n2.Bottom >= n1.Bottom && n2.Top <= n1.Top;
        }

        public void Intersect(CfxFloatRect other)
        {
            Normalize();
            other.Normalize();
            Left = Math.Max(Left, other.Left);
            Bottom = Math.Max(Bottom, other.Bottom);
            Right = Math.Min(Right, other.Right);
            Top = Math.Min(Top, other.Top);
            if (Left > Right || Bottom > Top)
            {
                this = new CfxFloatRect();
            }
        }

        public void Union(CfxFloatRect other)
        {
            Normalize();
            other.Normalize();
            Left = Math.Min(Left, other.Left);
            Bottom = Math.Min(Bottom, other.Bottom);
            Right = Math.Max(Right, other.Right);
            Top = Math.Max(Top, other.Top);
        }

        public FxRect GetInnerRect()
        {
            FxRect rect = new FxRect();
            rect.Left = CfxMath.SaturatedInt(Math.Ceiling((double)Left));
            rect.Bottom = CfxMath.SaturatedInt(Math.Floor((double)Top));
            rect.Right = CfxMath.SaturatedInt(Math.Floor((double)Right));
            rect.Top = CfxMath.SaturatedInt(Math.Ceiling((double)Bottom));
            rect.Normalize();
            return rect;
        }

        public FxRect GetOuterRect()
        {
            FxRect rect = new FxRect();
            rect.Left = CfxMath.SaturatedInt(Math.Floor((double)Left));
            rect.Bottom = CfxMath.SaturatedInt(Math.Ceiling((double)Top));
            rect.Right = CfxMath.SaturatedInt(Math.Ceiling((double)Right));
            rect.Top = CfxMath.SaturatedInt(Math.Floor((double)Bottom));
            rect.Normalize();
            return rect;
        }

        /// <summary>
        /// [ceil(left) - 1, floor(right) + 1) by [ceil(top) - 1, floor(bottom) + 1): the extent the replaced engine
        /// gives an upright image (an edge on an integer coordinate is extended by one pixel).
        /// </summary>
        public FxRect GetReferenceRect()
        {
            FxRect rect = new FxRect();
            // Edges within Eps of an integer count as on it (the matrix is float32).
            const double Eps = 5e-5;
            rect.Left = CfxMath.SaturatedInt(Math.Ceiling((double)Left - Eps) - 1);
            rect.Right = CfxMath.SaturatedInt(Math.Floor((double)Right + Eps) + 1);
            rect.Top = CfxMath.SaturatedInt(Math.Ceiling((double)Bottom - Eps) - 1);
            rect.Bottom = CfxMath.SaturatedInt(Math.Floor((double)Top + Eps) + 1);
            rect.Normalize();
            return rect;
        }

        public FxRect GetClosestRect()
        {
            FxRect rect = new FxRect();
            MatchFloatRange(Left, Right, out rect.Left, out rect.Right);
            MatchFloatRange(Bottom, Top, out rect.Top, out rect.Bottom);
            rect.Normalize();
            return rect;
        }

        private static void MatchFloatRange(float f1, float f2, out int i1, out int i2)
        {
            float length = (float)Math.Ceiling((double)(f2 - f1));
            float f1Floor = (float)Math.Floor((double)f1);
            float f1Ceil = (float)Math.Ceiling((double)f1);
            float error1 = f1 - f1Floor + Math.Abs(f2 - f1Floor - length);
            float error2 = f1Ceil - f1 + Math.Abs(f2 - f1Ceil - length);
            float start = error1 > error2 ? f1Ceil : f1Floor;
            double s1 = start;
            double s2 = (float)(start + length);
            // FX_SAFE_INT32 validity: not NaN and within the int range.
            if (!double.IsNaN(s1) && !double.IsNaN(s2) &&
                s1 >= -2147483648.0 && s1 < 2147483648.0 && s2 >= -2147483648.0 && s2 < 2147483648.0)
            {
                i1 = (int)s1;
                i2 = (int)s2;
            }
            else
            {
                i1 = 0;
                i2 = 0;
            }
        }

        public CfxFloatRect GetCenterSquare()
        {
            float width = Width;
            float height = Height;
            float halfWidth = (width > height) ? height / 2 : width / 2;
            float cx = (Left + Right) / 2.0f;
            float cy = (Top + Bottom) / 2.0f;
            return new CfxFloatRect(cx - halfWidth, cy - halfWidth, cx + halfWidth, cy + halfWidth);
        }

        public void UpdateRect(CfxPointF point)
        {
            Left = Math.Min(Left, point.X);
            Bottom = Math.Min(Bottom, point.Y);
            Right = Math.Max(Right, point.X);
            Top = Math.Max(Top, point.Y);
        }

        public void Inflate(float x, float y)
        {
            Inflate(x, y, x, y);
        }

        public void Inflate(float otherLeft, float otherBottom, float otherRight, float otherTop)
        {
            Normalize();
            Left -= otherLeft;
            Bottom -= otherBottom;
            Right += otherRight;
            Top += otherTop;
        }

        public void Inflate(CfxFloatRect rt)
        {
            Inflate(rt.Left, rt.Bottom, rt.Right, rt.Top);
        }

        public void Deflate(float x, float y)
        {
            Deflate(x, y, x, y);
        }

        public void Deflate(float otherLeft, float otherBottom, float otherRight, float otherTop)
        {
            Inflate(-otherLeft, -otherBottom, -otherRight, -otherTop);
        }

        public void Deflate(CfxFloatRect rt)
        {
            Deflate(rt.Left, rt.Bottom, rt.Right, rt.Top);
        }

        public CfxFloatRect GetDeflated(float x, float y)
        {
            if (IsEmpty)
            {
                return new CfxFloatRect();
            }
            CfxFloatRect that = this;
            that.Deflate(x, y);
            that.Normalize();
            return that;
        }

        public void Translate(float e, float f)
        {
            Left += e;
            Right += e;
            Top += f;
            Bottom += f;
        }

        public void Scale(float scale)
        {
            Left *= scale;
            Bottom *= scale;
            Right *= scale;
            Top *= scale;
        }

        public void ScaleFromCenterPoint(float scale)
        {
            float halfWidth = (Right - Left) / 2.0f;
            float halfHeight = (Top - Bottom) / 2.0f;
            float cx = (Left + Right) / 2;
            float cy = (Top + Bottom) / 2;
            Left = cx - halfWidth * scale;
            Bottom = cy - halfHeight * scale;
            Right = cx + halfWidth * scale;
            Top = cy + halfHeight * scale;
        }

        public FxRect ToFxRect()
        {
            return new FxRect(CfxMath.SaturatedInt(Left), CfxMath.SaturatedInt(Top),
                              CfxMath.SaturatedInt(Right), CfxMath.SaturatedInt(Bottom));
        }

        public FxRect ToRoundedFxRect()
        {
            return new FxRect(CfxMath.RoundF(Left), CfxMath.RoundF(Top), CfxMath.RoundF(Right), CfxMath.RoundF(Bottom));
        }

        public static bool operator ==(CfxFloatRect a, CfxFloatRect b)
        {
            return a.Left == b.Left && a.Bottom == b.Bottom && a.Right == b.Right && a.Top == b.Top;
        }

        public static bool operator !=(CfxFloatRect a, CfxFloatRect b) { return !(a == b); }
        public bool Equals(CfxFloatRect other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxFloatRect && this == (CfxFloatRect)obj; }
        public override int GetHashCode() { return ((Left.GetHashCode() * 31 + Bottom.GetHashCode()) * 31 + Right.GetHashCode()) * 31 + Top.GetHashCode(); }
    }

    /// <summary>CFX_RectF: left/top/width/height rectangle.</summary>
    public struct CfxRectF : IEquatable<CfxRectF>
    {
        public float Left;
        public float Top;
        public float Width;
        public float Height;

        public CfxRectF(float left, float top, float width, float height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        public CfxRectF(FxRect that)
        {
            Left = that.Left;
            Top = that.Top;
            Width = that.Width;
            Height = that.Height;
        }

        public float Right { get { return Left + Width; } }
        public float Bottom { get { return Top + Height; } }

        public void Normalize()
        {
            if (Width < 0)
            {
                Left += Width;
                Width = -Width;
            }
            if (Height < 0)
            {
                Top += Height;
                Height = -Height;
            }
        }

        public void Offset(float dx, float dy)
        {
            Left += dx;
            Top += dy;
        }

        public void Inflate(float x, float y)
        {
            Left -= x;
            Width += x * 2;
            Top -= y;
            Height += y * 2;
        }

        public void Inflate(float offLeft, float offTop, float offRight, float offBottom)
        {
            Left -= offLeft;
            Top -= offTop;
            Width += offLeft + offRight;
            Height += offTop + offBottom;
        }

        public void Deflate(float x, float y)
        {
            Left += x;
            Width -= x * 2;
            Top += y;
            Height -= y * 2;
        }

        public void Deflate(float offLeft, float offTop, float offRight, float offBottom)
        {
            Left += offLeft;
            Top += offTop;
            Width -= offLeft + offRight;
            Height -= offTop + offBottom;
        }

        public bool IsEmpty { get { return Width <= 0 || Height <= 0; } }

        public bool IsEmptyWithEpsilon(float epsilon)
        {
            return Width <= epsilon || Height <= epsilon;
        }

        public void Empty()
        {
            Width = Height = 0;
        }

        public bool Contains(CfxPointF p)
        {
            return p.X >= Left && p.X < Left + Width && p.Y >= Top && p.Y < Top + Height;
        }

        public bool Contains(CfxRectF rt)
        {
            return rt.Left >= Left && rt.Right <= Right && rt.Top >= Top && rt.Bottom <= Bottom;
        }

        public CfxSizeF Size { get { return new CfxSizeF(Width, Height); } }
        public CfxPointF TopLeft { get { return new CfxPointF(Left, Top); } }
        public CfxPointF TopRight { get { return new CfxPointF(Left + Width, Top); } }
        public CfxPointF BottomLeft { get { return new CfxPointF(Left, Top + Height); } }
        public CfxPointF BottomRight { get { return new CfxPointF(Left + Width, Top + Height); } }
        public CfxPointF Center { get { return new CfxPointF(Left + Width / 2, Top + Height / 2); } }

        public void Union(float x, float y)
        {
            float r = Right;
            float b = Bottom;
            Left = Math.Min(Left, x);
            Top = Math.Min(Top, y);
            r = Math.Max(r, x);
            b = Math.Max(b, y);
            Width = r - Left;
            Height = b - Top;
        }

        public void Union(CfxRectF rt)
        {
            float r = Right;
            float b = Bottom;
            Left = Math.Min(Left, rt.Left);
            Top = Math.Min(Top, rt.Top);
            r = Math.Max(r, rt.Right);
            b = Math.Max(b, rt.Bottom);
            Width = r - Left;
            Height = b - Top;
        }

        public void Intersect(CfxRectF rt)
        {
            float r = Right;
            float b = Bottom;
            Left = Math.Max(Left, rt.Left);
            Top = Math.Max(Top, rt.Top);
            r = Math.Min(r, rt.Right);
            b = Math.Min(b, rt.Bottom);
            Width = r - Left;
            Height = b - Top;
        }

        public bool IntersectWith(CfxRectF rt)
        {
            CfxRectF rect = rt;
            rect.Intersect(this);
            return !rect.IsEmpty;
        }

        /// <summary>CFX_RectF::ToFloatRect (left, top, right, bottom are passed as CFX_FloatRect's l, b, r, t).</summary>
        public CfxFloatRect ToFloatRect()
        {
            return new CfxFloatRect(Left, Top, Right, Bottom);
        }

        public FxRect GetOuterRect()
        {
            return new FxRect((int)Math.Floor((double)Left), (int)Math.Floor((double)Top),
                              (int)Math.Ceiling((double)Right), (int)Math.Ceiling((double)Bottom));
        }

        public static bool operator ==(CfxRectF a, CfxRectF b)
        {
            return a.Left == b.Left && a.Top == b.Top && a.Width == b.Width && a.Height == b.Height;
        }

        public static bool operator !=(CfxRectF a, CfxRectF b) { return !(a == b); }
        public bool Equals(CfxRectF other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxRectF && this == (CfxRectF)obj; }
        public override int GetHashCode() { return ((Left.GetHashCode() * 31 + Top.GetHashCode()) * 31 + Width.GetHashCode()) * 31 + Height.GetHashCode(); }
    }

    /// <summary>
    /// CFX_Matrix: x' = a*x + c*y + e, y' = b*x + d*y + f. A C# struct zero-initialises, so
    /// use <see cref="Identity"/> where C++ relies on the default constructor.
    /// </summary>
    public struct CfxMatrix : IEquatable<CfxMatrix>
    {
        public float A, B, C, D, E, F;

        public CfxMatrix(float a, float b, float c, float d, float e, float f)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            F = f;
        }

        public static CfxMatrix Identity
        {
            get { return new CfxMatrix(1.0f, 0, 0, 1.0f, 0, 0); }
        }

        public static CfxMatrix operator *(CfxMatrix l, CfxMatrix right)
        {
            return new CfxMatrix(l.A * right.A + l.B * right.C, l.A * right.B + l.B * right.D,
                                 l.C * right.A + l.D * right.C, l.C * right.B + l.D * right.D,
                                 l.E * right.A + l.F * right.C + right.E,
                                 l.E * right.B + l.F * right.D + right.F);
        }

        public static bool operator ==(CfxMatrix x, CfxMatrix y)
        {
            return x.A == y.A && x.B == y.B && x.C == y.C && x.D == y.D && x.E == y.E && x.F == y.F;
        }

        public static bool operator !=(CfxMatrix x, CfxMatrix y) { return !(x == y); }
        public bool Equals(CfxMatrix other) { return this == other; }
        public override bool Equals(object obj) { return obj is CfxMatrix && this == (CfxMatrix)obj; }
        public override int GetHashCode() { return ((((A.GetHashCode() * 31 + B.GetHashCode()) * 31 + C.GetHashCode()) * 31 + D.GetHashCode()) * 31 + E.GetHashCode()) * 31 + F.GetHashCode(); }

        public bool IsIdentity { get { return this == Identity; } }

        public CfxMatrix GetInverse()
        {
            CfxMatrix inverse = Identity;
            float i = A * D - B * C;
            if (Math.Abs(i) == 0)
            {
                return inverse;
            }
            float j = -i;
            inverse.A = D / i;
            inverse.B = B / j;
            inverse.C = C / j;
            inverse.D = A / i;
            inverse.E = (C * F - D * E) / i;
            inverse.F = (A * F - B * E) / j;
            return inverse;
        }

        public bool Is90Rotated()
        {
            return Math.Abs(A * 1000) < Math.Abs(B) && Math.Abs(D * 1000) < Math.Abs(C);
        }

        public bool IsScaled()
        {
            return Math.Abs(B * 1000) < Math.Abs(A) && Math.Abs(C * 1000) < Math.Abs(D);
        }

        public bool WillScale()
        {
            return A != 1.0f || B != 0 || C != 0 || D != 1.0f;
        }

        public void Concat(CfxMatrix right)
        {
            this = this * right;
        }

        public void Translate(float x, float y)
        {
            E += x;
            F += y;
        }

        public void TranslatePrepend(float x, float y)
        {
            E += x * A + y * C;
            F += y * D + x * B;
        }

        public void Scale(float sx, float sy)
        {
            A *= sx;
            B *= sy;
            C *= sx;
            D *= sy;
            E *= sx;
            F *= sy;
        }

        public void Rotate(float radian)
        {
            float cosValue = (float)Math.Cos((double)radian);
            float sinValue = (float)Math.Sin((double)radian);
            Concat(new CfxMatrix(cosValue, sinValue, -sinValue, cosValue, 0, 0));
        }

        public void MatchRect(CfxFloatRect dest, CfxFloatRect src)
        {
            float diff = src.Left - src.Right;
            A = Math.Abs(diff) < 0.001f ? 1 : (dest.Left - dest.Right) / diff;
            diff = src.Bottom - src.Top;
            D = Math.Abs(diff) < 0.001f ? 1 : (dest.Bottom - dest.Top) / diff;
            E = dest.Left - src.Left * A;
            F = dest.Bottom - src.Bottom * D;
            B = 0;
            C = 0;
        }

        public float GetXUnit()
        {
            if (B == 0) return A > 0 ? A : -A;
            if (A == 0) return B > 0 ? B : -B;
            return CfxMath.Hypot(A, B);
        }

        public float GetYUnit()
        {
            if (C == 0) return D > 0 ? D : -D;
            if (D == 0) return C > 0 ? C : -C;
            return CfxMath.Hypot(C, D);
        }

        public CfxFloatRect GetUnitRect()
        {
            return TransformRect(new CfxFloatRect(0f, 0f, 1f, 1f));
        }

        public float TransformXDistance(float dx)
        {
            float fx = A * dx;
            float fy = B * dx;
            return CfxMath.Hypot(fx, fy);
        }

        public float TransformDistance(float distance)
        {
            return distance * (GetXUnit() + GetYUnit()) / 2;
        }

        public CfxPointF Transform(CfxPointF point)
        {
            return new CfxPointF(A * point.X + C * point.Y + E, B * point.X + D * point.Y + F);
        }

        public CfxRectF TransformRect(CfxRectF rect)
        {
            CfxFloatRect r = TransformRect(rect.ToFloatRect());
            return new CfxRectF(r.Left, r.Bottom, r.Width, r.Height);
        }

        public CfxFloatRect TransformRect(CfxFloatRect rect)
        {
            CfxPointF p0 = Transform(new CfxPointF(rect.Left, rect.Top));
            CfxPointF p1 = Transform(new CfxPointF(rect.Left, rect.Bottom));
            CfxPointF p2 = Transform(new CfxPointF(rect.Right, rect.Top));
            CfxPointF p3 = Transform(new CfxPointF(rect.Right, rect.Bottom));
            float newRight = Math.Max(Math.Max(p0.X, p1.X), Math.Max(p2.X, p3.X));
            float newLeft = Math.Min(Math.Min(p0.X, p1.X), Math.Min(p2.X, p3.X));
            float newTop = Math.Max(Math.Max(p0.Y, p1.Y), Math.Max(p2.Y, p3.Y));
            float newBottom = Math.Min(Math.Min(p0.Y, p1.Y), Math.Min(p2.Y, p3.Y));
            return new CfxFloatRect(newLeft, newBottom, newRight, newTop);
        }

        /// <summary>Bridge to the matrix type used by the AGG core.</summary>
        public AggMatrix ToAggMatrix()
        {
            return new AggMatrix(A, B, C, D, E, F);
        }
    }
}
