// Ported from FreeType 2.4.3 (commit a5a32c15): src/truetype/ttgload.c (TT_Load_Simple_Glyph, TT_Load_Composite_Glyph,
// TT_Hint_Glyph, TT_Process_Simple_Glyph, TT_Process_Composite_Component, TT_Process_Composite_Glyph, load_truetype_glyph,
// compute_glyph_metrics, tt_loader_init, TT_Load_Glyph), src/base/ftgloadr.c (FT_GlyphLoader) and src/truetype/ttdriver.c
// (Load_Glyph flag handling).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The glyph loader works on arrays with absolute indices: "base" and "current" of FT_GlyphLoader are index offsets. The
// glyph program zone is a private copy of the slice that is copied back after the run (the interpreter works on copies).
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    /// <summary>A component of a composite glyph (FT_SubGlyphRec), available for FT_LOAD_NO_RECURSE loads.</summary>
    public sealed class TtSubGlyph
    {
        public int Index;
        public ushort Flags;
        public int Arg1, Arg2;
        public FtMatrix Transform;
    }

    /// <summary>The result of loading one glyph (the relevant part of FT_GlyphSlotRec).</summary>
    public sealed class TtGlyph
    {
        /// <summary>Outline for FtGlyphFormat.Outline; an empty outline for composites loaded with NO_RECURSE.</summary>
        public FtOutline Outline = new FtOutline();
        public FtGlyphFormat Format;
        public FtGlyphMetrics Metrics;
        public int AdvanceX, AdvanceY;
        public int LinearHoriAdvance, LinearVertAdvance;
        /// <summary>Components, when Format is Composite.</summary>
        public TtSubGlyph[] SubGlyphs = new TtSubGlyph[0];

        internal int ControlLen;
    }

    /// <summary>FT_GlyphLoader (use_extra is always on for the truetype driver: tt_slot_init).</summary>
    internal sealed class TtGlyphBuffer
    {
        public FtVector[] Points = new FtVector[0];
        public byte[] Tags = new byte[0];
        public short[] Contours = new short[0];
        public FtVector[] Org = new FtVector[0], Orus = new FtVector[0];
        public TtSubGlyph[] SubGlyphs = new TtSubGlyph[0];
        public int MaxPoints, MaxContours, MaxSubGlyphs;

        public int BasePoints, BaseContours, BaseSubGlyphs;
        public int CurPoints, CurContours, CurSubGlyphs;

        public void Rewind()
        {
            BasePoints = 0; BaseContours = 0; BaseSubGlyphs = 0;
            CurPoints = 0; CurContours = 0; CurSubGlyphs = 0;
        }

        public void Prepare()
        {
            CurPoints = 0; CurContours = 0; CurSubGlyphs = 0;
        }

        /// <summary>FT_GlyphLoader_CheckPoints.</summary>
        public int CheckPoints(int nPoints, int nContours)
        {
            unchecked
            {
                uint newMax = (uint)(BasePoints + CurPoints + nPoints);
                uint oldMax = (uint)MaxPoints;
                if (newMax > oldMax)
                {
                    newMax = (newMax + 7) & ~7u;
                    if (newMax > FtConst.OutlinePointsMax) return FtErr.Array_Too_Large;
                    int nm = (int)newMax;
                    Array.Resize(ref Points, nm);
                    Array.Resize(ref Tags, nm);
                    Array.Resize(ref Org, nm);
                    Array.Resize(ref Orus, nm);
                    MaxPoints = nm;
                }

                oldMax = (uint)MaxContours;
                newMax = (uint)(BaseContours + CurContours + nContours);
                if (newMax > oldMax)
                {
                    newMax = (newMax + 3) & ~3u;
                    if (newMax > FtConst.OutlineContoursMax) return FtErr.Array_Too_Large;
                    Array.Resize(ref Contours, (int)newMax);
                    MaxContours = (int)newMax;
                }
                return FtErr.Ok;
            }
        }

        /// <summary>FT_GlyphLoader_CheckSubGlyphs.</summary>
        public int CheckSubGlyphs(int nSubs)
        {
            int newMax = BaseSubGlyphs + CurSubGlyphs + nSubs;
            if (newMax > MaxSubGlyphs)
            {
                newMax = (newMax + 1) & ~1;
                Array.Resize(ref SubGlyphs, newMax);
                MaxSubGlyphs = newMax;
            }
            return FtErr.Ok;
        }

        /// <summary>FT_GlyphLoader_Add.</summary>
        public void Add()
        {
            unchecked
            {
                int nCurrContours = CurContours;
                int nBasePoints = BasePoints;
                int oldBaseContours = BaseContours;

                BasePoints = (short)(BasePoints + CurPoints);
                BaseContours = (short)(BaseContours + CurContours);
                BaseSubGlyphs += CurSubGlyphs;

                for (int n = 0; n < nCurrContours; n++)
                    Contours[oldBaseContours + n] = (short)(Contours[oldBaseContours + n] + nBasePoints);

                Prepare();
            }
        }
    }

    /// <summary>TT_LoaderRec and the load functions of ttgload.c.</summary>
    internal sealed class TtLoader
    {
        private const int ArgsAreWords = 0x0001, ArgsAreXyValues = 0x0002, RoundXyToGrid = 0x0004, WeHaveAScale = 0x0008,
            MoreComponents = 0x0020, WeHaveAnXyScale = 0x0040, WeHaveA2x2 = 0x0080, WeHaveInstr = 0x0100,
            UseMyMetrics = 0x0200, ScaledComponentOffset = 0x0800;

        public TtFace Face;
        public TtSize Size;
        public TtGlyph Glyph;
        public TtExecContext Exec;
        public TtGlyphBuffer GBuf;
        public int LoadFlags;

        public uint GlyfOffset;
        public int Cursor, Limit;
        public int NContours;
        public FtBBox Bbox;
        public int LeftBearing, Advance, TopBearing, VAdvance;
        public int Linear;
        public bool LinearDef;
        public FtVector PP1, PP2, PP3, PP4;
        public int ByteLen;
        public uint InsPos;
        public int GlyphIndex;

        // the zone of the glyph being hinted: a slice [ZoneBase, ZoneBase + ZoneNPoints) of the buffer arrays
        private int _zoneBase, _zoneNPoints, _zoneNContours, _zoneContourBase, _zoneFirstPoint;

        private bool IsHinted { get { return (LoadFlags & FtLoad.NoHinting) == 0; } }

        private byte[] D { get { return Face.Data; } }
        private int U16(int p) { return (D[p] << 8) | D[p + 1]; }
        private short S16(int p) { return (short)((D[p] << 8) | D[p + 1]); }

        // ---- frame

        /// <summary>TT_Access_Glyph_Frame: FT_STREAM_SEEK + FT_FRAME_ENTER on a memory stream.</summary>
        private int AccessGlyphFrame(uint offset, int byteCount)
        {
            long size = D.Length;
            if (offset > size) return TtErr.Invalid_Stream_Operation;
            if (offset >= size || size - offset < (uint)byteCount) return TtErr.Invalid_Stream_Operation;
            Cursor = (int)offset;
            Limit = (int)offset + byteCount;
            return FtErr.Ok;
        }

        private int LoadGlyphHeader()
        {
            int p = Cursor;
            if (p + 10 > Limit) return FtErr.Invalid_Outline;

            NContours = S16(p);
            Bbox.XMin = S16(p + 2);
            Bbox.YMin = S16(p + 4);
            Bbox.XMax = S16(p + 6);
            Bbox.YMax = S16(p + 8);
            Cursor = p + 10;
            return FtErr.Ok;
        }

        // ---- metrics

        private void GetMetrics(int glyphIndex)
        {
            short leftBearing, topBearing;
            ushort advanceWidth, advanceHeight;
            bool check = (LoadFlags & FtLoad.IgnoreGlobalAdvanceWidth) == 0;

            Face.GetHMetrics((uint)glyphIndex, check, out leftBearing, out advanceWidth);
            Face.GetVMetrics((uint)glyphIndex, check, out topBearing, out advanceHeight);

            LeftBearing = leftBearing;
            Advance = advanceWidth;
            TopBearing = topBearing;
            VAdvance = advanceHeight;

            if (!LinearDef)
            {
                LinearDef = true;
                Linear = advanceWidth;
            }
        }

        private void SetPP()
        {
            unchecked
            {
                PP1.X = Bbox.XMin - LeftBearing;
                PP1.Y = 0;
                PP2.X = PP1.X + Advance;
                PP2.Y = 0;
                PP3.X = 0;
                PP3.Y = TopBearing + Bbox.YMax;
                PP4.X = 0;
                PP4.Y = PP3.Y - VAdvance;
            }
        }

        // ---- glyph data

        private int LoadSimpleGlyph()
        {
            unchecked
            {
                int p = Cursor;
                int limit = Limit;
                TtGlyphBuffer g = GBuf;
                int nContours = NContours;
                int error;

                error = g.CheckPoints(0, nContours);
                if (error != FtErr.Ok) return error;

                int cb = g.BaseContours;
                int contLimit = cb + nContours;

                if (nContours >= 0xFFF || p + (nContours + 1) * 2 > limit) return FtErr.Invalid_Outline;

                short prevCont = (short)U16(p);
                p += 2;

                if (nContours > 0) g.Contours[cb] = prevCont;

                for (int c = cb + 1; c < contLimit; c++)
                {
                    g.Contours[c] = (short)U16(p);
                    p += 2;
                    if (g.Contours[c] <= prevCont) return FtErr.Invalid_Table;
                    prevCont = g.Contours[c];
                }

                int nPoints = 0;
                if (nContours > 0)
                {
                    nPoints = g.Contours[contLimit - 1] + 1;
                    if (nPoints < 0) return FtErr.Invalid_Outline;
                }

                error = g.CheckPoints(nPoints + 4, 0);
                if (error != FtErr.Ok) return error;

                for (int c = cb + 1; c < contLimit; c++)
                    if (g.Contours[c - 1] >= g.Contours[c]) return FtErr.Invalid_Outline;

                Glyph.ControlLen = 0;

                if (p + 2 > limit) return FtErr.Invalid_Outline;

                int nIns = U16(p);
                p += 2;

                if (nIns > Face.MaxProfile.MaxSizeOfInstructions) return FtErr.Too_Many_Hints;

                if (limit - p < nIns) return FtErr.Too_Many_Hints;

                if (IsHinted)
                {
                    Glyph.ControlLen = nIns;
                    Array.Copy(D, p, Exec.GlyphIns, 0, nIns);
                }

                p += nIns;

                int pb = g.BasePoints;
                int flag = pb;
                int flagLimit = pb + nPoints;

                while (flag < flagLimit)
                {
                    if (p + 1 > limit) return FtErr.Invalid_Outline;

                    byte c = D[p++];
                    g.Tags[flag++] = c;

                    if ((c & 8) != 0)
                    {
                        if (p + 1 > limit) return FtErr.Invalid_Outline;

                        int count = D[p++];

                        if (flag + count > flagLimit) return FtErr.Invalid_Outline;

                        for (; count > 0; count--) g.Tags[flag++] = c;
                    }
                }

                // x coordinates
                int x = 0;
                for (int i = 0; i < nPoints; i++)
                {
                    int y = 0;
                    byte f = g.Tags[pb + i];

                    if ((f & 2) != 0)
                    {
                        if (p + 1 > limit) return FtErr.Invalid_Outline;

                        y = D[p++];
                        if ((f & 16) == 0) y = -y;
                    }
                    else if ((f & 16) == 0)
                    {
                        if (p + 2 > limit) return FtErr.Invalid_Outline;

                        y = S16(p);
                        p += 2;
                    }

                    x += y;
                    g.Points[pb + i].X = x;
                    g.Tags[pb + i] = (byte)(f & ~(2 | 16));
                }

                // y coordinates
                x = 0;
                for (int i = 0; i < nPoints; i++)
                {
                    int y = 0;
                    byte f = g.Tags[pb + i];

                    if ((f & 4) != 0)
                    {
                        if (p + 1 > limit) return FtErr.Invalid_Outline;

                        y = D[p++];
                        if ((f & 32) == 0) y = -y;
                    }
                    else if ((f & 32) == 0)
                    {
                        if (p + 2 > limit) return FtErr.Invalid_Outline;

                        y = S16(p);
                        p += 2;
                    }

                    x += y;
                    g.Points[pb + i].Y = x;
                    g.Tags[pb + i] = (byte)(f & FtConst.CurveTagOn);
                }

                g.CurPoints = (ushort)nPoints;
                g.CurContours = (short)nContours;

                Cursor = p;
                return FtErr.Ok;
            }
        }

        private int LoadCompositeGlyph()
        {
            unchecked
            {
                int p = Cursor;
                int limit = Limit;
                TtGlyphBuffer g = GBuf;
                TtSubGlyph subglyph;
                int numSubglyphs = 0;

                do
                {
                    int error = g.CheckSubGlyphs(numSubglyphs + 1);
                    if (error != FtErr.Ok) return error;

                    if (p + 4 > limit) return FtErr.Invalid_Composite;

                    subglyph = new TtSubGlyph();
                    g.SubGlyphs[g.BaseSubGlyphs + numSubglyphs] = subglyph;

                    subglyph.Arg1 = subglyph.Arg2 = 0;

                    subglyph.Flags = (ushort)U16(p);
                    subglyph.Index = U16(p + 2);
                    p += 4;

                    int count = 2;

                    if ((subglyph.Flags & ArgsAreWords) != 0) count += 2;
                    if ((subglyph.Flags & WeHaveAScale) != 0) count += 2;
                    else if ((subglyph.Flags & WeHaveAnXyScale) != 0) count += 4;
                    else if ((subglyph.Flags & WeHaveA2x2) != 0) count += 8;

                    if (p + count > limit) return FtErr.Invalid_Composite;

                    if ((subglyph.Flags & ArgsAreWords) != 0)
                    {
                        subglyph.Arg1 = S16(p);
                        subglyph.Arg2 = S16(p + 2);
                        p += 4;
                    }
                    else
                    {
                        subglyph.Arg1 = (sbyte)D[p];
                        subglyph.Arg2 = (sbyte)D[p + 1];
                        p += 2;
                    }

                    int xx = 0x10000, yy = 0x10000, xy = 0, yx = 0;

                    if ((subglyph.Flags & WeHaveAScale) != 0)
                    {
                        xx = S16(p) << 2;
                        p += 2;
                        yy = xx;
                    }
                    else if ((subglyph.Flags & WeHaveAnXyScale) != 0)
                    {
                        xx = S16(p) << 2;
                        yy = S16(p + 2) << 2;
                        p += 4;
                    }
                    else if ((subglyph.Flags & WeHaveA2x2) != 0)
                    {
                        xx = S16(p) << 2;
                        yx = S16(p + 2) << 2;
                        xy = S16(p + 4) << 2;
                        yy = S16(p + 6) << 2;
                        p += 8;
                    }

                    subglyph.Transform.Xx = xx;
                    subglyph.Transform.Xy = xy;
                    subglyph.Transform.Yx = yx;
                    subglyph.Transform.Yy = yy;

                    numSubglyphs++;
                } while ((subglyph.Flags & MoreComponents) != 0);

                g.CurSubGlyphs = numSubglyphs;

                // position of the instruction count (stream position of the cursor)
                InsPos = (uint)p;

                Cursor = p;
                return FtErr.Ok;
            }
        }

        // ---- hinting

        private static void TranslateArray(FtVector[] coords, int start, int n, int deltaX, int deltaY)
        {
            unchecked
            {
                if (deltaX != 0)
                    for (int k = 0; k < n; k++) coords[start + k].X += deltaX;

                if (deltaY != 0)
                    for (int k = 0; k < n; k++) coords[start + k].Y += deltaY;
            }
        }

        /// <summary>tt_prepare_zone.</summary>
        private void PrepareZone(bool fromBase, int startPoint, int startContour)
        {
            TtGlyphBuffer g = GBuf;
            if (fromBase)
            {
                _zoneNPoints = g.BasePoints - startPoint;
                _zoneNContours = g.BaseContours - startContour;
                _zoneBase = startPoint;
                _zoneContourBase = startContour;
            }
            else
            {
                _zoneNPoints = g.CurPoints - startPoint;
                _zoneNContours = g.CurContours - startContour;
                _zoneBase = g.BasePoints + startPoint;
                _zoneContourBase = g.BaseContours + startContour;
            }
            _zoneNPoints = (ushort)_zoneNPoints;
            _zoneNContours = (short)_zoneNContours;
            _zoneFirstPoint = (ushort)startPoint;
        }

        private int HintGlyph(bool isComposite)
        {
            unchecked
            {
                TtGlyphBuffer g = GBuf;
                int zb = _zoneBase;
                int n = _zoneNPoints;
                FtVector[] cur = g.Points;

                int nIns = Glyph.ControlLen;

                int origin = cur[zb + n - 4].X;
                origin = FtConst.PixRound(origin) - origin;
                if (origin != 0) TranslateArray(cur, zb, n, origin, 0);

                if (nIns > 0) Array.Copy(g.Points, zb, g.Org, zb, n);

                Exec.GS = Size.GS;

                if (isComposite)
                {
                    Exec.Metrics.XScale = 1 << 16;
                    Exec.Metrics.YScale = 1 << 16;

                    Array.Copy(g.Points, zb, g.Orus, zb, n);
                }
                else
                {
                    Exec.Metrics.XScale = Size.Metrics.XScale;
                    Exec.Metrics.YScale = Size.Metrics.YScale;
                }

                cur[zb + n - 3].X = FtConst.PixRound(cur[zb + n - 3].X);
                cur[zb + n - 1].Y = FtConst.PixRound(cur[zb + n - 1].Y);

                if (nIns > 0)
                {
                    int error;
                    TtExecContext exec = Exec;

                    exec.SetCodeRange(TtExecContext.CodeRangeGlyph, exec.GlyphIns, nIns);

                    exec.IsComposite = isComposite;

                    // pts = *zone: private copies of the slice
                    var zone = new TtZone();
                    zone.NPoints = n;
                    zone.NContours = _zoneNContours;
                    zone.FirstPoint = _zoneFirstPoint;
                    zone.Org = new FtVector[n];
                    zone.Cur = new FtVector[n];
                    zone.Orus = new FtVector[n];
                    zone.Tags = new byte[n];
                    Array.Copy(g.Org, zb, zone.Org, 0, n);
                    Array.Copy(g.Points, zb, zone.Cur, 0, n);
                    Array.Copy(g.Orus, zb, zone.Orus, 0, n);
                    Array.Copy(g.Tags, zb, zone.Tags, 0, n);
                    zone.Contours = new ushort[_zoneNContours < 0 ? 0 : _zoneNContours];
                    for (int i = 0; i < zone.Contours.Length; i++) zone.Contours[i] = (ushort)g.Contours[_zoneContourBase + i];
                    exec.Pts = zone;

                    error = exec.RunContext();

                    // the interpreter works in place in C: keep the (possibly partial) result
                    Array.Copy(zone.Cur, 0, g.Points, zb, n);
                    Array.Copy(zone.Tags, 0, g.Tags, zb, n);

                    if (error != FtErr.Ok && exec.PedanticHinting) return error;

                    g.Tags[g.BasePoints] |= (byte)((exec.GS.ScanType << 5) | FtConst.CurveTagHasScanmode);
                }

                PP1 = cur[zb + n - 4];
                PP2 = cur[zb + n - 3];
                PP3 = cur[zb + n - 2];
                PP4 = cur[zb + n - 1];

                return FtErr.Ok;
            }
        }

        private int ProcessSimpleGlyph()
        {
            unchecked
            {
                TtGlyphBuffer g = GBuf;
                int error = FtErr.Ok;

                int nPoints = g.CurPoints;
                int pb = g.BasePoints;

                g.Points[pb + nPoints] = PP1;
                g.Points[pb + nPoints + 1] = PP2;
                g.Points[pb + nPoints + 2] = PP3;
                g.Points[pb + nPoints + 3] = PP4;

                g.Tags[pb + nPoints] = 0;
                g.Tags[pb + nPoints + 1] = 0;
                g.Tags[pb + nPoints + 2] = 0;
                g.Tags[pb + nPoints + 3] = 0;

                nPoints += 4;

                if (IsHinted)
                {
                    PrepareZone(false, 0, 0);
                    Array.Copy(g.Points, _zoneBase, g.Orus, _zoneBase, _zoneNPoints + 4);
                }

                if ((LoadFlags & FtLoad.NoScale) == 0)
                {
                    int xScale = Size.Metrics.XScale;
                    int yScale = Size.Metrics.YScale;

                    for (int i = 0; i < nPoints; i++)
                    {
                        g.Points[pb + i].X = FtCalc.FT_MulFix(g.Points[pb + i].X, xScale);
                        g.Points[pb + i].Y = FtCalc.FT_MulFix(g.Points[pb + i].Y, yScale);
                    }

                    PP1 = g.Points[pb + nPoints - 4];
                    PP2 = g.Points[pb + nPoints - 3];
                    PP3 = g.Points[pb + nPoints - 2];
                    PP4 = g.Points[pb + nPoints - 1];
                }

                if (IsHinted)
                {
                    _zoneNPoints += 4;
                    error = HintGlyph(false);
                }

                return error;
            }
        }

        private int ProcessCompositeComponent(TtSubGlyph subglyph, int startPoint, int numBasePoints)
        {
            unchecked
            {
                TtGlyphBuffer g = GBuf;
                FtVector[] baseVec = g.Points;
                int numPoints = g.BasePoints;
                int x, y;

                bool haveScale = (subglyph.Flags & (WeHaveAScale | WeHaveAnXyScale | WeHaveA2x2)) != 0;

                if (haveScale)
                {
                    for (int i = numBasePoints; i < numPoints; i++)
                        FtCalc.FT_Vector_Transform(ref baseVec[i], ref subglyph.Transform);
                }

                if ((subglyph.Flags & ArgsAreXyValues) == 0)
                {
                    uint k = (uint)subglyph.Arg1;
                    uint l = (uint)subglyph.Arg2;

                    k += (uint)startPoint;
                    l += (uint)numBasePoints;
                    if (k >= (uint)numBasePoints || l >= (uint)numPoints) return FtErr.Invalid_Composite;

                    x = baseVec[k].X - baseVec[l].X;
                    y = baseVec[k].Y - baseVec[l].Y;
                }
                else
                {
                    x = subglyph.Arg1;
                    y = subglyph.Arg2;

                    if (x == 0 && y == 0) return FtErr.Ok;

                    // TT_CONFIG_OPTION_COMPONENT_OFFSET_SCALED is undefined: only SCALED_COMPONENT_OFFSET scales the offset
                    if (haveScale && (subglyph.Flags & ScaledComponentOffset) != 0)
                    {
                        int macXScale = FtCalc.FT_SqrtFixed(
                            FtCalc.FT_MulFix(subglyph.Transform.Xx, subglyph.Transform.Xx) +
                            FtCalc.FT_MulFix(subglyph.Transform.Xy, subglyph.Transform.Xy));
                        int macYScale = FtCalc.FT_SqrtFixed(
                            FtCalc.FT_MulFix(subglyph.Transform.Yy, subglyph.Transform.Yy) +
                            FtCalc.FT_MulFix(subglyph.Transform.Yx, subglyph.Transform.Yx));

                        x = FtCalc.FT_MulFix(x, macXScale);
                        y = FtCalc.FT_MulFix(y, macYScale);
                    }

                    if ((LoadFlags & FtLoad.NoScale) == 0)
                    {
                        int xScale = Size.Metrics.XScale;
                        int yScale = Size.Metrics.YScale;

                        x = FtCalc.FT_MulFix(x, xScale);
                        y = FtCalc.FT_MulFix(y, yScale);

                        if ((subglyph.Flags & RoundXyToGrid) != 0)
                        {
                            x = FtConst.PixRound(x);
                            y = FtConst.PixRound(y);
                        }
                    }
                }

                if (x != 0 || y != 0)
                    TranslateArray(baseVec, numBasePoints, numPoints - numBasePoints, x, y);

                return FtErr.Ok;
            }
        }

        private int ProcessCompositeGlyph(int startPoint, int startContour)
        {
            unchecked
            {
                TtGlyphBuffer g = GBuf;
                int error;

                error = g.CheckPoints(g.BasePoints + 4, 0);
                if (error != FtErr.Ok) return error;

                int nb = g.BasePoints;
                g.Points[nb] = PP1;
                g.Points[nb + 1] = PP2;
                g.Points[nb + 2] = PP3;
                g.Points[nb + 3] = PP4;

                g.Tags[nb] = 0;
                g.Tags[nb + 1] = 0;
                g.Tags[nb + 2] = 0;
                g.Tags[nb + 3] = 0;

                // FT_STREAM_SEEK( ins_pos ) and FT_READ_USHORT( n_ins )
                if (InsPos > (uint)D.Length) return TtErr.Invalid_Stream_Operation;
                if ((long)InsPos + 1 >= D.Length) return TtErr.Invalid_Stream_Operation;

                int nIns = U16((int)InsPos);
                int streamPos = (int)InsPos + 2;

                int maxIns = Face.MaxProfile.MaxSizeOfInstructions;

                if (nIns > maxIns)
                {
                    // some fonts have an incorrect value of `maxSizeOfInstructions'; we use the glyph's byte length as a limit
                    if (nIns > ByteLen) return FtErr.Too_Many_Hints;

                    if (Exec.GlyphSize < nIns)
                    {
                        int newMax = (nIns + 3) & ~3;
                        Array.Resize(ref Exec.GlyphIns, newMax);
                        Exec.GlyphSize = newMax;
                    }
                }
                else if (nIns == 0) return FtErr.Ok;

                // FT_STREAM_READ( glyphIns, n_ins )
                {
                    int readBytes = D.Length - streamPos;
                    if (readBytes > nIns) readBytes = nIns;
                    if (readBytes > 0) Array.Copy(D, streamPos, Exec.GlyphIns, 0, readBytes);
                    if (readBytes < nIns) return TtErr.Invalid_Stream_Operation;
                }

                Glyph.ControlLen = nIns;

                PrepareZone(true, startPoint, startContour);

                // faithful to the C code: the tag index runs from start_point inside the zone (not from 0)
                for (int i = startPoint; i < _zoneNPoints; i++)
                    g.Tags[_zoneBase + i] &= unchecked((byte)~FtConst.CurveTagTouchBoth);

                _zoneNPoints += 4;

                return HintGlyph(true);
            }
        }

        // ---- main loader

        /// <summary>load_truetype_glyph.</summary>
        private int LoadTrueTypeGlyph(int glyphIndex, int recurseCount, bool headerOnly)
        {
            unchecked
            {
                int error = FtErr.Ok;
                TtFace face = Face;
                TtGlyphBuffer g = GBuf;

                if (recurseCount > 1 && recurseCount > face.MaxProfile.MaxComponentDepth) return FtErr.Invalid_Composite;

                if ((uint)glyphIndex >= (uint)face.NumGlyphsRoot) return FtErr.Invalid_Glyph_Index;

                GlyphIndex = glyphIndex;

                int xScale, yScale;
                if ((LoadFlags & FtLoad.NoScale) == 0)
                {
                    xScale = Size.Metrics.XScale;
                    yScale = Size.Metrics.YScale;
                }
                else
                {
                    xScale = 0x10000;
                    yScale = 0x10000;
                }

                GetMetrics(glyphIndex);

                int byteLen;
                uint offset = face.GetLocation((uint)glyphIndex, out byteLen);
                ByteLen = byteLen;

                if (ByteLen > 0)
                {
                    if (GlyfOffset == 0) return FtErr.Invalid_Table;

                    error = AccessGlyphFrame(GlyfOffset + offset, ByteLen);
                    if (error != FtErr.Ok) return error;

                    error = LoadGlyphHeader();
                    if (error != FtErr.Ok || headerOnly) return error;
                }

                if (ByteLen == 0 || NContours == 0)
                {
                    Bbox.XMin = 0;
                    Bbox.XMax = 0;
                    Bbox.YMin = 0;
                    Bbox.YMax = 0;

                    if (headerOnly) return FtErr.Ok;

                    SetPP();

                    if ((LoadFlags & FtLoad.NoScale) == 0)
                    {
                        PP1.X = FtCalc.FT_MulFix(PP1.X, xScale);
                        PP2.X = FtCalc.FT_MulFix(PP2.X, xScale);
                        PP3.Y = FtCalc.FT_MulFix(PP3.Y, yScale);
                        PP4.Y = FtCalc.FT_MulFix(PP4.Y, yScale);
                    }

                    return FtErr.Ok;
                }

                // otherwise, load a composite!
                SetPP();

                if (NContours > 0)
                {
                    error = LoadSimpleGlyph();
                    if (error != FtErr.Ok) return error;

                    error = ProcessSimpleGlyph();
                    if (error != FtErr.Ok) return error;

                    g.Add();
                }
                else if (NContours == -1)
                {
                    int startPoint = g.BasePoints;
                    int startContour = g.BaseContours;

                    error = LoadCompositeGlyph();
                    if (error != FtErr.Ok) return error;

                    uint insPos = InsPos;

                    if ((LoadFlags & FtLoad.NoScale) == 0)
                    {
                        PP1.X = FtCalc.FT_MulFix(PP1.X, xScale);
                        PP2.X = FtCalc.FT_MulFix(PP2.X, xScale);
                        PP3.Y = FtCalc.FT_MulFix(PP3.Y, yScale);
                        PP4.Y = FtCalc.FT_MulFix(PP4.Y, yScale);
                    }

                    if ((LoadFlags & FtLoad.NoRecurse) != 0)
                    {
                        g.Add();
                        Glyph.Format = FtGlyphFormat.Composite;
                        return FtErr.Ok;
                    }

                    {
                        int numPoints = startPoint;
                        int numSubglyphs = g.CurSubGlyphs;
                        int numBaseSubgs = g.BaseSubGlyphs;
                        TtSubGlyph subglyph = null;
                        int oldByteLen = ByteLen;

                        g.Add();

                        for (int n = 0; n < numSubglyphs; n++)
                        {
                            subglyph = g.SubGlyphs[numBaseSubgs + n];

                            FtVector pp1 = PP1, pp2 = PP2, pp3 = PP3, pp4 = PP4;

                            int numBasePoints = g.BasePoints;

                            error = LoadTrueTypeGlyph(subglyph.Index, recurseCount + 1, false);
                            if (error != FtErr.Ok) return error;

                            // restore subglyph pointer (the array may have been reallocated in C)
                            subglyph = g.SubGlyphs[numBaseSubgs + n];

                            // restore phantom points if necessary
                            if ((subglyph.Flags & UseMyMetrics) == 0)
                            {
                                PP1 = pp1;
                                PP2 = pp2;
                                PP3 = pp3;
                                PP4 = pp4;
                            }

                            numPoints = g.BasePoints;

                            if (numPoints == numBasePoints) continue;

                            // gloader->base.outline.points was reallocated: the error of the component transform is ignored
                            ProcessCompositeComponent(subglyph, startPoint, numBasePoints);
                        }

                        ByteLen = oldByteLen;
                        InsPos = insPos;

                        if (IsHinted && (subglyph.Flags & WeHaveInstr) != 0 && numPoints > startPoint)
                            ProcessCompositeGlyph(startPoint, startContour);
                    }
                }
                else
                {
                    return FtErr.Invalid_Outline;
                }

                return FtErr.Ok;
            }
        }

        // ---- glyph metrics

        private void ComputeGlyphMetrics(int glyphIndex)
        {
            unchecked
            {
                TtFace face = Face;
                TtGlyph glyph = Glyph;
                FtBBox bbox;

                int yScale = 0x10000;
                if ((LoadFlags & FtLoad.NoScale) == 0) yScale = Size.RootMetrics.YScale;

                if (glyph.Format != FtGlyphFormat.Composite) FtOutlineOps.FT_Outline_Get_CBox(glyph.Outline, out bbox);
                else bbox = Bbox;

                {
                    int advance = Linear;

                    if (face.PostIsFixedPitch != 0 && (LoadFlags & FtLoad.IgnoreGlobalAdvanceWidth) == 0)
                        advance = face.HAdvanceWidthMax;

                    glyph.LinearHoriAdvance = advance;
                }

                glyph.Metrics.HoriBearingX = bbox.XMin;
                glyph.Metrics.HoriBearingY = bbox.YMax;
                glyph.Metrics.HoriAdvance = PP2.X - PP1.X;

                // adjust advance width to the value contained in the hdmx table
                if (face.PostIsFixedPitch == 0 && IsHinted)
                {
                    int widthp = face.GetDeviceMetrics(Size.RootMetrics.XPpem, (uint)glyphIndex);
                    if (widthp >= 0) glyph.Metrics.HoriAdvance = widthp << 6;
                }

                glyph.Metrics.Width = bbox.XMax - bbox.XMin;
                glyph.Metrics.Height = bbox.YMax - bbox.YMin;

                {
                    int top, advance;

                    if (face.VerticalInfo && face.VNumberOfVMetrics > 0)
                    {
                        top = (short)FtCalc.FT_DivFix(PP3.Y - bbox.YMax, yScale);

                        if (PP3.Y <= PP4.Y) advance = 0;
                        else advance = (ushort)FtCalc.FT_DivFix(PP3.Y - PP4.Y, yScale);
                    }
                    else
                    {
                        int height = (short)FtCalc.FT_DivFix(bbox.YMax - bbox.YMin, yScale);

                        if (face.Os2Version != 0xFFFF) advance = face.Os2TypoAscender - face.Os2TypoDescender;
                        else advance = face.HAscender - face.HDescender;

                        top = (advance - height) / 2;
                    }

                    glyph.LinearVertAdvance = advance;

                    if ((LoadFlags & FtLoad.NoScale) == 0)
                    {
                        top = FtCalc.FT_MulFix(top, yScale);
                        advance = FtCalc.FT_MulFix(advance, yScale);
                    }

                    glyph.Metrics.VertBearingX = glyph.Metrics.HoriBearingX - glyph.Metrics.HoriAdvance / 2;
                    glyph.Metrics.VertBearingY = top;
                    glyph.Metrics.VertAdvance = advance;
                }
            }
        }

        // ---- entry points

        /// <summary>tt_loader_init (glyf_table_only is not needed: the embedded bitmap path is not ported).</summary>
        private int Init(int loadFlags)
        {
            if ((loadFlags & FtLoad.NoHinting) == 0)
            {
                if (!Size.CvtReady)
                {
                    int e = Size.ReadyBytecode();
                    if (e != FtErr.Ok) return e;
                }

                TtExecContext exec = Face.Exec;

                // FT_RENDER_MODE_MONO is 2
                bool grayscale = FtLoad.TargetMode(loadFlags) != 2;

                exec.LoadContext(Face, Size);

                if (grayscale != exec.Grayscale)
                {
                    exec.Grayscale = grayscale;

                    for (int i = 0; i < Size.CvtSize; i++)
                        Size.Cvt[i] = FtCalc.FT_MulFix(Face.Cvt[i], Size.TtMetrics.Scale);

                    Size.RunPrep();
                }

                // see whether the cvt program has disabled hinting
                if ((exec.GS.InstructControl & 1) != 0) loadFlags |= FtLoad.NoHinting;

                // load default graphics state -- if needed
                if ((exec.GS.InstructControl & 2) != 0) exec.GS = TtGraphicsState.Default();

                exec.PedanticHinting = (loadFlags & FtLoad.Pedantic) != 0;

                Exec = exec;
            }

            uint off, len;
            int error = Face.GotoTableForLoader(out off, out len);
            if (error == FtErr.Table_Missing) GlyfOffset = 0;
            else if (error != FtErr.Ok) return error;
            else GlyfOffset = off;

            GBuf.Rewind();

            LoadFlags = loadFlags;
            return FtErr.Ok;
        }

        /// <summary>TT_Load_Glyph.</summary>
        public static int Load(TtFace face, TtSize size, TtGlyph glyph, int glyphIndex, int loadFlags)
        {
            var loader = new TtLoader();
            loader.Face = face;
            loader.Size = size;
            loader.Glyph = glyph;
            loader.GBuf = new TtGlyphBuffer();

            if ((loadFlags & FtLoad.NoScale) == 0 && !size.TtMetrics.Valid) return FtErr.Invalid_Size_Handle;

            if ((loadFlags & FtLoad.SbitsOnly) != 0) return FtErr.Invalid_Argument;

            int error = loader.Init(loadFlags);
            if (error != FtErr.Ok) return error;


            glyph.Format = FtGlyphFormat.Outline;
            glyph.Outline.Flags = 0;

            error = loader.LoadTrueTypeGlyph(glyphIndex, 0, false);

            if (error == FtErr.Ok)
            {
                TtGlyphBuffer g = loader.GBuf;

                if (glyph.Format == FtGlyphFormat.Composite)
                {
                    var subs = new TtSubGlyph[g.BaseSubGlyphs];
                    Array.Copy(g.SubGlyphs, subs, subs.Length);
                    glyph.SubGlyphs = subs;
                }
                else
                {
                    var o = glyph.Outline;
                    o.NPoints = g.BasePoints;
                    o.NContours = g.BaseContours;
                    o.Points = new FtVector[g.BasePoints];
                    o.Tags = new byte[g.BasePoints];
                    o.Contours = new short[g.BaseContours];
                    Array.Copy(g.Points, o.Points, g.BasePoints);
                    Array.Copy(g.Tags, o.Tags, g.BasePoints);
                    Array.Copy(g.Contours, o.Contours, g.BaseContours);
                    o.Flags &= ~FtConst.OutlineSinglePass;

                    if (loader.PP1.X != 0) FtOutlineOps.FT_Outline_Translate(o, -loader.PP1.X, 0);
                }

                if ((loadFlags & FtLoad.NoHinting) == 0)
                {
                    TtExecContext exec = loader.Exec;
                    if (exec.GS.ScanControl)
                    {
                        switch (exec.GS.ScanType)
                        {
                            case 0:
                                glyph.Outline.Flags |= FtConst.OutlineIncludeStubs;
                                break;
                            case 1:
                                break;
                            case 4:
                                glyph.Outline.Flags |= FtConst.OutlineSmartDropouts | FtConst.OutlineIncludeStubs;
                                break;
                            case 5:
                                glyph.Outline.Flags |= FtConst.OutlineSmartDropouts;
                                break;
                            default:
                                glyph.Outline.Flags |= FtConst.OutlineIgnoreDropouts;
                                break;
                        }
                    }
                    else glyph.Outline.Flags |= FtConst.OutlineIgnoreDropouts;
                }

                loader.ComputeGlyphMetrics(glyphIndex);
            }

            if ((loadFlags & FtLoad.NoScale) == 0 && size.RootMetrics.YPpem < 24)
                glyph.Outline.Flags |= FtConst.OutlineHighPrecision;

            return error;
        }
    }
}
