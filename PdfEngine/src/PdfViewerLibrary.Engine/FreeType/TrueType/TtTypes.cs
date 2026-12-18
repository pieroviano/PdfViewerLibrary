// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttobjs.h (TT_GraphicsState, TT_DefRecord, TT_Size_Metrics,
// TT_CodeRange), src/truetype/ttinterp.h (TT_CallRec), include/freetype/internal/tttypes.h (TT_GlyphZoneRec, TT_Table),
// include/freetype/freetype.h (FT_LOAD_*), src/truetype/tterrors.h / sferrors.h / fterrdef.h (error codes).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// FT_Long / FT_ULong / FT_Pos / FT_F26Dot6 / FT_Fixed are 32-bit (Windows x64, LLP64) like in the shared FreeType base.
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    /// <summary>FT_LOAD_* flags (freetype.h).</summary>
    public static class FtLoad
    {
        public const int Default = 0x0;
        public const int NoScale = 0x1;
        public const int NoHinting = 0x2;
        public const int Render = 0x4;
        public const int NoBitmap = 0x8;
        public const int VerticalLayout = 0x10;
        public const int ForceAutohint = 0x20;
        public const int CropBitmap = 0x40;
        public const int Pedantic = 0x80;
        public const int IgnoreGlobalAdvanceWidth = 0x200;
        public const int NoRecurse = 0x400;
        public const int IgnoreTransform = 0x800;
        public const int Monochrome = 0x1000;
        public const int LinearDesign = 0x2000;
        public const int SbitsOnly = 0x4000;
        public const int NoAutohint = 0x8000;

        public const int TargetNormal = 0 << 16;
        public const int TargetLight = 1 << 16;
        public const int TargetMono = 2 << 16;
        public const int TargetLcd = 3 << 16;
        public const int TargetLcdV = 4 << 16;

        /// <summary>FT_LOAD_TARGET_MODE.</summary>
        public static int TargetMode(int flags) { return (flags >> 16) & 15; }
    }

    /// <summary>FT_Glyph_Format of a loaded glyph.</summary>
    public enum FtGlyphFormat
    {
        None = 0,
        Composite = 0x636F6D70,
        Bitmap = 0x62697473,
        Outline = 0x6F75746C,
    }

    /// <summary>Error codes of the TrueType and SFNT drivers that are not in <see cref="FtErr"/> (fterrdef.h; module errors are off).</summary>
    public static class TtErr
    {
        public const int Invalid_Stream_Seek = 0x52;
        public const int Invalid_Stream_Operation = 0x55;
        public const int Horiz_Header_Missing = 0x8F;
        public const int Locations_Missing = 0x90;
        public const int Name_Table_Missing = 0x91;
        public const int CMap_Table_Missing = 0x92;
        public const int Hmtx_Table_Missing = 0x93;
        public const int Post_Table_Missing = 0x94;
        public const int Could_Not_Find_Context = 0x99;
    }

    /// <summary>TT_GraphicsState (UNPATENTED_HINTING is off, so no both_x_axis).</summary>
    internal struct TtGraphicsState
    {
        public ushort Rp0, Rp1, Rp2;
        public short DualX, DualY, ProjX, ProjY, FreeX, FreeY;
        public int Loop;
        public int MinimumDistance;
        public int RoundState;
        public bool AutoFlip;
        public int ControlValueCutin;
        public int SingleWidthCutin;
        public int SingleWidthValue;
        public short DeltaBase;
        public short DeltaShift;
        public byte InstructControl;
        public bool ScanControl;
        public int ScanType;
        public ushort Gep0, Gep1, Gep2;

        /// <summary>tt_default_graphics_state.</summary>
        public static TtGraphicsState Default()
        {
            var gs = new TtGraphicsState();
            gs.DualX = 0x4000; gs.ProjX = 0x4000; gs.FreeX = 0x4000;
            gs.Loop = 1;
            gs.MinimumDistance = 64;
            gs.RoundState = 1;
            gs.AutoFlip = true;
            gs.ControlValueCutin = 68;
            gs.DeltaBase = 9;
            gs.DeltaShift = 3;
            gs.Gep0 = 1; gs.Gep1 = 1; gs.Gep2 = 1;
            return gs;
        }
    }

    /// <summary>TT_GlyphZoneRec. Arrays are private copies of the loader's slice; <see cref="Contours"/> keeps absolute indices.</summary>
    internal sealed class TtZone
    {
        public int NPoints;
        public int NContours;
        public FtVector[] Org, Cur, Orus;
        public byte[] Tags;
        public ushort[] Contours;
        public int FirstPoint;

        public TtZone() { Org = new FtVector[0]; Cur = new FtVector[0]; Orus = new FtVector[0]; Tags = new byte[0]; Contours = new ushort[0]; }

        /// <summary>tt_glyphzone_new.</summary>
        public static TtZone New(int maxPoints, int maxContours)
        {
            var z = new TtZone();
            z.Org = new FtVector[maxPoints];
            z.Cur = new FtVector[maxPoints];
            z.Orus = new FtVector[maxPoints];
            z.Tags = new byte[maxPoints];
            z.Contours = new ushort[maxContours];
            return z;
        }
    }

    /// <summary>TT_DefRecord.</summary>
    internal struct TtDefRecord
    {
        public int Range;
        public int Start;
        public uint Opc;
        public bool Active;
    }

    /// <summary>TT_CallRec.</summary>
    internal struct TtCallRec
    {
        public int CallerRange;
        public int CallerIP;
        public int CurCount;
        public int CurRestart;
    }

    /// <summary>TT_CodeRange.</summary>
    internal struct TtCodeRange
    {
        public byte[] Base;
        public int Size;
    }

    /// <summary>TT_Size_Metrics.</summary>
    internal struct TtSizeMetrics
    {
        public int XRatio, YRatio;
        public ushort Ppem;
        public int Ratio;
        public int Scale;
        public bool Valid, Rotated, Stretched;
    }

    /// <summary>TT_Table (table directory entry).</summary>
    internal struct TtTable
    {
        public uint Tag, CheckSum, Offset, Length;
    }

    /// <summary>TT_MaxProfile.</summary>
    internal struct TtMaxProfile
    {
        public int Version;
        public ushort NumGlyphs;
        public ushort MaxPoints, MaxContours, MaxCompositePoints, MaxCompositeContours, MaxZones, MaxTwilightPoints,
            MaxStorage, MaxFunctionDefs, MaxInstructionDefs, MaxStackElements, MaxSizeOfInstructions,
            MaxComponentElements, MaxComponentDepth;
    }
}
