// Ported from FreeType 2.4.3 (commit a5a32c15):
//   include/freetype/fttypes.h, ftimage.h, freetype.h (FT_Glyph_Metrics, FT_Size_Metrics, FT_Size_Request),
//   fterrdef.h (error codes), internal/ftobjs.h (FT_PIX_*, FT_PAD_*, FT_REQUEST_WIDTH/HEIGHT).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Integer widths: FreeType 2.4.3 built for Windows x64 with MSVC has a 32-bit `long` (LLP64), so FT_Long, FT_ULong,
// FT_Pos, FT_Fixed, FT_F26Dot6, FT_F2Dot14 (as FT_Short stays 16-bit), FT_Angle are all 32-bit here (int / uint) and
// wrap on overflow exactly as the C code does (all arithmetic is in an unchecked context). FT_Int64 (the product
// type of FT_MulFix/FT_MulDiv) is long. FT_Short/FT_UShort are short/ushort.
using System;

namespace PdfViewerLibrary.Engine.FreeType
{
    /// <summary>FT_Vector: FT_Pos (32-bit) coordinates.</summary>
    public struct FtVector
    {
        public int X;
        public int Y;

        public FtVector(int x, int y) { X = x; Y = y; }

        public override string ToString() { return "(" + X + ", " + Y + ")"; }
    }

    /// <summary>FT_BBox.</summary>
    public struct FtBBox
    {
        public int XMin, YMin, XMax, YMax;

        public override string ToString() { return "[" + XMin + ", " + YMin + ", " + XMax + ", " + YMax + "]"; }
    }

    /// <summary>FT_Matrix: 16.16 coefficients.</summary>
    public struct FtMatrix
    {
        public int Xx, Xy, Yx, Yy;

        public FtMatrix(int xx, int xy, int yx, int yy) { Xx = xx; Xy = xy; Yx = yx; Yy = yy; }
    }

    /// <summary>FT_Orientation.</summary>
    public enum FtOrientation
    {
        TrueType = 0,
        PostScript = 1,
        None = 2,
    }

    /// <summary>FT_Glyph_Metrics (26.6 values, or font units when unscaled).</summary>
    public struct FtGlyphMetrics
    {
        public int Width, Height;
        public int HoriBearingX, HoriBearingY, HoriAdvance;
        public int VertBearingX, VertBearingY, VertAdvance;
    }

    /// <summary>FT_Size_Metrics.</summary>
    public struct FtSizeMetrics
    {
        public ushort XPpem, YPpem;
        /// <summary>16.16 font units to 26.6 scale.</summary>
        public int XScale, YScale;
        public int Ascender, Descender, Height, MaxAdvance;
    }

    /// <summary>FT_Size_Request_Type.</summary>
    public enum FtSizeRequestType
    {
        Nominal = 0,
        RealDim = 1,
        BBox = 2,
        Cell = 3,
        Scales = 4,
        Max = 5,
    }

    /// <summary>FT_Size_RequestRec.</summary>
    public struct FtSizeRequest
    {
        public FtSizeRequestType Type;
        public int Width, Height;
        public uint HoriResolution, VertResolution;
    }

    /// <summary>FT_Bitmap pixel modes (FT_Pixel_Mode).</summary>
    public static class FtPixelMode
    {
        public const byte None = 0;
        public const byte Mono = 1;
        public const byte Gray = 2;
        public const byte Gray2 = 3;
        public const byte Gray4 = 4;
        public const byte Lcd = 5;
        public const byte LcdV = 6;
    }

    /// <summary>FT_Bitmap. <see cref="Pitch"/> is signed (negative: bottom-up).</summary>
    public sealed class FtBitmap
    {
        public int Rows;
        public int Width;
        public int Pitch;
        public byte[] Buffer;
        public short NumGrays;
        public byte PixelMode;
        public byte PaletteMode;
    }

    /// <summary>FT_OUTLINE_* flags and FT_CURVE_TAG_* tag values (ftimage.h).</summary>
    public static class FtConst
    {
        public const int OutlineNone = 0x0;
        public const int OutlineOwner = 0x1;
        public const int OutlineEvenOddFill = 0x2;
        public const int OutlineReverseFill = 0x4;
        public const int OutlineIgnoreDropouts = 0x8;
        public const int OutlineSmartDropouts = 0x10;
        public const int OutlineIncludeStubs = 0x20;
        public const int OutlineHighPrecision = 0x100;
        public const int OutlineSinglePass = 0x200;

        public const int OutlineContoursMax = short.MaxValue;
        public const int OutlinePointsMax = short.MaxValue;

        public const int CurveTagOn = 1;
        public const int CurveTagConic = 0;
        public const int CurveTagCubic = 2;
        public const int CurveTagHasScanmode = 4;
        public const int CurveTagTouchX = 8;
        public const int CurveTagTouchY = 16;
        public const int CurveTagTouchBoth = CurveTagTouchX | CurveTagTouchY;

        /// <summary>FT_CURVE_TAG(flag): the curve part of a tag byte.</summary>
        public static int CurveTag(int flag) { return flag & 3; }

        // FT_PIX_FLOOR / ROUND / CEIL and FT_PAD_* (ftobjs.h). 32-bit arithmetic as with a 32-bit long.
        public static int PixFloor(int x) { return x & ~63; }
        public static int PixRound(int x) { return unchecked(x + 32) & ~63; }
        public static int PixCeil(int x) { return unchecked(x + 63) & ~63; }
        public static int PadFloor(int x, int n) { return x & ~(n - 1); }
        public static int PadRound(int x, int n) { return unchecked(x + (n / 2)) & ~(n - 1); }
        public static int PadCeil(int x, int n) { return unchecked(x + (n - 1)) & ~(n - 1); }
    }

    /// <summary>
    /// FreeType error codes (fterrdef.h, FT_Err_* with FT_ERR_BASE 0). 0 means success. Only codes of this base and of
    /// the rasterizers and hinters are listed.
    /// </summary>
    public static class FtErr
    {
        public const int Ok = 0x00;
        public const int Cannot_Open_Resource = 0x01;
        public const int Unknown_File_Format = 0x02;
        public const int Invalid_File_Format = 0x03;
        public const int Invalid_Version = 0x04;
        public const int Lower_Module_Version = 0x05;
        public const int Invalid_Argument = 0x06;
        public const int Unimplemented_Feature = 0x07;
        public const int Invalid_Table = 0x08;
        public const int Invalid_Offset = 0x09;
        public const int Array_Too_Large = 0x0A;
        public const int Invalid_Glyph_Index = 0x10;
        public const int Invalid_Character_Code = 0x11;
        public const int Invalid_Glyph_Format = 0x12;
        public const int Cannot_Render_Glyph = 0x13;
        public const int Invalid_Outline = 0x14;
        public const int Invalid_Composite = 0x15;
        public const int Too_Many_Hints = 0x16;
        public const int Invalid_Pixel_Size = 0x17;
        public const int Invalid_Handle = 0x20;
        public const int Invalid_Library_Handle = 0x21;
        public const int Invalid_Driver_Handle = 0x22;
        public const int Invalid_Face_Handle = 0x23;
        public const int Invalid_Size_Handle = 0x24;
        public const int Invalid_Slot_Handle = 0x25;
        public const int Invalid_CharMap_Handle = 0x26;
        public const int Invalid_Cache_Handle = 0x27;
        public const int Invalid_Stream_Handle = 0x28;
        public const int Too_Many_Drivers = 0x30;
        public const int Too_Many_Extensions = 0x31;
        public const int Out_Of_Memory = 0x40;
        public const int Unlisted_Object = 0x41;
        public const int Raster_Uninitialized = 0x60;
        public const int Raster_Corrupted = 0x61;
        public const int Raster_Overflow = 0x62;
        public const int Raster_Negative_Height = 0x63;
        // TrueType bytecode interpreter errors.
        public const int Invalid_Opcode = 0x80;
        public const int Too_Few_Arguments = 0x81;
        public const int Stack_Overflow = 0x82;
        public const int Code_Overflow = 0x83;
        public const int Bad_Argument = 0x84;
        public const int Divide_By_Zero = 0x85;
        public const int Invalid_Reference = 0x86;
        public const int Debug_OpCode = 0x87;
        public const int ENDF_In_Exec_Stream = 0x88;
        public const int Nested_DEFS = 0x89;
        public const int Invalid_CodeRange = 0x8A;
        public const int Execution_Too_Long = 0x8B;
        public const int Too_Many_Function_Defs = 0x8C;
        public const int Too_Many_Instruction_Defs = 0x8D;
        public const int Table_Missing = 0x8E;
        public const int Invalid_Horiz_Metrics = 0x95;
        public const int Invalid_PPem = 0x97;
        public const int Invalid_Vert_Metrics = 0x98;
        // Type 1 / CFF / PostScript errors.
        public const int Syntax_Error = 0xA0;
        public const int Stack_Underflow = 0xA1;
        public const int Ignore = 0xA2;
        public const int No_Unicode_Glyph_Name = 0xA3;
    }
}
