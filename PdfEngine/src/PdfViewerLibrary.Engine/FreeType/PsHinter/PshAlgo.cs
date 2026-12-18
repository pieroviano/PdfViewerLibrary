// Ported from FreeType 2.4.3 src/pshinter/pshalgo.c, pshalgo.h (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The hinting algorithm of the PostScript hinter: hint tables, alignment of the stems to the blue zones, stem fitting
// and snapping, strong point detection and interpolation of the other points.
//
// Compile-time choices of pshalgo.c: COMPUTE_INFLEXS and STRONGER are defined (as shipped). DEBUG_HINTER is not defined
// (the debug globals and the ps_simple_scale path are left out), neither is the `#if 0` psh_hint_align_light. Pointer
// arithmetic of the C code is expressed with array indices. The `goto Skip` of psh_glyph_compute_extrema that jumps from
// the first loop into the body of the second loop is reproduced (see GlyphComputeExtrema). Arithmetic on FT_Pos/FT_Int
// is unchecked 32-bit like the Win64 build of the C code.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>FT_Render_Mode: the hinting target taken from FT_LOAD_TARGET_xxx.</summary>
    public enum FtRenderMode
    {
        Normal = 0,
        Light = 1,
        Mono = 2,
        Lcd = 3,
        LcdV = 4,
    }

    /// <summary>A window on the points of a glyph loader: the `current` FT_Outline of the C decoders.</summary>
    internal sealed class PsOutlineView
    {
        public FtVector[] Points;
        public byte[] Tags;
        public short[] Contours;
        public int PointOffset;
        public int ContourOffset;
        public int NPoints;
        public int NContours;
    }

    internal sealed class PshHint
    {
        public int OrgPos;
        public int OrgLen;
        public int CurPos;
        public int CurLen;
        public uint Flags;
        public PshHint Parent;
        public int Order;
    }

    internal sealed class PshHintTable
    {
        public uint MaxHints;
        public uint NumHints;
        public PshHint[] Hints = new PshHint[0];
        public PshHint[] Sort = new PshHint[0];
        public int SortGlobal; // offset of sort_global in Sort
        public PsMaskTable HintMasks;
        public PsMaskTable CounterMasks;
    }

    internal sealed class PshPoint
    {
        public PshPoint Prev;
        public PshPoint Next;
        public PshContour Contour;
        public uint Flags;
        public uint Flags2;
        public int DirIn;
        public int DirOut;
        public PshHint Hint;
        public int OrgU;
        public int OrgV;
        public int CurU;
        public int Index;
    }

    internal sealed class PshContour
    {
        public PshPoint Start;
        public uint Count;
    }

    internal sealed class PshGlyph
    {
        public uint NumPoints;
        public uint NumContours;
        public PshPoint[] Points;
        public PshContour[] Contours;
        public PsOutlineView Outline;
        public PshGlobals Globals;
        public PshHintTable[] HintTables = { new PshHintTable(), new PshHintTable() };

        public bool DoHorzHints;
        public bool DoVertHints;
        public bool DoHorzSnapping;
        public bool DoVertSnapping;
        public bool DoStemAdjust;
    }

    internal static class PshAlgo
    {
        private const uint HintActive = 4;
        private const uint HintFitted = 8;

        private const int DirNone = 4;
        private const int DirUp = -1;
        private const int DirDown = 1;
        private const int DirLeft = -2;
        private const int DirRight = 2;
        private const int DirHorizontal = 2;
        private const int DirVertical = 1;

        private const uint PointOff = 1;
        private const uint PointSmooth = 2;
        private const uint PointInflex = 4;

        private const uint PointStrong = 16;
        private const uint PointFitted = 32;
        private const uint PointExtremum = 64;
        private const uint PointPositive = 128;
        private const uint PointNegative = 256;
        private const uint PointEdgeMin = 512;
        private const uint PointEdgeMax = 1024;

        private static bool DirCompare(int d1, int d2) { return d1 == d2 || d1 == -d2; }

        private static int Abs(int x) { return unchecked(x < 0 ? -x : x); }

        private static bool HintOverlap(PshHint hint1, PshHint hint2)
        {
            unchecked
            {
                return hint1.OrgPos + hint1.OrgLen >= hint2.OrgPos && hint2.OrgPos + hint2.OrgLen >= hint1.OrgPos;
            }
        }

        private static void HintTableDeactivate(PshHintTable table)
        {
            for (uint i = 0; i < table.MaxHints; i++)
            {
                table.Hints[i].Flags &= ~HintActive;
                table.Hints[i].Order = -1;
            }
        }

        private static void HintTableRecord(PshHintTable table, uint idx)
        {
            if (idx >= table.MaxHints) return;
            PshHint hint = table.Hints[idx];

            if ((hint.Flags & HintActive) != 0) return;

            hint.Flags |= HintActive;

            {
                uint count = table.NumHints;
                int s = table.SortGlobal;

                hint.Parent = null;
                for (; count > 0; count--, s++)
                {
                    PshHint hint2 = table.Sort[s];
                    if (HintOverlap(hint, hint2))
                    {
                        hint.Parent = hint2;
                        break;
                    }
                }
            }

            if (table.NumHints < table.MaxHints) table.Sort[table.SortGlobal + table.NumHints++] = hint;
        }

        private static void HintTableRecordMask(PshHintTable table, PsMask hintMask)
        {
            int mask = 0, val = 0;
            int cursor = 0;
            uint limit = hintMask.NumBits;

            for (uint idx = 0; idx < limit; idx++)
            {
                if (mask == 0)
                {
                    val = hintMask.Bytes[cursor++];
                    mask = 0x80;
                }

                if ((val & mask) != 0) HintTableRecord(table, idx);

                mask >>= 1;
            }
        }

        private static void HintTableInit(PshHintTable table, PsHintTable hints, PsMaskTable hintMasks, PsMaskTable counterMasks)
        {
            uint count = hints.NumHints;

            table.Sort = new PshHint[2 * count];
            table.Hints = new PshHint[count];
            for (int i = 0; i < count; i++) table.Hints[i] = new PshHint();

            table.MaxHints = count;
            table.SortGlobal = (int)count;
            table.NumHints = 0;

            for (int i = 0; i < count; i++)
            {
                table.Hints[i].OrgPos = hints.Hints[i].Pos;
                table.Hints[i].OrgLen = hints.Hints[i].Len;
                table.Hints[i].Flags = hints.Hints[i].Flags;
            }

            if (hintMasks != null)
            {
                count = hintMasks.NumMasks;
                table.HintMasks = hintMasks;

                for (int m = 0; count > 0; count--, m++) HintTableRecordMask(table, hintMasks.Masks[m]);
            }

            if (table.NumHints != table.MaxHints)
            {
                count = table.MaxHints;
                for (uint idx = 0; idx < count; idx++) HintTableRecord(table, idx);
            }
        }

        private static void HintTableActivateMask(PshHintTable table, PsMask hintMask)
        {
            int mask = 0, val = 0;
            int cursor = 0;
            uint limit = hintMask.NumBits;
            uint count = 0;

            HintTableDeactivate(table);

            for (uint idx = 0; idx < limit; idx++)
            {
                if (mask == 0)
                {
                    val = hintMask.Bytes[cursor++];
                    mask = 0x80;
                }

                if ((val & mask) != 0)
                {
                    // The C code indexes table->hints[idx] unchecked; an out of range index is skipped here.
                    if (idx < table.MaxHints)
                    {
                        PshHint hint = table.Hints[idx];

                        if ((hint.Flags & HintActive) == 0)
                        {
                            hint.Flags |= HintActive;
                            if (count < table.MaxHints) table.Sort[count++] = hint;
                        }
                    }
                }

                mask >>= 1;
            }
            table.NumHints = count;

            {
                PshHint[] sort = table.Sort;

                for (int i1 = 1; i1 < (int)count; i1++)
                {
                    PshHint hint1 = sort[i1];
                    for (int i2 = i1 - 1; i2 >= 0; i2--)
                    {
                        PshHint hint2 = sort[i2];

                        if (hint2.OrgPos < hint1.OrgPos) break;

                        sort[i2 + 1] = hint2;
                        sort[i2] = hint1;
                    }
                }
            }
        }

        private static int DimensionQuantizeLen(PshDimension dim, int len, bool doSnapping)
        {
            unchecked
            {
                if (len <= 64)
                {
                    len = 64;
                }
                else
                {
                    int delta = len - dim.Widths[0].Cur;

                    if (delta < 0) delta = -delta;

                    if (delta < 40)
                    {
                        len = dim.Widths[0].Cur;
                        if (len < 48) len = 48;
                    }

                    if (len < 3 * 64)
                    {
                        delta = (len & 63);
                        len &= -64;

                        if (delta < 10) len += delta;
                        else if (delta < 32) len += 10;
                        else if (delta < 54) len += 54;
                        else len += delta;
                    }
                    else
                    {
                        len = FtConst.PixRound(len);
                    }
                }

                if (doSnapping) len = FtConst.PixRound(len);

                return len;
            }
        }

        private static int HintSnapStemSideDelta(int pos, int len)
        {
            unchecked
            {
                int delta1 = FtConst.PixRound(pos) - pos;
                int delta2 = FtConst.PixRound(pos + len) - pos - len;

                if (Abs(delta1) <= Abs(delta2)) return delta1;
                return delta2;
            }
        }

        private static void HintAlign(PshHint hint, PshGlobals globals, int dimension, PshGlyph glyph)
        {
            unchecked
            {
                PshDimension dim = globals.Dimension[dimension];
                int scale = dim.ScaleMult;
                int delta = dim.ScaleDelta;

                if ((hint.Flags & HintFitted) == 0)
                {
                    int pos = FtCalc.FT_MulFix(hint.OrgPos, scale) + delta;
                    int len = FtCalc.FT_MulFix(hint.OrgLen, scale);

                    bool doSnapping;
                    int fitLen;
                    PshAlignment align = new PshAlignment();

                    if ((dimension == 0 && !glyph.DoHorzHints) || (dimension == 1 && !glyph.DoVertHints))
                    {
                        hint.CurPos = pos;
                        hint.CurLen = len;

                        hint.Flags |= HintFitted;
                        return;
                    }

                    doSnapping = (dimension == 0 && glyph.DoHorzSnapping) || (dimension == 1 && glyph.DoVertSnapping);

                    hint.CurLen = fitLen = len;

                    align.Align = PshGlobals.BlueAlignNone;
                    align.AlignBot = align.AlignTop = 0;

                    if (dimension == 1)
                        PshGlobals.BluesSnapStem(globals.Blues, hint.OrgPos + hint.OrgLen, hint.OrgPos, ref align);

                    switch (align.Align)
                    {
                        case PshGlobals.BlueAlignTop:
                            hint.CurPos = align.AlignTop - fitLen;
                            break;

                        case PshGlobals.BlueAlignBot:
                            hint.CurPos = align.AlignBot;
                            break;

                        case PshGlobals.BlueAlignTop | PshGlobals.BlueAlignBot:
                            hint.CurPos = align.AlignBot;
                            hint.CurLen = align.AlignTop - align.AlignBot;
                            break;

                        default:
                        {
                            PshHint parent = hint.Parent;

                            if (parent != null)
                            {
                                int parOrgCenter, parCurCenter;
                                int curOrgCenter, curDelta;

                                if ((parent.Flags & HintFitted) == 0) HintAlign(parent, globals, dimension, glyph);

                                parOrgCenter = parent.OrgPos + (parent.OrgLen >> 1);
                                parCurCenter = parent.CurPos + (parent.CurLen >> 1);
                                curOrgCenter = hint.OrgPos + (hint.OrgLen >> 1);

                                curDelta = FtCalc.FT_MulFix(curOrgCenter - parOrgCenter, scale);
                                pos = parCurCenter + curDelta - (len >> 1);
                            }

                            hint.CurPos = pos;
                            hint.CurLen = fitLen;

                            if (glyph.DoStemAdjust)
                            {
                                if (len <= 64)
                                {
                                    if (len >= 32)
                                    {
                                        pos = FtConst.PixFloor(pos + (len >> 1));
                                        len = 64;
                                    }
                                    else if (len > 0)
                                    {
                                        int leftNearest = FtConst.PixRound(pos);
                                        int rightNearest = FtConst.PixRound(pos + len);
                                        int leftDisp = leftNearest - pos;
                                        int rightDisp = rightNearest - (pos + len);

                                        if (leftDisp < 0) leftDisp = -leftDisp;
                                        if (rightDisp < 0) rightDisp = -rightDisp;
                                        if (leftDisp <= rightDisp) pos = leftNearest;
                                        else pos = rightNearest;
                                    }
                                    else
                                    {
                                        pos = FtConst.PixRound(pos);
                                    }
                                }
                                else
                                {
                                    len = DimensionQuantizeLen(dim, len, false);
                                }
                            }

                            hint.CurPos = pos + HintSnapStemSideDelta(pos, len);
                            hint.CurLen = len;
                            break;
                        }
                    }

                    if (doSnapping)
                    {
                        pos = hint.CurPos;
                        len = hint.CurLen;

                        if (len < 64) len = 64;
                        else len = FtConst.PixRound(len);

                        switch (align.Align)
                        {
                            case PshGlobals.BlueAlignTop:
                                hint.CurPos = align.AlignTop - len;
                                hint.CurLen = len;
                                break;

                            case PshGlobals.BlueAlignBot:
                                hint.CurLen = len;
                                break;

                            case PshGlobals.BlueAlignBot | PshGlobals.BlueAlignTop:
                                break;

                            default:
                                hint.CurLen = len;
                                if ((len & 64) != 0) pos = FtConst.PixFloor(pos + (len >> 1)) + 32;
                                else pos = FtConst.PixRound(pos + (len >> 1));

                                hint.CurPos = pos - (len >> 1);
                                hint.CurLen = len;
                                break;
                        }
                    }

                    hint.Flags |= HintFitted;
                }
            }
        }

        private static void HintTableAlignHints(PshHintTable table, PshGlobals globals, int dimension, PshGlyph glyph)
        {
            for (uint i = 0; i < table.MaxHints; i++) HintAlign(table.Hints[i], globals, dimension, glyph);
        }

        private static void GlyphComputeInflections(PshGlyph glyph)
        {
            unchecked
            {
                for (uint n = 0; n < glyph.NumContours; n++)
                {
                    PshPoint first, start, end, before, after;
                    int inX, inY, outX, outY;
                    int orientPrev, orientCur;
                    bool finished = false;

                    if (glyph.Contours[n].Count < 4) continue;

                    first = glyph.Contours[n].Start;

                    start = end = first;
                    do
                    {
                        end = end.Next;
                        if (end == first) goto Skip;

                        inX = end.OrgU - start.OrgU;
                        inY = end.OrgV - start.OrgV;
                    } while (inX == 0 && inY == 0);

                    before = start;
                    do
                    {
                        do
                        {
                            start = before;
                            before = before.Prev;
                            if (before == first) goto Skip;

                            outX = start.OrgU - before.OrgU;
                            outY = start.OrgV - before.OrgV;
                        } while (outX == 0 && outY == 0);

                        orientPrev = FtCalc.ft_corner_orientation(inX, inY, outX, outY);
                    } while (orientPrev == 0);

                    first = start;
                    inX = outX;
                    inY = outY;

                    do
                    {
                        after = end;
                        do
                        {
                            do
                            {
                                end = after;
                                after = after.Next;
                                if (after == first) finished = true;

                                outX = after.OrgU - end.OrgU;
                                outY = after.OrgV - end.OrgV;
                            } while (outX == 0 && outY == 0);

                            orientCur = FtCalc.ft_corner_orientation(inX, inY, outX, outY);
                        } while (orientCur == 0);

                        if ((orientCur ^ orientPrev) < 0)
                        {
                            do
                            {
                                start.Flags |= PointInflex;
                                start = start.Next;
                            } while (start != end);

                            start.Flags |= PointInflex;
                        }

                        start = end;
                        end = after;
                        orientPrev = orientCur;
                        inX = outX;
                        inY = outY;
                    } while (!finished);

                Skip:
                    ;
                }
            }
        }

        private static int ComputeDir(int dx, int dy)
        {
            unchecked
            {
                int ax, ay;
                int result = DirNone;

                ax = (dx >= 0) ? dx : -dx;
                ay = (dy >= 0) ? dy : -dy;

                if (ay * 12 < ax)
                {
                    result = (dx >= 0) ? DirRight : DirLeft;
                }
                else if (ax * 12 < ay)
                {
                    result = (dy >= 0) ? DirUp : DirDown;
                }

                return result;
            }
        }

        private static void GlyphLoadPoints(PshGlyph glyph, int dimension)
        {
            PsOutlineView o = glyph.Outline;
            for (uint i = 0; i < glyph.NumPoints; i++)
            {
                PshPoint point = glyph.Points[i];
                FtVector vec = o.Points[o.PointOffset + i];
                point.Flags2 = 0;
                point.Hint = null;
                if (dimension == 0)
                {
                    point.OrgU = vec.X;
                    point.OrgV = vec.Y;
                }
                else
                {
                    point.OrgU = vec.Y;
                    point.OrgV = vec.X;
                }
            }
        }

        private static void GlyphSavePoints(PshGlyph glyph, int dimension)
        {
            PsOutlineView o = glyph.Outline;
            for (uint n = 0; n < glyph.NumPoints; n++)
            {
                PshPoint point = glyph.Points[n];
                int pi = o.PointOffset + (int)n;

                if (dimension == 0) o.Points[pi].X = point.CurU;
                else o.Points[pi].Y = point.CurU;

                if ((point.Flags2 & PointStrong) != 0) o.Tags[pi] |= (byte)(dimension == 0 ? 32 : 64);
            }
        }

        private static void GlyphInit(PshGlyph glyph, PsOutlineView outline, PsHints psHints, PshGlobals globals)
        {
            unchecked
            {
                glyph.NumPoints = (uint)outline.NPoints;
                glyph.NumContours = (uint)outline.NContours;
                glyph.Points = new PshPoint[glyph.NumPoints];
                glyph.Contours = new PshContour[glyph.NumContours];
                for (int i = 0; i < glyph.Points.Length; i++) glyph.Points[i] = new PshPoint { Index = i };
                for (int i = 0; i < glyph.Contours.Length; i++) glyph.Contours[i] = new PshContour();

                {
                    uint first = 0;
                    PshPoint[] points = glyph.Points;

                    for (uint n = 0; n < glyph.NumContours; n++)
                    {
                        uint next = (uint)(outline.Contours[outline.ContourOffset + n] + 1);
                        int count = (int)(next - first);
                        PshContour contour = glyph.Contours[n];

                        contour.Start = first < points.Length ? points[first] : null;
                        contour.Count = (uint)count;

                        if (count > 0)
                        {
                            int p = (int)first;

                            points[p].Prev = points[next - 1];
                            points[p].Contour = contour;

                            for (; count > 1; count--)
                            {
                                points[p].Next = points[p + 1];
                                points[p + 1].Prev = points[p];
                                p++;
                                points[p].Contour = contour;
                            }
                            points[p].Next = points[first];
                        }

                        first = next;
                    }
                }

                {
                    PshPoint[] points = glyph.Points;
                    FtVector[] vec = outline.Points;
                    int po = outline.PointOffset;

                    for (int n = 0; n < points.Length; n++)
                    {
                        PshPoint point = points[n];
                        // Points outside every contour cannot come from the decoders; keep them self-linked.
                        if (point.Prev == null) point.Prev = point;
                        if (point.Next == null) point.Next = point;

                        int nPrev = point.Prev.Index;
                        int nNext = point.Next.Index;
                        int dxi, dyi, dxo, dyo;

                        if ((outline.Tags[po + n] & FtConst.CurveTagOn) == 0) point.Flags = PointOff;

                        dxi = vec[po + n].X - vec[po + nPrev].X;
                        dyi = vec[po + n].Y - vec[po + nPrev].Y;

                        point.DirIn = (sbyte)ComputeDir(dxi, dyi);

                        dxo = vec[po + nNext].X - vec[po + n].X;
                        dyo = vec[po + nNext].Y - vec[po + n].Y;

                        point.DirOut = (sbyte)ComputeDir(dxo, dyo);

                        if ((point.Flags & PointOff) != 0)
                        {
                            point.Flags |= PointSmooth;
                        }
                        else if (point.DirIn == point.DirOut)
                        {
                            if (point.DirOut != DirNone || FtCalc.ft_corner_is_flat(dxi, dyi, dxo, dyo) != 0)
                                point.Flags |= PointSmooth;
                        }
                    }
                }

                glyph.Outline = outline;
                glyph.Globals = globals;

                GlyphLoadPoints(glyph, 0);
                GlyphComputeInflections(glyph);

                HintTableInit(glyph.HintTables[0], psHints.Dimension[0].Hints, psHints.Dimension[0].Masks,
                    psHints.Dimension[0].Counters);
                HintTableInit(glyph.HintTables[1], psHints.Dimension[1].Hints, psHints.Dimension[1].Masks,
                    psHints.Dimension[1].Counters);
            }
        }

        private static void GlyphComputeExtrema(PshGlyph glyph)
        {
            // The first loop may `goto Skip`, a label inside the body of the second loop: the first loop is then
            // abandoned and the second loop continues with the point following the contour index n.
            uint n;
            uint secondStart = 0;
            bool jumped = false;

            for (n = 0; n < glyph.NumContours; n++)
            {
                PshPoint first = glyph.Contours[n].Start;
                PshPoint point, before, after;

                if (glyph.Contours[n].Count == 0) continue;

                point = first;
                before = point;
                after = point;

                do
                {
                    before = before.Prev;
                    if (before == first)
                    {
                        jumped = true;
                        break;
                    }
                } while (before.OrgU == point.OrgU);

                if (jumped) break;

                first = point = before.Next;

                for (;;)
                {
                    after = point;
                    bool next = false;
                    do
                    {
                        after = after.Next;
                        if (after == first)
                        {
                            next = true;
                            break;
                        }
                    } while (after.OrgU == point.OrgU);

                    if (next) break;

                    bool extremum = false;
                    if (before.OrgU < point.OrgU)
                    {
                        if (after.OrgU < point.OrgU) extremum = true;
                    }
                    else
                    {
                        if (after.OrgU > point.OrgU) extremum = true;
                    }

                    if (extremum)
                    {
                        do
                        {
                            point.Flags2 |= PointExtremum;
                            point = point.Next;
                        } while (point != after);
                    }

                    before = after.Prev;
                    point = after;
                }
            }

            if (jumped) secondStart = n + 1;

            for (n = secondStart; n < glyph.NumPoints; n++)
            {
                PshPoint point = glyph.Points[n];
                PshPoint before = point;
                PshPoint after = point;
                bool skip = false;

                if ((point.Flags2 & PointExtremum) != 0)
                {
                    do
                    {
                        before = before.Prev;
                        if (before == point)
                        {
                            skip = true;
                            break;
                        }
                    } while (before.OrgV == point.OrgV);

                    if (!skip)
                    {
                        do
                        {
                            after = after.Next;
                            if (after == point)
                            {
                                skip = true;
                                break;
                            }
                        } while (after.OrgV == point.OrgV);
                    }
                }

                if (skip) continue;

                if (before.OrgV < point.OrgV && after.OrgV > point.OrgV)
                {
                    point.Flags2 |= PointPositive;
                }
                else if (before.OrgV > point.OrgV && after.OrgV < point.OrgV)
                {
                    point.Flags2 |= PointNegative;
                }
            }
        }

        private static void HintTableFindStrongPoints(PshHintTable table, PshGlyph glyph, int firstPoint, uint count,
            int threshold, int majorDir)
        {
            unchecked
            {
                PshHint[] sort = table.Sort;
                uint numHints = table.NumHints;
                int pi = firstPoint;

                for (; count > 0; count--, pi++)
                {
                    PshPoint point = glyph.Points[pi];
                    int pointDir = 0;
                    int orgU = point.OrgU;

                    if ((point.Flags2 & PointStrong) != 0) continue;

                    if (DirCompare(point.DirIn, majorDir)) pointDir = point.DirIn;
                    else if (DirCompare(point.DirOut, majorDir)) pointDir = point.DirOut;

                    if (pointDir != 0)
                    {
                        if (pointDir == majorDir)
                        {
                            for (uint nn = 0; nn < numHints; nn++)
                            {
                                PshHint hint = sort[nn];
                                int d = orgU - hint.OrgPos;

                                if (d < threshold && -d < threshold)
                                {
                                    point.Flags2 |= PointStrong;
                                    point.Flags2 |= PointEdgeMin;
                                    point.Hint = hint;
                                    break;
                                }
                            }
                        }
                        else if (pointDir == -majorDir)
                        {
                            for (uint nn = 0; nn < numHints; nn++)
                            {
                                PshHint hint = sort[nn];
                                int d = orgU - hint.OrgPos - hint.OrgLen;

                                if (d < threshold && -d < threshold)
                                {
                                    point.Flags2 |= PointStrong;
                                    point.Flags2 |= PointEdgeMax;
                                    point.Hint = hint;
                                    break;
                                }
                            }
                        }
                    }
                    else if ((point.Flags2 & PointExtremum) != 0)
                    {
                        uint minFlag, maxFlag;

                        if (majorDir == DirHorizontal)
                        {
                            minFlag = PointPositive;
                            maxFlag = PointNegative;
                        }
                        else
                        {
                            minFlag = PointNegative;
                            maxFlag = PointPositive;
                        }

                        if ((point.Flags2 & minFlag) != 0)
                        {
                            for (uint nn = 0; nn < numHints; nn++)
                            {
                                PshHint hint = sort[nn];
                                int d = orgU - hint.OrgPos;

                                if (d < threshold && -d < threshold)
                                {
                                    point.Flags2 |= PointEdgeMin;
                                    point.Hint = hint;
                                    point.Flags2 |= PointStrong;
                                    break;
                                }
                            }
                        }
                        else if ((point.Flags2 & maxFlag) != 0)
                        {
                            for (uint nn = 0; nn < numHints; nn++)
                            {
                                PshHint hint = sort[nn];
                                int d = orgU - hint.OrgPos - hint.OrgLen;

                                if (d < threshold && -d < threshold)
                                {
                                    point.Flags2 |= PointEdgeMax;
                                    point.Hint = hint;
                                    point.Flags2 |= PointStrong;
                                    break;
                                }
                            }
                        }

                        if (point.Hint == null)
                        {
                            for (uint nn = 0; nn < numHints; nn++)
                            {
                                PshHint hint = sort[nn];

                                if (orgU >= hint.OrgPos && orgU <= hint.OrgPos + hint.OrgLen)
                                {
                                    point.Hint = hint;
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        private const int StrongThreshold = 32;
        private const int StrongThresholdMaximum = 30;

        private static void GlyphFindStrongPoints(PshGlyph glyph, int dimension)
        {
            unchecked
            {
                PshHintTable table = glyph.HintTables[dimension];
                PsMask[] masks = table.HintMasks.Masks;
                int mask = 0;
                uint numMasks = table.HintMasks.NumMasks;
                uint first = 0;
                int majorDir = dimension == 0 ? DirVertical : DirHorizontal;
                PshDimension dim = glyph.Globals.Dimension[dimension];
                int scale = dim.ScaleMult;
                int threshold;

                threshold = FtCalc.FT_DivFix(StrongThreshold, scale);
                if (threshold > StrongThresholdMaximum) threshold = StrongThresholdMaximum;

                if (numMasks > 1 && glyph.NumPoints > 0)
                {
                    first = masks[mask].EndPoint > glyph.NumPoints ? glyph.NumPoints : masks[mask].EndPoint;
                    mask++;
                    for (; numMasks > 1; numMasks--, mask++)
                    {
                        uint next = masks[mask].EndPoint > glyph.NumPoints ? glyph.NumPoints : masks[mask].EndPoint;
                        int count = (int)(next - first);
                        if (count > 0)
                        {
                            HintTableActivateMask(table, masks[mask]);
                            HintTableFindStrongPoints(table, glyph, (int)first, (uint)count, threshold, majorDir);
                        }
                        first = next;
                    }
                }

                // After the loop above numMasks is 1 as well: the first mask is then applied to all points.
                if (numMasks == 1)
                {
                    HintTableActivateMask(table, table.HintMasks.Masks[0]);
                    HintTableFindStrongPoints(table, glyph, 0, glyph.NumPoints, threshold, majorDir);
                }

                for (uint i = 0; i < glyph.NumPoints; i++)
                {
                    PshPoint point = glyph.Points[i];
                    if (point.Hint != null && (point.Flags2 & PointStrong) == 0) point.Flags2 |= PointStrong;
                }
            }
        }

        private static void GlyphFindBluePoints(PshBlues blues, PshGlyph glyph)
        {
            unchecked
            {
                for (uint gi = 0; gi < glyph.NumPoints; gi++)
                {
                    PshPoint point = glyph.Points[gi];
                    int y;

                    if (!DirCompare(point.DirIn, DirHorizontal) && !DirCompare(point.DirOut, DirHorizontal)) continue;

                    if ((point.Flags2 & PointStrong) != 0) continue;

                    y = point.OrgU;

                    PshBlueTable table = blues.NormalTop;
                    uint blueCount = table.Count;
                    int zone = 0;

                    for (; blueCount > 0; blueCount--, zone++)
                    {
                        int delta = y - table.Zones[zone].OrgBottom;

                        if (delta < -blues.BlueFuzz) break;

                        if (y <= table.Zones[zone].OrgTop + blues.BlueFuzz)
                        {
                            if (blues.NoOvershoots || delta <= blues.BlueThreshold)
                            {
                                point.CurU = table.Zones[zone].CurBottom;
                                point.Flags2 |= PointStrong;
                                point.Flags2 |= PointFitted;
                            }
                        }
                    }

                    table = blues.NormalBottom;
                    blueCount = table.Count;
                    zone = (int)blueCount - 1;

                    for (; blueCount > 0; blueCount--, zone--)
                    {
                        int delta = table.Zones[zone].OrgTop - y;

                        if (delta < -blues.BlueFuzz) break;

                        if (y >= table.Zones[zone].OrgBottom - blues.BlueFuzz)
                        {
                            if (blues.NoOvershoots || delta < blues.BlueThreshold)
                            {
                                point.CurU = table.Zones[zone].CurTop;
                                point.Flags2 |= PointStrong;
                                point.Flags2 |= PointFitted;
                            }
                        }
                    }
                }
            }
        }

        private static void GlyphInterpolateStrongPoints(PshGlyph glyph, int dimension)
        {
            unchecked
            {
                PshDimension dim = glyph.Globals.Dimension[dimension];
                int scale = dim.ScaleMult;

                for (uint i = 0; i < glyph.NumPoints; i++)
                {
                    PshPoint point = glyph.Points[i];
                    PshHint hint = point.Hint;

                    if (hint != null)
                    {
                        int delta;

                        if ((point.Flags2 & PointEdgeMin) != 0)
                        {
                            point.CurU = hint.CurPos;
                        }
                        else if ((point.Flags2 & PointEdgeMax) != 0)
                        {
                            point.CurU = hint.CurPos + hint.CurLen;
                        }
                        else
                        {
                            delta = point.OrgU - hint.OrgPos;

                            if (delta <= 0)
                                point.CurU = hint.CurPos + FtCalc.FT_MulFix(delta, scale);
                            else if (delta >= hint.OrgLen)
                                point.CurU = hint.CurPos + hint.CurLen + FtCalc.FT_MulFix(delta - hint.OrgLen, scale);
                            else
                                point.CurU = hint.CurPos + FtCalc.FT_MulDiv(delta, hint.CurLen, hint.OrgLen);
                        }
                        point.Flags2 |= PointFitted;
                    }
                }
            }
        }

        private static void GlyphInterpolateNormalPoints(PshGlyph glyph, int dimension)
        {
            unchecked
            {
                PshDimension dim = glyph.Globals.Dimension[dimension];
                int scale = dim.ScaleMult;

                PshPoint[] points = glyph.Points;
                int numPoints = (int)glyph.NumPoints;
                uint numStrongs = 0;

                for (int p = 0; p < numPoints; p++)
                {
                    if ((points[p].Flags2 & PointStrong) != 0) numStrongs++;
                }

                if (numStrongs == 0) return;

                PshPoint[] strongs = new PshPoint[numStrongs];

                numStrongs = 0;
                for (int p = 0; p < numPoints; p++)
                {
                    PshPoint point = points[p];
                    if ((point.Flags2 & PointStrong) == 0) continue;

                    int insert;
                    for (insert = (int)numStrongs; insert > 0; insert--)
                    {
                        if (strongs[insert - 1].OrgU <= point.OrgU) break;

                        strongs[insert] = strongs[insert - 1];
                    }
                    strongs[insert] = point;
                    numStrongs++;
                }

                for (int p = 0; p < numPoints; p++)
                {
                    PshPoint point = points[p];

                    if ((point.Flags2 & PointStrong) != 0) continue;

                    if ((point.Flags & PointSmooth) != 0)
                    {
                        if (point.DirIn == DirNone || point.DirIn != point.DirOut) continue;

                        if ((point.Flags2 & PointExtremum) == 0 && (point.Flags & PointInflex) == 0) continue;

                        point.Flags &= ~PointSmooth;
                    }

                    {
                        PshPoint before, after;
                        uint nn;

                        for (nn = 0; nn < numStrongs; nn++)
                            if (strongs[nn].OrgU > point.OrgU) break;

                        if (nn == 0)
                        {
                            after = strongs[0];

                            point.CurU = after.CurU + FtCalc.FT_MulFix(point.OrgU - after.OrgU, scale);
                        }
                        else
                        {
                            before = strongs[nn - 1];

                            for (nn = numStrongs; nn > 0; nn--)
                                if (strongs[nn - 1].OrgU < point.OrgU) break;

                            if (nn == numStrongs)
                            {
                                before = strongs[nn - 1];

                                point.CurU = before.CurU + FtCalc.FT_MulFix(point.OrgU - before.OrgU, scale);
                            }
                            else
                            {
                                int u;

                                after = strongs[nn];

                                u = point.OrgU;

                                if (u == before.OrgU) point.CurU = before.CurU;
                                else if (u == after.OrgU) point.CurU = after.CurU;
                                else
                                    point.CurU = before.CurU + FtCalc.FT_MulDiv(u - before.OrgU, after.CurU - before.CurU,
                                        after.OrgU - before.OrgU);
                            }
                        }
                        point.Flags2 |= PointFitted;
                    }
                }
            }
        }

        private static void GlyphInterpolateOtherPoints(PshGlyph glyph, int dimension)
        {
            unchecked
            {
                PshDimension dim = glyph.Globals.Dimension[dimension];
                int scale = dim.ScaleMult;
                int delta = dim.ScaleDelta;
                PshPoint[] points = glyph.Points;

                for (uint c = 0; c < glyph.NumContours; c++)
                {
                    PshContour contour = glyph.Contours[c];
                    PshPoint start = contour.Start;
                    PshPoint first, next, point;
                    uint fitCount;

                    int startIdx = start != null ? start.Index : 0;
                    int nextIdx = startIdx + (int)contour.Count;
                    fitCount = 0;
                    first = null;

                    for (int pi = startIdx; pi < nextIdx; pi++)
                    {
                        if ((points[pi].Flags2 & PointFitted) != 0)
                        {
                            if (first == null) first = points[pi];

                            fitCount++;
                        }
                    }

                    if (fitCount < 2)
                    {
                        if (fitCount == 1) delta = first.CurU - FtCalc.FT_MulFix(first.OrgU, scale);

                        for (int pi = startIdx; pi < nextIdx; pi++)
                            if (points[pi] != first) points[pi].CurU = FtCalc.FT_MulFix(points[pi].OrgU, scale) + delta;

                        continue;
                    }

                    start = first;
                    bool nextContour = false;
                    do
                    {
                        point = first;

                        for (;;)
                        {
                            next = first.Next;
                            if (next == start)
                            {
                                nextContour = true;
                                break;
                            }

                            if ((next.Flags2 & PointFitted) == 0) break;

                            first = next;
                        }
                        if (nextContour) break;

                        for (;;)
                        {
                            next = next.Next;
                            if ((next.Flags2 & PointFitted) != 0) break;
                        }

                        {
                            int orgA, orgAb, curA, curAb;
                            int orgC, orgAc, curC;
                            int scaleAb;

                            if (first.OrgU <= next.OrgU)
                            {
                                orgA = first.OrgU;
                                curA = first.CurU;
                                orgAb = next.OrgU - orgA;
                                curAb = next.CurU - curA;
                            }
                            else
                            {
                                orgA = next.OrgU;
                                curA = next.CurU;
                                orgAb = first.OrgU - orgA;
                                curAb = first.CurU - curA;
                            }

                            scaleAb = 0x10000;
                            if (orgAb > 0) scaleAb = FtCalc.FT_DivFix(curAb, orgAb);

                            point = first.Next;
                            do
                            {
                                orgC = point.OrgU;
                                orgAc = orgC - orgA;

                                if (orgAc <= 0)
                                    curC = curA + FtCalc.FT_MulFix(orgAc, scale);
                                else if (orgAc >= orgAb)
                                    curC = curA + curAb + FtCalc.FT_MulFix(orgAc - orgAb, scale);
                                else
                                    curC = curA + FtCalc.FT_MulFix(orgAc, scaleAb);

                                point.CurU = curC;

                                point = point.Next;
                            } while (point != next);
                        }

                        first = next;
                    } while (first != start);
                }
            }
        }

        /// <summary>
        /// ps_hints_apply: hints the outline (font units, y up) with the recorded hints; the result is in 26.6 pixels.
        /// </summary>
        public static int Apply(PsHints psHints, PsOutlineView outline, PshGlobals globals, FtRenderMode hintMode)
        {
            unchecked
            {
                var glyph = new PshGlyph();

                if (outline.NPoints == 0 || outline.NContours == 0) return FtErr.Ok;

                GlyphInit(glyph, outline, psHints, globals);

                {
                    PshDimension dimX = glyph.Globals.Dimension[0];
                    PshDimension dimY = glyph.Globals.Dimension[1];

                    int xScale = dimX.ScaleMult;
                    int yScale = dimY.ScaleMult;

                    int oldXScale = xScale;
                    int oldYScale = yScale;

                    int scaled;
                    int fitted;

                    bool rescale = false;

                    scaled = FtCalc.FT_MulFix(globals.Blues.NormalTop.Zones[0].OrgRef, yScale);
                    fitted = FtConst.PixRound(scaled);

                    if (fitted != 0 && scaled != fitted)
                    {
                        rescale = true;

                        yScale = FtCalc.FT_MulDiv(yScale, fitted, scaled);

                        if (fitted < scaled) xScale -= xScale / 50;

                        glyph.Globals.SetScale(xScale, yScale, 0, 0);
                    }

                    glyph.DoHorzHints = true;
                    glyph.DoVertHints = true;

                    glyph.DoHorzSnapping = hintMode == FtRenderMode.Mono || hintMode == FtRenderMode.Lcd;
                    glyph.DoVertSnapping = hintMode == FtRenderMode.Mono || hintMode == FtRenderMode.LcdV;
                    glyph.DoStemAdjust = hintMode != FtRenderMode.Light;

                    for (int dimension = 0; dimension < 2; dimension++)
                    {
                        GlyphLoadPoints(glyph, dimension);

                        GlyphComputeExtrema(glyph);

                        HintTableAlignHints(glyph.HintTables[dimension], glyph.Globals, dimension, glyph);

                        GlyphFindStrongPoints(glyph, dimension);
                        if (dimension == 1) GlyphFindBluePoints(globals.Blues, glyph);
                        GlyphInterpolateStrongPoints(glyph, dimension);
                        GlyphInterpolateNormalPoints(glyph, dimension);
                        GlyphInterpolateOtherPoints(glyph, dimension);

                        GlyphSavePoints(glyph, dimension);

                        if (rescale) glyph.Globals.SetScale(oldXScale, oldYScale, 0, 0);
                    }
                }

                return FtErr.Ok;
            }
        }
    }
}
