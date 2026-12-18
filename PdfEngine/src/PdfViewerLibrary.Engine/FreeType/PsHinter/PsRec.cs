// Ported from FreeType 2.4.3 src/pshinter/pshrec.c, pshrec.h (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The hint recorder of the PostScript hinter: collects the stems (hstem/vstem/hstem3/vstem3/hstemhm/vstemhm), the hint
// masks (hintmask, Type 1 hint replacement) and the counter masks (cntrmask, stem3) of one charstring. The C code keeps
// the tables in a module-wide PS_HintsRec that is reused by every glyph load, and its mask byte arrays are never
// cleared when a mask slot is recycled; both behaviours are reproduced (PsHints is reused, PsMask.Bytes is retained).
// Memory allocation failures of the C code cannot happen with managed arrays and are not modelled.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>PS_Hint_Type.</summary>
    internal enum PsHintType
    {
        Type1 = 1,
        Type2 = 2,
    }

    /// <summary>PS_HintRec.</summary>
    internal struct PsHintRec
    {
        public int Pos;
        public int Len;
        public uint Flags;
    }

    internal static class PsHintFlags
    {
        public const uint Ghost = 1;
        public const uint Bottom = 2;
    }

    /// <summary>PS_Hint_TableRec.</summary>
    internal sealed class PsHintTable
    {
        public uint NumHints;
        public uint MaxHints;
        public PsHintRec[] Hints = new PsHintRec[0];
    }

    /// <summary>PS_MaskRec.</summary>
    internal sealed class PsMask
    {
        public uint NumBits;
        public uint MaxBits;
        public byte[] Bytes;
        public uint EndPoint;
    }

    /// <summary>PS_Mask_TableRec.</summary>
    internal sealed class PsMaskTable
    {
        public uint NumMasks;
        public uint MaxMasks;
        public PsMask[] Masks = new PsMask[0];
    }

    /// <summary>PS_DimensionRec.</summary>
    internal sealed class PsDimension
    {
        public PsHintTable Hints = new PsHintTable();
        public PsMaskTable Masks = new PsMaskTable();
        public PsMaskTable Counters = new PsMaskTable();
    }

    /// <summary>PS_HintsRec and the T1/T2 hint recorder functions (t1_hints_funcs_init / t2_hints_funcs_init).</summary>
    internal sealed class PsHints
    {
        public int Error;
        public PsHintType HintType;
        public readonly PsDimension[] Dimension = { new PsDimension(), new PsDimension() };

        private static uint PadCeil8(uint x) { return unchecked((x + 7) & ~7u); }

        // ---- hint table ----

        private static void HintTableEnsure(PsHintTable table, uint count)
        {
            uint oldMax = table.MaxHints;
            uint newMax = count;
            if (newMax > oldMax)
            {
                newMax = PadCeil8(newMax);
                var n = new PsHintRec[newMax];
                Array.Copy(table.Hints, n, table.Hints.Length);
                table.Hints = n;
                table.MaxHints = newMax;
            }
        }

        private static int HintTableAlloc(PsHintTable table)
        {
            uint count = table.NumHints;
            count++;
            if (count >= table.MaxHints) HintTableEnsure(table, count);
            int i = (int)count - 1;
            table.Hints[i].Pos = 0;
            table.Hints[i].Len = 0;
            table.Hints[i].Flags = 0;
            table.NumHints = count;
            return i;
        }

        // ---- masks ----

        private static void MaskEnsure(PsMask mask, uint count)
        {
            uint oldMax = (mask.MaxBits + 7) >> 3;
            uint newMax = (count + 7) >> 3;
            if (newMax > oldMax)
            {
                newMax = PadCeil8(newMax);
                var n = new byte[newMax];
                if (mask.Bytes != null) Array.Copy(mask.Bytes, n, Math.Min(mask.Bytes.Length, n.Length));
                mask.Bytes = n;
                mask.MaxBits = newMax * 8;
            }
        }

        private static int MaskTestBit(PsMask mask, int idx)
        {
            if ((uint)idx >= mask.NumBits) return 0;
            return mask.Bytes[idx >> 3] & (0x80 >> (idx & 7));
        }

        private static void MaskClearBit(PsMask mask, int idx)
        {
            if ((uint)idx >= mask.NumBits) return;
            int p = idx >> 3;
            mask.Bytes[p] = (byte)(mask.Bytes[p] & ~(0x80 >> (idx & 7)));
        }

        private static void MaskSetBit(PsMask mask, int idx)
        {
            if (idx < 0) return;
            if ((uint)idx >= mask.NumBits)
            {
                MaskEnsure(mask, (uint)idx + 1);
                mask.NumBits = (uint)idx + 1;
            }
            int p = idx >> 3;
            mask.Bytes[p] = (byte)(mask.Bytes[p] | (0x80 >> (idx & 7)));
        }

        private static void MaskTableEnsure(PsMaskTable table, uint count)
        {
            uint oldMax = table.MaxMasks;
            uint newMax = count;
            if (newMax > oldMax)
            {
                newMax = PadCeil8(newMax);
                var n = new PsMask[newMax];
                Array.Copy(table.Masks, n, table.Masks.Length);
                for (int i = table.Masks.Length; i < n.Length; i++) n[i] = new PsMask();
                table.Masks = n;
                table.MaxMasks = newMax;
            }
        }

        private static PsMask MaskTableAlloc(PsMaskTable table)
        {
            uint count = table.NumMasks;
            count++;
            if (count > table.MaxMasks) MaskTableEnsure(table, count);
            PsMask mask = table.Masks[count - 1];
            mask.NumBits = 0;
            mask.EndPoint = 0;
            table.NumMasks = count;
            return mask;
        }

        private static PsMask MaskTableLast(PsMaskTable table)
        {
            uint count = table.NumMasks;
            if (count == 0) return MaskTableAlloc(table);
            return table.Masks[count - 1];
        }

        private static void MaskTableSetBits(PsMaskTable table, byte[] source, int sourceOffset, uint bitPos, uint bitCount)
        {
            PsMask mask = MaskTableLast(table);
            MaskEnsure(mask, bitCount);
            mask.NumBits = bitCount;

            int read = sourceOffset + (int)(bitPos >> 3);
            int rmask = 0x80 >> (int)(bitPos & 7);
            int write = 0;
            int wmask = 0x80;
            byte[] wb = mask.Bytes;

            for (; bitCount > 0; bitCount--)
            {
                int val = wb[write] & ~wmask;
                if ((source[read] & rmask) != 0) val |= wmask;
                wb[write] = (byte)val;

                rmask >>= 1;
                if (rmask == 0)
                {
                    read++;
                    rmask = 0x80;
                }

                wmask >>= 1;
                if (wmask == 0)
                {
                    write++;
                    wmask = 0x80;
                }
            }
        }

        private static int MaskTableTestIntersect(PsMaskTable table, int index1, int index2)
        {
            PsMask mask1 = table.Masks[index1];
            PsMask mask2 = table.Masks[index2];
            byte[] p1 = mask1.Bytes;
            byte[] p2 = mask2.Bytes;
            int i1 = 0, i2 = 0;
            uint count1 = mask1.NumBits;
            uint count2 = mask2.NumBits;

            uint count = (count1 <= count2) ? count1 : count2;
            for (; count >= 8; count -= 8)
            {
                if ((p1[i1] & p2[i2]) != 0) return 1;
                i1++;
                i2++;
            }

            if (count == 0) return 0;
            return (p1[i1] & p2[i2]) & ~(0xFF >> (int)count);
        }

        private static void MaskTableMerge(PsMaskTable table, int index1, int index2)
        {
            if (index1 > index2)
            {
                int temp = index1;
                index1 = index2;
                index2 = temp;
            }

            if (index1 < index2 && index1 >= 0 && index2 < (int)table.NumMasks)
            {
                PsMask mask1 = table.Masks[index1];
                PsMask mask2 = table.Masks[index2];
                uint count1 = mask1.NumBits;
                uint count2 = mask2.NumBits;

                if (count2 > 0)
                {
                    if (count2 > count1)
                    {
                        MaskEnsure(mask1, count2);
                        for (uint pos = count1; pos < count2; pos++) MaskClearBit(mask1, (int)pos);
                    }

                    byte[] read = mask2.Bytes;
                    byte[] write = mask1.Bytes;
                    int n = (int)((count2 + 7) >> 3);
                    for (int i = 0; i < n; i++) write[i] = (byte)(write[i] | read[i]);
                }

                mask2.NumBits = 0;
                mask2.EndPoint = 0;

                int delta = (int)table.NumMasks - 1 - index2;
                if (delta > 0)
                {
                    PsMask dummy = mask2;
                    Array.Copy(table.Masks, index2 + 1, table.Masks, index2, delta);
                    table.Masks[index2 + delta] = dummy;
                }

                table.NumMasks--;
            }
        }

        private static void MaskTableMergeAll(PsMaskTable table)
        {
            for (int index1 = (int)table.NumMasks - 1; index1 > 0; index1--)
            {
                for (int index2 = index1 - 1; index2 >= 0; index2--)
                {
                    if (MaskTableTestIntersect(table, index1, index2) != 0)
                    {
                        MaskTableMerge(table, index2, index1);
                        break;
                    }
                }
            }
        }

        // ---- dimension ----

        private static void DimensionInit(PsDimension dimension)
        {
            dimension.Hints.NumHints = 0;
            dimension.Masks.NumMasks = 0;
            dimension.Counters.NumMasks = 0;
        }

        private static void DimensionEndMask(PsDimension dim, uint endPoint)
        {
            uint count = dim.Masks.NumMasks;
            if (count > 0) dim.Masks.Masks[count - 1].EndPoint = endPoint;
        }

        private static void DimensionResetMask(PsDimension dim, uint endPoint)
        {
            DimensionEndMask(dim, endPoint);
            MaskTableAlloc(dim.Masks);
        }

        private static void DimensionSetMaskBits(PsDimension dim, byte[] source, int sourceOffset, uint sourcePos,
            uint sourceBits, uint endPoint)
        {
            DimensionResetMask(dim, endPoint);
            MaskTableSetBits(dim.Masks, source, sourceOffset, sourcePos, sourceBits);
        }

        private static int DimensionAddT1Stem(PsDimension dim, int pos, int len, bool wantIndex)
        {
            unchecked
            {
                uint flags = 0;

                if (len < 0)
                {
                    flags |= PsHintFlags.Ghost;
                    if (len == -21)
                    {
                        flags |= PsHintFlags.Bottom;
                        pos += len;
                    }
                    len = 0;
                }

                uint max = dim.Hints.NumHints;
                uint idx;
                for (idx = 0; idx < max; idx++)
                {
                    if (dim.Hints.Hints[idx].Pos == pos && dim.Hints.Hints[idx].Len == len) break;
                }

                if (idx >= max)
                {
                    int h = HintTableAlloc(dim.Hints);
                    dim.Hints.Hints[h].Pos = pos;
                    dim.Hints.Hints[h].Len = len;
                    dim.Hints.Hints[h].Flags = flags;
                }

                PsMask mask = MaskTableLast(dim.Masks);
                MaskSetBit(mask, (int)idx);

                return wantIndex ? (int)idx : -1;
            }
        }

        private static void DimensionAddCounter(PsDimension dim, int hint1, int hint2, int hint3)
        {
            uint count = dim.Counters.NumMasks;
            int ci = 0;
            PsMask counter = null;

            for (; count > 0; count--, ci++)
            {
                counter = dim.Counters.Masks[ci];
                if (MaskTestBit(counter, hint1) != 0 || MaskTestBit(counter, hint2) != 0 ||
                    MaskTestBit(counter, hint3) != 0)
                    break;
            }

            if (count == 0) counter = MaskTableAlloc(dim.Counters);

            MaskSetBit(counter, hint1);
            MaskSetBit(counter, hint2);
            MaskSetBit(counter, hint3);
        }

        private static void DimensionEnd(PsDimension dim, uint endPoint)
        {
            DimensionEndMask(dim, endPoint);
            MaskTableMergeAll(dim.Counters);
        }

        // ---- hints ----

        /// <summary>ps_hints_init.</summary>
        public PsHints()
        {
        }

        private void Open(PsHintType hintType)
        {
            switch (hintType)
            {
                case PsHintType.Type1:
                case PsHintType.Type2:
                    Error = FtErr.Ok;
                    HintType = hintType;
                    DimensionInit(Dimension[0]);
                    DimensionInit(Dimension[1]);
                    break;
                default:
                    Error = FtErr.Invalid_Argument;
                    HintType = hintType;
                    break;
            }
        }

        private void Stem(int dimension, uint count, int[] stems)
        {
            if (Error == 0)
            {
                if (dimension < 0 || dimension > 1) dimension = (dimension != 0) ? 1 : 0;

                switch (HintType)
                {
                    case PsHintType.Type1:
                    case PsHintType.Type2:
                    {
                        PsDimension dim = Dimension[dimension];
                        int s = 0;
                        for (; count > 0; count--, s += 2) DimensionAddT1Stem(dim, stems[s], stems[s + 1], false);
                        break;
                    }
                }
            }
        }

        private static int FixedToInt(int x)
        {
            return FtCalc.FT_RoundFix(x) >> 16;
        }

        /// <summary>T1_Hints_FuncsRec.open.</summary>
        public void T1Open()
        {
            Open(PsHintType.Type1);
        }

        /// <summary>T1_Hints_FuncsRec.stem (t1_hints_stem): coords are 16.16 values (pos, len).</summary>
        public void T1Stem(int dimension, int[] coords, int offset)
        {
            var stems = new int[2];
            stems[0] = FixedToInt(coords[offset]);
            stems[1] = FixedToInt(coords[offset + 1]);
            Stem(dimension, 1, stems);
        }

        /// <summary>T1_Hints_FuncsRec.stem3 (ps_hints_t1stem3): six 16.16 values.</summary>
        public void T1Stem3(int dimension, int[] stems, int offset)
        {
            if (Error != 0) return;

            if (dimension < 0 || dimension > 1) dimension = (dimension != 0) ? 1 : 0;
            PsDimension dim = Dimension[dimension];

            if (HintType == PsHintType.Type1)
            {
                var idx = new int[3];
                for (int count = 0; count < 3; count++, offset += 2)
                {
                    idx[count] = DimensionAddT1Stem(dim, FixedToInt(stems[offset]), FixedToInt(stems[offset + 1]), true);
                }
                DimensionAddCounter(dim, idx[0], idx[1], idx[2]);
            }
            else
            {
                Error = FtErr.Invalid_Argument;
            }
        }

        /// <summary>T1_Hints_FuncsRec.reset (ps_hints_t1reset).</summary>
        public void T1Reset(uint endPoint)
        {
            if (Error == 0)
            {
                if (HintType == PsHintType.Type1)
                {
                    DimensionResetMask(Dimension[0], endPoint);
                    DimensionResetMask(Dimension[1], endPoint);
                }
                else
                {
                    Error = FtErr.Invalid_Argument;
                }
            }
        }

        /// <summary>T2_Hints_FuncsRec.open.</summary>
        public void T2Open()
        {
            Open(PsHintType.Type2);
        }

        /// <summary>T2_Hints_FuncsRec.stems (t2_hints_stems): `count` stem pairs of 16.16 delta coordinates.</summary>
        public void T2Stems(int dimension, int count, int[] coords, int offset)
        {
            unchecked
            {
                var stems = new int[32];
                int y = 0;
                int total = count;
                int c = offset;

                while (total > 0)
                {
                    count = total;
                    if (count > 16) count = 16;

                    for (int n = 0; n < count * 2; n++)
                    {
                        y += coords[c + n];
                        stems[n] = FixedToInt(y);
                    }
                    // FreeType 2.4.3 does not advance `coords` between batches of 16 stems (reproduced).

                    for (int n = 0; n < count * 2; n += 2) stems[n + 1] = stems[n + 1] - stems[n];

                    Stem(dimension, (uint)count, stems);

                    total -= count;
                }
            }
        }

        /// <summary>T2_Hints_FuncsRec.hintmask (ps_hints_t2mask).</summary>
        public void T2Mask(uint endPoint, uint bitCount, byte[] bytes, int offset)
        {
            if (Error == 0)
            {
                uint count1 = Dimension[0].Hints.NumHints;
                uint count2 = Dimension[1].Hints.NumHints;

                if (bitCount != count1 + count2) return;

                DimensionSetMaskBits(Dimension[0], bytes, offset, count2, count1, endPoint);
                DimensionSetMaskBits(Dimension[1], bytes, offset, 0, count2, endPoint);
            }
        }

        /// <summary>T2_Hints_FuncsRec.counter (ps_hints_t2counter).</summary>
        public void T2Counter(uint bitCount, byte[] bytes, int offset)
        {
            if (Error == 0)
            {
                uint count1 = Dimension[0].Hints.NumHints;
                uint count2 = Dimension[1].Hints.NumHints;

                if (bitCount != count1 + count2) return;

                DimensionSetMaskBits(Dimension[0], bytes, offset, 0, count1, 0);
                DimensionSetMaskBits(Dimension[1], bytes, offset, count1, count2, 0);
            }
        }

        /// <summary>ps_hints_close (T1 and T2 close).</summary>
        public int Close(uint endPoint)
        {
            int error = Error;
            if (error == 0)
            {
                DimensionEnd(Dimension[0], endPoint);
                DimensionEnd(Dimension[1], endPoint);
            }
            return error;
        }
    }
}
