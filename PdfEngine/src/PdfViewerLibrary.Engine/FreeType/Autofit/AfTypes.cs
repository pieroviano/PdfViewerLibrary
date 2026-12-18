// Ported from FreeType 2.4.3 src/autofit/aftypes.h, afangles.c (af_sort_pos, af_sort_widths), afdummy.c, afindic.c
// (FreeType 2.4.3, commit a5a32c15).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Configuration (include/freetype/config/ftoption.h of 2.4.3, as shipped): AF_CONFIG_OPTION_CJK and
// AF_CONFIG_OPTION_INDIC are defined. There is NO AF_CONFIG_OPTION_USE_WARPER in 2.4.3; the warper is switched on
// only by `#define AF_USE_WARPER` in aftypes.h, which ships as `xxAF_USE_WARPER` (off), so afwarp.c is not compiled and
// is not ported. FT_OPTION_AUTOFIT2 (aflatin2.c) is not defined either, so the script table is
// { dummy, latin, cjk, indic } and AF_SCRIPT_LIST_DEFAULT (2) selects the CJK class for glyphs not covered by any
// script range (this is what the shipped 2.4.3 code does). AF_DEBUG is off (no AF_LOG output, debug dumps left out).
// Integer widths follow the Win64 (LLP64) MSVC build: FT_Pos/FT_Fixed/FT_Long are 32-bit and wrap.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Autofit
{
    /// <summary>Constants of the auto-fitter (aftypes.h, afhints.h, aflatin.h) and of the FT_LOAD_* / FT_RENDER_MODE_* API it reads.</summary>
    public static class AfConst
    {
        public const int DimensionHorz = 0;
        public const int DimensionVert = 1;
        public const int DimensionMax = 2;

        // AF_Direction
        public const int DirNone = 4;
        public const int DirRight = 1;
        public const int DirLeft = -1;
        public const int DirUp = 2;
        public const int DirDown = -2;

        // AF_Flags (point flags)
        public const int FlagNone = 0;
        public const int FlagConic = 1 << 0;
        public const int FlagCubic = 1 << 1;
        public const int FlagControl = FlagConic | FlagCubic;
        public const int FlagExtremaX = 1 << 2;
        public const int FlagExtremaY = 1 << 3;
        public const int FlagRoundX = 1 << 4;
        public const int FlagRoundY = 1 << 5;
        public const int FlagTouchX = 1 << 6;
        public const int FlagTouchY = 1 << 7;
        public const int FlagWeakInterpolation = 1 << 8;
        public const int FlagInflection = 1 << 9;

        // AF_Edge_Flags
        public const int EdgeNormal = 0;
        public const int EdgeRound = 1 << 0;
        public const int EdgeSerif = 1 << 1;
        public const int EdgeDone = 1 << 2;

        // AF_ScalerFlags
        public const int ScalerFlagNoHorizontal = 1;
        public const int ScalerFlagNoVertical = 2;
        public const int ScalerFlagNoAdvance = 4;

        // AF_Script
        public const int ScriptNone = 0;
        public const int ScriptLatin = 1;
        public const int ScriptCjk = 2;
        public const int ScriptIndic = 3;
        public const int ScriptMax = 4;

        // afglobal.c
        public const int ScriptListDefault = 2;
        public const int ScriptListNone = 0x7F;
        public const int Digit = 0x80;

        // aflatin.h
        public const int LatinBlueCapitalTop = 0;
        public const int LatinBlueCapitalBottom = 1;
        public const int LatinBlueSmallFTop = 2;
        public const int LatinBlueSmallTop = 3;
        public const int LatinBlueSmallBottom = 4;
        public const int LatinBlueSmallMinor = 5;
        public const int LatinBlueMax = 6;
        public const int LatinMaxWidths = 16;
        public const int LatinBlueActive = 1 << 0;
        public const int LatinBlueTop = 1 << 1;
        public const int LatinBlueAdjustment = 1 << 2;
        public const int LatinHintsHorzSnap = 1 << 0;
        public const int LatinHintsVertSnap = 1 << 1;
        public const int LatinHintsStemAdjust = 1 << 2;
        public const int LatinHintsMono = 1 << 3;

        // FT_Render_Mode
        public const int RenderModeNormal = 0;
        public const int RenderModeLight = 1;
        public const int RenderModeMono = 2;
        public const int RenderModeLcd = 3;
        public const int RenderModeLcdV = 4;

        // FT_LOAD_* (freetype.h)
        public const int LoadDefault = 0x0;
        public const int LoadNoScale = 0x1;
        public const int LoadNoHinting = 0x2;
        public const int LoadRender = 0x4;
        public const int LoadNoBitmap = 0x8;
        public const int LoadVerticalLayout = 0x10;
        public const int LoadForceAutohint = 0x20;
        public const int LoadCropBitmap = 0x40;
        public const int LoadPedantic = 0x80;
        public const int LoadNoRecurse = 0x400;
        public const int LoadIgnoreTransform = 0x800;
        public const int LoadMonochrome = 0x1000;
        public const int LoadLinearDesign = 0x2000;
        public const int LoadNoAutohint = 0x8000;
        public const int LoadTargetNormal = RenderModeNormal << 16;
        public const int LoadTargetLight = RenderModeLight << 16;
        public const int LoadTargetMono = RenderModeMono << 16;
        public const int LoadTargetLcd = RenderModeLcd << 16;
        public const int LoadTargetLcdV = RenderModeLcdV << 16;

        /// <summary>FT_LOAD_TARGET_MODE.</summary>
        public static int LoadTargetMode(int loadFlags) { return (loadFlags >> 16) & 15; }
    }

    /// <summary>AF_WidthRec: org = font units, cur = scaled, fit = fitted (26.6).</summary>
    public sealed class AfWidth
    {
        public int Org, Cur, Fit;

        public void CopyFrom(AfWidth o) { Org = o.Org; Cur = o.Cur; Fit = o.Fit; }
    }

    /// <summary>AF_ScalerRec (a value type in C; use <see cref="CopyFrom"/> for assignment).</summary>
    public sealed class AfScaler
    {
        public IAfFace Face;
        public int XScale, YScale;
        public int XDelta, YDelta;
        public int RenderMode;
        public uint Flags;

        public void CopyFrom(AfScaler o)
        {
            Face = o.Face; XScale = o.XScale; YScale = o.YScale; XDelta = o.XDelta; YDelta = o.YDelta;
            RenderMode = o.RenderMode; Flags = o.Flags;
        }
    }

    /// <summary>AF_ScriptMetricsRec.</summary>
    public class AfScriptMetrics
    {
        public AfScriptClass Clazz;
        public readonly AfScaler Scaler = new AfScaler();
        public bool DigitsHaveSameWidth;
    }

    /// <summary>AF_LatinBlueRec.</summary>
    public sealed class AfLatinBlue
    {
        public readonly AfWidth Ref = new AfWidth();
        public readonly AfWidth Shoot = new AfWidth();
        public uint Flags;
    }

    /// <summary>AF_LatinAxisRec.</summary>
    public sealed class AfLatinAxis
    {
        public int Scale;
        public int Delta;
        public int WidthCount;
        public readonly AfWidth[] Widths = NewWidths();
        public int EdgeDistanceThreshold;
        public int StandardWidth;
        public bool ExtraLight;
        public bool ControlOvershoot;
        public int BlueCount;
        public readonly AfLatinBlue[] Blues = NewBlues();
        public int OrgScale;
        public int OrgDelta;

        private static AfWidth[] NewWidths()
        {
            var w = new AfWidth[AfConst.LatinMaxWidths];
            for (int i = 0; i < w.Length; i++) w[i] = new AfWidth();
            return w;
        }

        private static AfLatinBlue[] NewBlues()
        {
            var b = new AfLatinBlue[AfConst.LatinBlueMax];
            for (int i = 0; i < b.Length; i++) b[i] = new AfLatinBlue();
            return b;
        }
    }

    /// <summary>AF_LatinMetricsRec (also used by the CJK and Indic scripts).</summary>
    public sealed class AfLatinMetrics : AfScriptMetrics
    {
        public int UnitsPerEm;
        public readonly AfLatinAxis[] Axis = { new AfLatinAxis(), new AfLatinAxis() };

        /// <summary>AF_LATIN_CONSTANT: constants are given with units_per_em == 2048 in mind.</summary>
        public int Constant(int c) { return unchecked(c * UnitsPerEm) / 2048; }
    }

    /// <summary>AF_ScriptClassRec: a script, its Unicode ranges and its analysers.</summary>
    public abstract class AfScriptClass
    {
        public abstract int Script { get; }

        /// <summary>Pairs {first, last}; null when the script has no ranges.</summary>
        public abstract uint[] UniRanges { get; }

        public abstract AfScriptMetrics NewMetrics();
        public virtual bool HasMetricsInit { get { return false; } }
        public virtual bool HasMetricsScale { get { return false; } }
        public virtual void MetricsInit(AfScriptMetrics metrics, IAfFace face) { }
        public virtual void MetricsScale(AfScriptMetrics metrics, AfScaler scaler) { }
        public virtual bool HasHintsInit { get { return false; } }
        public virtual bool HasHintsApply { get { return false; } }
        public virtual int HintsInit(AfGlyphHints hints, AfScriptMetrics metrics) { return 0; }
        public virtual int HintsApply(AfGlyphHints hints, FtOutline outline, AfScriptMetrics metrics) { return 0; }
    }

    /// <summary>afdummy.c: the class used when no hinting should be performed.</summary>
    internal sealed class AfDummyScriptClass : AfScriptClass
    {
        public static readonly AfDummyScriptClass Instance = new AfDummyScriptClass();
        public override int Script { get { return AfConst.ScriptNone; } }
        public override uint[] UniRanges { get { return null; } }
        public override AfScriptMetrics NewMetrics() { return new AfScriptMetrics(); }
        public override bool HasHintsInit { get { return true; } }
        public override bool HasHintsApply { get { return true; } }

        public override int HintsInit(AfGlyphHints hints, AfScriptMetrics metrics)
        {
            hints.Rescale(metrics);
            return 0;
        }
    }

    /// <summary>afindic.c: the Indic class reuses the CJK routines.</summary>
    internal sealed class AfIndicScriptClass : AfScriptClass
    {
        public static readonly AfIndicScriptClass Instance = new AfIndicScriptClass();
        private static readonly uint[] Ranges = { 0x0900, 0x0DFF, 0, 0 };
        public override int Script { get { return AfConst.ScriptIndic; } }
        public override uint[] UniRanges { get { return Ranges; } }
        public override AfScriptMetrics NewMetrics() { return new AfLatinMetrics(); }
        public override bool HasMetricsInit { get { return true; } }
        public override bool HasMetricsScale { get { return true; } }
        public override bool HasHintsInit { get { return true; } }
        public override bool HasHintsApply { get { return true; } }

        public override void MetricsInit(AfScriptMetrics metrics, IAfFace face) { AfCjk.MetricsInit((AfLatinMetrics)metrics, face); }
        public override void MetricsScale(AfScriptMetrics metrics, AfScaler scaler) { AfCjk.MetricsScale((AfLatinMetrics)metrics, scaler); }
        public override int HintsInit(AfGlyphHints hints, AfScriptMetrics metrics) { return AfCjk.HintsInit(hints, (AfLatinMetrics)metrics); }
        public override int HintsApply(AfGlyphHints hints, FtOutline outline, AfScriptMetrics metrics) { return AfCjk.HintsApply(hints, outline, (AfLatinMetrics)metrics); }
    }

    /// <summary>afangles.c: the sort helpers (the angle code is under #if 0 in 2.4.3).</summary>
    internal static class AfAngles
    {
        public static void SortPos(int count, int[] table)
        {
            for (int i = 1; i < count; i++)
            {
                for (int j = i; j > 0; j--)
                {
                    if (table[j] > table[j - 1]) break;
                    int swap = table[j];
                    table[j] = table[j - 1];
                    table[j - 1] = swap;
                }
            }
        }

        public static void SortWidths(int count, AfWidth[] table)
        {
            for (int i = 1; i < count; i++)
            {
                for (int j = i; j > 0; j--)
                {
                    if (table[j].Org > table[j - 1].Org) break;
                    // C swaps the struct values; swapping the objects is equivalent for an array owned by one axis.
                    AfWidth swap = table[j];
                    table[j] = table[j - 1];
                    table[j - 1] = swap;
                }
            }
        }
    }
}
