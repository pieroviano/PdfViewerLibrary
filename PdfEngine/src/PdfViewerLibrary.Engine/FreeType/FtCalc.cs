// Ported from FreeType 2.4.3 src/base/ftcalc.c (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Configuration choice: MSVC on Windows x64 has a 32-bit `long` (FT_SIZEOF_LONG == 4), so ftconfig.h takes the
// `_MSC_VER >= 900` branch: FT_LONG64 is defined with FT_INT64 = __int64 (FT_CONFIG_OPTION_FORCE_INT64 is undefined and
// MSVC does not define __STDC__). The FT_LONG64 code paths of ftcalc.c are therefore ported (FT_MulDiv, FT_MulFix,
// FT_DivFix, ft_corner_orientation via 64-bit products); the portable 32-bit fallback (ft_multo64/ft_div64by32) is not
// compiled by that configuration and is left out. FT_MULFIX_ASSEMBLER/FT_MULFIX_INLINED are not defined for MSVC.
// TT_USE_BYTECODE_INTERPRETER is on in the default build, so FT_MulDiv_No_Round is present.
// FT_Long is int: operands and results wrap at 32 bits like the C code (negating int.MinValue stays int.MinValue).
using System;

namespace PdfViewerLibrary.Engine.FreeType
{
    public static class FtCalc
    {
        /// <summary>FT_RoundFix.</summary>
        public static int FT_RoundFix(int a)
        {
            unchecked { return (a >= 0) ? (a + 0x8000) & ~0xFFFF : -((-a + 0x8000) & ~0xFFFF); }
        }

        /// <summary>FT_CeilFix.</summary>
        public static int FT_CeilFix(int a)
        {
            unchecked { return (a >= 0) ? (a + 0xFFFF) & ~0xFFFF : -((-a + 0xFFFF) & ~0xFFFF); }
        }

        /// <summary>FT_FloorFix.</summary>
        public static int FT_FloorFix(int a)
        {
            unchecked { return (a >= 0) ? a & ~0xFFFF : -((-a) & ~0xFFFF); }
        }

        /// <summary>FT_Sqrt32 (only compiled with FT_CONFIG_OPTION_OLD_INTERNALS in 2.4.3; kept for the callers that need it).</summary>
        public static int FT_Sqrt32(int x)
        {
            unchecked
            {
                uint root = 0, mask = 0x40000000u, val = (uint)x;
                do
                {
                    uint newroot = root + mask;
                    if (newroot <= val)
                    {
                        val -= newroot;
                        root = newroot + mask;
                    }
                    root >>= 1;
                    mask >>= 2;
                } while (mask != 0);
                return (int)root;
            }
        }

        /// <summary>FT_MulDiv: (a*b + c/2) / c rounded, with the sign of a*b/c; 0x7FFFFFFF (signed) when c == 0.</summary>
        public static int FT_MulDiv(int a, int b, int c)
        {
            unchecked
            {
                int s = 1;
                if (a < 0) { a = -a; s = -1; }
                if (b < 0) { b = -b; s = -s; }
                if (c < 0) { c = -c; s = -s; }
                int d = (int)(c > 0 ? ((long)a * b + (c >> 1)) / c : 0x7FFFFFFFL);
                return (s > 0) ? d : -d;
            }
        }

        /// <summary>FT_MulDiv_No_Round: (a*b) / c truncated.</summary>
        public static int FT_MulDiv_No_Round(int a, int b, int c)
        {
            unchecked
            {
                int s = 1;
                if (a < 0) { a = -a; s = -1; }
                if (b < 0) { b = -b; s = -s; }
                if (c < 0) { c = -c; s = -s; }
                int d = (int)(c > 0 ? (long)a * b / c : 0x7FFFFFFFL);
                return (s > 0) ? d : -d;
            }
        }

        /// <summary>FT_MulFix: (a*b + 0x8000) >> 16 on magnitudes, sign restored.</summary>
        public static int FT_MulFix(int a, int b)
        {
            unchecked
            {
                int s = 1;
                if (a < 0) { a = -a; s = -1; }
                if (b < 0) { b = -b; s = -s; }
                int c = (int)(((long)a * b + 0x8000L) >> 16);
                return (s > 0) ? c : -c;
            }
        }

        /// <summary>FT_DivFix: (a &lt;&lt; 16) / b rounded; 0x7FFFFFFF (signed) when b == 0.</summary>
        public static int FT_DivFix(int a, int b)
        {
            unchecked
            {
                int s = 1;
                if (a < 0) { a = -a; s = -1; }
                if (b < 0) { b = -b; s = -s; }
                uint q;
                if (b == 0)
                    q = 0x7FFFFFFFu;
                else
                    q = (uint)((((long)a << 16) + (b >> 1)) / b);
                return s < 0 ? -(int)q : (int)q;
            }
        }

        /// <summary>FT_Matrix_Multiply: b = a * b.</summary>
        public static void FT_Matrix_Multiply(ref FtMatrix a, ref FtMatrix b)
        {
            unchecked
            {
                int xx = FT_MulFix(a.Xx, b.Xx) + FT_MulFix(a.Xy, b.Yx);
                int xy = FT_MulFix(a.Xx, b.Xy) + FT_MulFix(a.Xy, b.Yy);
                int yx = FT_MulFix(a.Yx, b.Xx) + FT_MulFix(a.Yy, b.Yx);
                int yy = FT_MulFix(a.Yx, b.Xy) + FT_MulFix(a.Yy, b.Yy);
                b.Xx = xx; b.Xy = xy;
                b.Yx = yx; b.Yy = yy;
            }
        }

        /// <summary>FT_Matrix_Invert: returns FtErr.Ok or FtErr.Invalid_Argument when singular.</summary>
        public static int FT_Matrix_Invert(ref FtMatrix matrix)
        {
            unchecked
            {
                int delta = FT_MulFix(matrix.Xx, matrix.Yy) - FT_MulFix(matrix.Xy, matrix.Yx);
                if (delta == 0) return FtErr.Invalid_Argument;
                matrix.Xy = -FT_DivFix(matrix.Xy, delta);
                matrix.Yx = -FT_DivFix(matrix.Yx, delta);
                int xx = matrix.Xx, yy = matrix.Yy;
                matrix.Xx = FT_DivFix(yy, delta);
                matrix.Yy = FT_DivFix(xx, delta);
                return FtErr.Ok;
            }
        }

        /// <summary>FT_Matrix_Multiply_Scaled: b = a * b with the product divided by 0x10000 * scaling.</summary>
        public static void FT_Matrix_Multiply_Scaled(ref FtMatrix a, ref FtMatrix b, int scaling)
        {
            unchecked
            {
                int val = 0x10000 * scaling;
                int xx = FT_MulDiv(a.Xx, b.Xx, val) + FT_MulDiv(a.Xy, b.Yx, val);
                int xy = FT_MulDiv(a.Xx, b.Xy, val) + FT_MulDiv(a.Xy, b.Yy, val);
                int yx = FT_MulDiv(a.Yx, b.Xx, val) + FT_MulDiv(a.Yy, b.Yx, val);
                int yy = FT_MulDiv(a.Yx, b.Xy, val) + FT_MulDiv(a.Yy, b.Yy, val);
                b.Xx = xx; b.Xy = xy;
                b.Yx = yx; b.Yy = yy;
            }
        }

        /// <summary>FT_Vector_Transform (ftoutln.c): vector = matrix * vector with FT_MulFix.</summary>
        public static void FT_Vector_Transform(ref FtVector vector, ref FtMatrix matrix)
        {
            unchecked
            {
                int xz = FT_MulFix(vector.X, matrix.Xx) + FT_MulFix(vector.Y, matrix.Xy);
                int yz = FT_MulFix(vector.X, matrix.Yx) + FT_MulFix(vector.Y, matrix.Yy);
                vector.X = xz;
                vector.Y = yz;
            }
        }

        /// <summary>FT_Vector_Transform_Scaled.</summary>
        public static void FT_Vector_Transform_Scaled(ref FtVector vector, ref FtMatrix matrix, int scaling)
        {
            unchecked
            {
                int val = 0x10000 * scaling;
                int xz = FT_MulDiv(vector.X, matrix.Xx, val) + FT_MulDiv(vector.Y, matrix.Xy, val);
                int yz = FT_MulDiv(vector.X, matrix.Yx, val) + FT_MulDiv(vector.Y, matrix.Yy, val);
                vector.X = xz;
                vector.Y = yz;
            }
        }

        /// <summary>FT_SqrtFixed: square root of a 16.16 value (result 16.16 of x/2^16... as the C code).</summary>
        public static int FT_SqrtFixed(int x)
        {
            unchecked
            {
                uint root = 0;
                if (x > 0)
                {
                    uint remHi = 0, remLo = (uint)x;
                    int count = 24;
                    do
                    {
                        remHi = (remHi << 2) | (remLo >> 30);
                        remLo <<= 2;
                        root <<= 1;
                        uint testDiv = (root << 1) + 1;
                        if (remHi >= testDiv)
                        {
                            remHi -= testDiv;
                            root += 1;
                        }
                    } while (--count != 0);
                }
                return (int)root;
            }
        }

        /// <summary>ft_corner_orientation: sign (+1/0/-1) of the cross product of in and out.</summary>
        public static int ft_corner_orientation(int inX, int inY, int outX, int outY)
        {
            unchecked
            {
                int result;
                if (inY == 0)
                    result = inX >= 0 ? outY : -outY;
                else if (inX == 0)
                    result = inY >= 0 ? -outX : outX;
                else if (outY == 0)
                    result = outX >= 0 ? inY : -inY;
                else if (outX == 0)
                    result = outY >= 0 ? -inX : inX;
                else
                {
                    long delta = (long)inX * outY - (long)inY * outX;
                    result = delta == 0 ? 0 : 1 - 2 * (delta < 0 ? 1 : 0);
                }
                return result;
            }
        }

        /// <summary>ft_corner_is_flat: 1 when the corner between in and out is (nearly) flat, else 0.</summary>
        public static int ft_corner_is_flat(int inX, int inY, int outX, int outY)
        {
            unchecked
            {
                int ax = inX, ay = inY;
                if (ax < 0) ax = -ax;
                if (ay < 0) ay = -ay;
                int dIn = ax + ay;

                ax = outX;
                if (ax < 0) ax = -ax;
                ay = outY;
                if (ay < 0) ay = -ay;
                int dOut = ax + ay;

                ax = outX + inX;
                if (ax < 0) ax = -ax;
                ay = outY + inY;
                if (ay < 0) ay = -ay;
                int dCorner = ax + ay;

                return (dIn + dOut - dCorner) < (dCorner >> 4) ? 1 : 0;
            }
        }
    }
}
