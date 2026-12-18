// Ported from FreeType 2.4.3 src/pshinter/pshglob.c, pshglob.h (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The global hinting data of the PostScript hinter: blue zones and standard stem widths, built from the Private
// dictionary (T1_Private / PS_Private) and rescaled for every size.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>The Private dictionary values the hinter needs (the PS_PrivateRec fields used by psh_globals_new).</summary>
    public sealed class PsPrivate
    {
        /// <summary>BlueValues (at most 14 entries, an even count is used).</summary>
        public short[] BlueValues = new short[14];
        public int NumBlueValues;
        public short[] OtherBlues = new short[10];
        public int NumOtherBlues;
        public short[] FamilyBlues = new short[14];
        public int NumFamilyBlues;
        public short[] FamilyOtherBlues = new short[10];
        public int NumFamilyOtherBlues;

        /// <summary>BlueScale as a 16.16 value multiplied by 1000 (PS_Conv_ToFixed with power_ten 3).</summary>
        public int BlueScale;
        public int BlueShift;
        public int BlueFuzz;

        /// <summary>StdVW (standard_width: the vertical stem width, used for the x dimension).</summary>
        public ushort StandardWidth;
        /// <summary>StdHW (standard_height).</summary>
        public ushort StandardHeight;
        public short[] SnapWidths = new short[13];
        public int NumSnapWidths;
        public short[] SnapHeights = new short[13];
        public int NumSnapHeights;
    }

    internal struct PshWidth
    {
        public int Org;
        public int Cur;
        public int Fit;
    }

    internal sealed class PshDimension
    {
        public uint StdwCount;
        public PshWidth[] Widths = new PshWidth[16];
        public int ScaleMult;
        public int ScaleDelta;
    }

    internal struct PshBlueZone
    {
        public int OrgRef;
        public int OrgDelta;
        public int OrgTop;
        public int OrgBottom;

        public int CurRef;
        public int CurDelta;
        public int CurBottom;
        public int CurTop;
    }

    internal sealed class PshBlueTable
    {
        public uint Count;
        // One spare slot: the C code writes zone[count] without a bounds check.
        public PshBlueZone[] Zones = new PshBlueZone[17];
    }

    internal sealed class PshBlues
    {
        public PshBlueTable NormalTop = new PshBlueTable();
        public PshBlueTable NormalBottom = new PshBlueTable();
        public PshBlueTable FamilyTop = new PshBlueTable();
        public PshBlueTable FamilyBottom = new PshBlueTable();

        public int BlueScale;
        public int BlueShift;
        public int BlueThreshold;
        public int BlueFuzz;
        public bool NoOvershoots;
    }

    internal struct PshAlignment
    {
        public int Align;
        public int AlignTop;
        public int AlignBot;
    }

    /// <summary>PSH_GlobalsRec: the hinter globals of one size of one font (one per subfont for CID-keyed CFF).</summary>
    public sealed class PshGlobals
    {
        internal const int BlueAlignNone = 0;
        internal const int BlueAlignTop = 1;
        internal const int BlueAlignBot = 2;

        internal readonly PshDimension[] Dimension = { new PshDimension(), new PshDimension() };
        internal readonly PshBlues Blues = new PshBlues();

        /// <summary>psh_globals_new.</summary>
        public PshGlobals(PsPrivate priv)
        {
            unchecked
            {
                {
                    PshDimension dim = Dimension[1];
                    int w = 0;
                    dim.Widths[w].Org = priv.StandardWidth;
                    w++;
                    for (int count = 0; count < priv.NumSnapWidths; count++, w++) dim.Widths[w].Org = priv.SnapWidths[count];
                    dim.StdwCount = (uint)(priv.NumSnapWidths + 1);
                }

                {
                    PshDimension dim = Dimension[0];
                    int w = 0;
                    dim.Widths[w].Org = priv.StandardHeight;
                    w++;
                    for (int count = 0; count < priv.NumSnapHeights; count++, w++) dim.Widths[w].Org = priv.SnapHeights[count];
                    dim.StdwCount = (uint)(priv.NumSnapHeights + 1);
                }

                BluesSetZones(Blues, (uint)priv.NumBlueValues, priv.BlueValues, (uint)priv.NumOtherBlues, priv.OtherBlues,
                    priv.BlueFuzz, false);
                BluesSetZones(Blues, (uint)priv.NumFamilyBlues, priv.FamilyBlues, (uint)priv.NumFamilyOtherBlues,
                    priv.FamilyOtherBlues, priv.BlueFuzz, true);

                Blues.BlueScale = priv.BlueScale;
                Blues.BlueShift = priv.BlueShift;
                Blues.BlueFuzz = priv.BlueFuzz;

                Dimension[0].ScaleMult = 0;
                Dimension[0].ScaleDelta = 0;
                Dimension[1].ScaleMult = 0;
                Dimension[1].ScaleDelta = 0;
            }
        }

        private static void ScaleWidths(PshGlobals globals, int direction)
        {
            unchecked
            {
                PshDimension dim = globals.Dimension[direction];
                uint count = dim.StdwCount;
                int scale = dim.ScaleMult;
                int w = 0;

                if (count > 0)
                {
                    dim.Widths[0].Cur = FtCalc.FT_MulFix(dim.Widths[0].Org, scale);
                    dim.Widths[0].Fit = FtConst.PixRound(dim.Widths[0].Cur);

                    w++;
                    count--;

                    for (; count > 0; count--, w++)
                    {
                        int ww = FtCalc.FT_MulFix(dim.Widths[w].Org, scale);
                        int dist = ww - dim.Widths[0].Cur;

                        if (dist < 0) dist = -dist;
                        if (dist < 128) ww = dim.Widths[0].Cur;

                        dim.Widths[w].Cur = ww;
                        dim.Widths[w].Fit = FtConst.PixRound(ww);
                    }
                }
            }
        }

        private static void BluesSetZones0(bool isOthers, uint readCount, short[] read, PshBlueTable topTable,
            PshBlueTable botTable)
        {
            unchecked
            {
                uint countTop = topTable.Count;
                uint countBot = botTable.Count;
                bool first = true;
                int r = 0;

                for (; readCount > 1; readCount -= 2)
                {
                    int reference, delta;
                    uint count;
                    PshBlueZone[] zones;
                    bool top = false;

                    if (first || isOthers)
                    {
                        reference = read[r + 1];
                        delta = read[r] - reference;

                        zones = botTable.Zones;
                        count = countBot;
                        first = false;
                    }
                    else
                    {
                        reference = read[r];
                        delta = read[r + 1] - reference;

                        zones = topTable.Zones;
                        count = countTop;
                        top = true;
                    }

                    int zone = 0;
                    bool skip = false;
                    for (; count > 0; count--, zone++)
                    {
                        if (reference < zones[zone].OrgRef) break;

                        if (reference == zones[zone].OrgRef)
                        {
                            int delta0 = zones[zone].OrgDelta;

                            if (delta < 0)
                            {
                                if (delta < delta0) zones[zone].OrgDelta = delta;
                            }
                            else
                            {
                                if (delta > delta0) zones[zone].OrgDelta = delta;
                            }
                            skip = true;
                            break;
                        }
                    }

                    if (!skip)
                    {
                        for (; count > 0; count--) zones[zone + (int)count] = zones[zone + (int)count - 1];

                        zones[zone].OrgRef = reference;
                        zones[zone].OrgDelta = delta;

                        if (top) countTop++;
                        else countBot++;
                    }

                    r += 2;
                }

                topTable.Count = countTop;
                botTable.Count = countBot;
            }
        }

        private static void BluesSetZones(PshBlues target, uint count, short[] blues, uint countOthers, short[] otherBlues,
            int fuzz, bool family)
        {
            unchecked
            {
                PshBlueTable topTable, botTable;

                if (family)
                {
                    topTable = target.FamilyTop;
                    botTable = target.FamilyBottom;
                }
                else
                {
                    topTable = target.NormalTop;
                    botTable = target.NormalBottom;
                }

                topTable.Count = 0;
                botTable.Count = 0;

                BluesSetZones0(false, count, blues, topTable, botTable);
                BluesSetZones0(true, countOthers, otherBlues, topTable, botTable);

                int countTop = (int)topTable.Count;
                int countBot = (int)botTable.Count;

                if (countTop > 0)
                {
                    int zone = 0;
                    for (int c = countTop; c > 0; c--, zone++)
                    {
                        if (c > 1)
                        {
                            int delta = topTable.Zones[zone + 1].OrgRef - topTable.Zones[zone].OrgRef;
                            if (topTable.Zones[zone].OrgDelta > delta) topTable.Zones[zone].OrgDelta = delta;
                        }

                        topTable.Zones[zone].OrgBottom = topTable.Zones[zone].OrgRef;
                        topTable.Zones[zone].OrgTop = topTable.Zones[zone].OrgDelta + topTable.Zones[zone].OrgRef;
                    }
                }

                if (countBot > 0)
                {
                    int zone = 0;
                    for (int c = countBot; c > 0; c--, zone++)
                    {
                        if (c > 1)
                        {
                            int delta = botTable.Zones[zone].OrgRef - botTable.Zones[zone + 1].OrgRef;
                            if (botTable.Zones[zone].OrgDelta < delta) botTable.Zones[zone].OrgDelta = delta;
                        }

                        botTable.Zones[zone].OrgTop = botTable.Zones[zone].OrgRef;
                        botTable.Zones[zone].OrgBottom = botTable.Zones[zone].OrgDelta + botTable.Zones[zone].OrgRef;
                    }
                }

                {
                    PshBlueZone[] zones = topTable.Zones;
                    int zone = 0;
                    int cnt = countTop;

                    for (int dim = 1; dim >= 0; dim--)
                    {
                        if (cnt > 0)
                        {
                            zones[zone].OrgBottom -= fuzz;

                            int top = zones[zone].OrgTop;

                            for (cnt--; cnt > 0; cnt--)
                            {
                                int bot = zones[zone + 1].OrgBottom;
                                int delta = bot - top;

                                if (delta < 2 * fuzz)
                                {
                                    int v = top + delta / 2;
                                    zones[zone].OrgTop = v;
                                    zones[zone + 1].OrgBottom = v;
                                }
                                else
                                {
                                    zones[zone].OrgTop = top + fuzz;
                                    zones[zone + 1].OrgBottom = bot - fuzz;
                                }

                                zone++;
                                top = zones[zone].OrgTop;
                            }

                            zones[zone].OrgTop = top + fuzz;
                        }
                        zones = botTable.Zones;
                        zone = 0;
                        cnt = countBot;
                    }
                }
            }
        }

        private static void BluesScaleZones(PshBlues blues, int scale, int delta)
        {
            unchecked
            {
                if (scale >= 0x20C49BA)
                    blues.NoOvershoots = scale < blues.BlueScale * 8 / 125;
                else
                    blues.NoOvershoots = scale * 125 < blues.BlueScale * 8;

                {
                    int threshold = blues.BlueShift;

                    while (threshold > 0 && FtCalc.FT_MulFix(threshold, scale) > 32) threshold--;

                    blues.BlueThreshold = threshold;
                }

                for (int num = 0; num < 4; num++)
                {
                    PshBlueTable table;
                    switch (num)
                    {
                        case 0: table = blues.NormalTop; break;
                        case 1: table = blues.NormalBottom; break;
                        case 2: table = blues.FamilyTop; break;
                        default: table = blues.FamilyBottom; break;
                    }

                    for (int z = 0; z < table.Count; z++)
                    {
                        table.Zones[z].CurTop = FtCalc.FT_MulFix(table.Zones[z].OrgTop, scale) + delta;
                        table.Zones[z].CurBottom = FtCalc.FT_MulFix(table.Zones[z].OrgBottom, scale) + delta;
                        table.Zones[z].CurRef = FtCalc.FT_MulFix(table.Zones[z].OrgRef, scale) + delta;
                        table.Zones[z].CurDelta = FtCalc.FT_MulFix(table.Zones[z].OrgDelta, scale);

                        table.Zones[z].CurRef = FtConst.PixRound(table.Zones[z].CurRef);
                    }
                }

                for (int num = 0; num < 2; num++)
                {
                    PshBlueTable normal, family;
                    if (num == 0)
                    {
                        normal = blues.NormalTop;
                        family = blues.FamilyTop;
                    }
                    else
                    {
                        normal = blues.NormalBottom;
                        family = blues.FamilyBottom;
                    }

                    for (int z1 = 0; z1 < normal.Count; z1++)
                    {
                        for (int z2 = 0; z2 < family.Count; z2++)
                        {
                            int Delta = normal.Zones[z1].OrgRef - family.Zones[z2].OrgRef;
                            if (Delta < 0) Delta = -Delta;

                            if (FtCalc.FT_MulFix(Delta, scale) < 64)
                            {
                                normal.Zones[z1].CurTop = family.Zones[z2].CurTop;
                                normal.Zones[z1].CurBottom = family.Zones[z2].CurBottom;
                                normal.Zones[z1].CurRef = family.Zones[z2].CurRef;
                                normal.Zones[z1].CurDelta = family.Zones[z2].CurDelta;
                                break;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>psh_blues_snap_stem.</summary>
        internal static void BluesSnapStem(PshBlues blues, int stemTop, int stemBot, ref PshAlignment alignment)
        {
            unchecked
            {
                alignment.Align = BlueAlignNone;

                bool noShoots = blues.NoOvershoots;

                PshBlueTable table = blues.NormalTop;
                uint count = table.Count;
                int zone = 0;

                for (; count > 0; count--, zone++)
                {
                    int delta = stemTop - table.Zones[zone].OrgBottom;
                    if (delta < -blues.BlueFuzz) break;

                    if (stemTop <= table.Zones[zone].OrgTop + blues.BlueFuzz)
                    {
                        if (noShoots || delta <= blues.BlueThreshold)
                        {
                            alignment.Align |= BlueAlignTop;
                            alignment.AlignTop = table.Zones[zone].CurRef;
                        }
                        break;
                    }
                }

                table = blues.NormalBottom;
                count = table.Count;
                zone = (int)count - 1;

                for (; count > 0; count--, zone--)
                {
                    int delta = table.Zones[zone].OrgTop - stemBot;
                    if (delta < -blues.BlueFuzz) break;

                    if (stemBot >= table.Zones[zone].OrgBottom - blues.BlueFuzz)
                    {
                        if (noShoots || delta < blues.BlueThreshold)
                        {
                            alignment.Align |= BlueAlignBot;
                            alignment.AlignBot = table.Zones[zone].CurRef;
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>psh_globals_set_scale: (re)computes the scaled widths and blue zones for a size.</summary>
        public int SetScale(int xScale, int yScale, int xDelta, int yDelta)
        {
            PshDimension dim = Dimension[0];
            if (xScale != dim.ScaleMult || xDelta != dim.ScaleDelta)
            {
                dim.ScaleMult = xScale;
                dim.ScaleDelta = xDelta;

                ScaleWidths(this, 0);
            }

            dim = Dimension[1];
            if (yScale != dim.ScaleMult || yDelta != dim.ScaleDelta)
            {
                dim.ScaleMult = yScale;
                dim.ScaleDelta = yDelta;

                ScaleWidths(this, 1);
                BluesScaleZones(Blues, yScale, yDelta);
            }

            return 0;
        }
    }
}
