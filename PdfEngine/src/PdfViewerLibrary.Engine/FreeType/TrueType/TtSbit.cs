// Ported from FreeType 2.4.3 (commit a5a32c15): src/sfnt/ttsbit.c (tt_face_load_eblc, Load_SBit_Range, Load_SBit_Range_Codes,
// Load_SBit_Const_Metrics, tt_face_load_strike_metrics), src/sfnt/sfobjs.c (the available_sizes setup of sfnt_load_face),
// src/base/ftobjs.c (FT_Match_Size, FT_Select_Metrics) and src/truetype/ttdriver.c (tt_size_request, tt_size_select).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Only what changes the behaviour of the outline loader is ported: the validation of the EBLC/bloc table (a malformed table
// makes the face open fail) and the strike sizes, because FT_Request_Size selects a matching strike and then uses the integer
// ppem of the strike instead of the requested (possibly fractional) size. The bitmap data (EBDT) is not read: glyph loads
// always behave as if FT_LOAD_NO_BITMAP was given.
using System;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    public sealed partial class TtFace
    {
        internal static readonly uint TagEblc = Tag('E', 'B', 'L', 'C'), TagBloc = Tag('b', 'l', 'o', 'c');

        internal int NumSbitStrikes;
        /// <summary>FT_Bitmap_Size::x_ppem / y_ppem (26.6) of each strike.</summary>
        internal int[] StrikeXPpem, StrikeYPpem;

        /// <summary>FT_HAS_FIXED_SIZES.</summary>
        internal bool HasFixedSizes { get { return NumSbitStrikes > 0; } }

        // FT_FRAME_ENTER on a memory stream
        private bool FrameOk(long pos, long count)
        {
            return !(pos >= Data.Length || Data.Length - pos < count);
        }

        /// <summary>tt_face_load_eblc.</summary>
        private int LoadEblc()
        {
            unchecked
            {
                NumSbitStrikes = 0;
                StrikeXPpem = null;
                StrikeYPpem = null;

                uint off, len;
                int error = GotoTable(TagEblc, out off, out len);
                if (error != ErrOk) error = GotoTable(TagBloc, out off, out len);
                if (error != ErrOk) return error;

                uint tableBase = off;
                long pos = off;

                if (!FrameOk(pos, 8)) return TtErr.Invalid_Stream_Operation;
                int version = (int)U32(pos);
                uint numStrikes = U32(pos + 4);
                pos += 8;

                if (version != 0x00020000 || numStrikes >= 0x10000u) return FtErr.Invalid_File_Format;

                uint frameSize = 48u * numStrikes;
                if (!FrameOk(pos, frameSize)) return TtErr.Invalid_Stream_Operation;

                var rangesOffset = new uint[numStrikes];
                var numRanges = new uint[numStrikes];
                var xppem = new int[numStrikes];
                var yppem = new int[numStrikes];
                for (int i = 0; i < numStrikes; i++)
                {
                    long b = pos + 48L * i;
                    rangesOffset[i] = U32(b);
                    numRanges[i] = U32(b + 8);
                    xppem[i] = U8(b + 44);
                    yppem[i] = U8(b + 45);
                }
                pos += frameSize;

                for (int i = 0; i < numStrikes; i++)
                {
                    uint seek = tableBase + rangesOffset[i];
                    if (seek > (uint)Data.Length) return TtErr.Invalid_Stream_Operation;
                    pos = seek;

                    uint rangesSize = numRanges[i] * 8u;
                    if (!FrameOk(pos, rangesSize)) return TtErr.Invalid_Stream_Operation;

                    var firstGlyph = new int[numRanges[i]];
                    var lastGlyph = new int[numRanges[i]];
                    var tableOffset = new uint[numRanges[i]];
                    for (int r = 0; r < numRanges[i]; r++)
                    {
                        long b = pos + 8L * r;
                        firstGlyph[r] = U16(b);
                        lastGlyph[r] = U16(b + 2);
                        tableOffset[r] = tableBase + rangesOffset[i] + U32(b + 4);
                    }
                    pos += rangesSize;

                    for (int r = 0; r < numRanges[i]; r++)
                    {
                        if (tableOffset[r] > (uint)Data.Length) return TtErr.Invalid_Stream_Operation;
                        pos = tableOffset[r];
                        if (!FrameOk(pos, 8)) return TtErr.Invalid_Stream_Operation;

                        int indexFormat = U16(pos);
                        pos += 8;

                        error = LoadSbitRange(indexFormat, firstGlyph[r], lastGlyph[r], ref pos);
                        if (error != ErrOk) return error;
                    }
                }

                NumSbitStrikes = (int)numStrikes;
                StrikeXPpem = new int[numStrikes];
                StrikeYPpem = new int[numStrikes];
                for (int i = 0; i < numStrikes; i++)
                {
                    // load_strike_metrics, then `bsize->x_ppem = metrics.x_ppem << 6'
                    StrikeXPpem[i] = xppem[i] << 6;
                    StrikeYPpem[i] = yppem[i] << 6;
                }
                return ErrOk;
            }
        }

        // FT_READ_ULONG on a memory stream
        private bool ReadULong(ref long pos, out uint value)
        {
            value = 0;
            if (pos + 3 >= Data.Length) return false;
            value = U32(pos);
            pos += 4;
            return true;
        }

        private int LoadSbitConstMetrics(ref long pos)
        {
            uint imageSize;
            if (!ReadULong(ref pos, out imageSize)) return TtErr.Invalid_Stream_Operation;
            if (!FrameOk(pos, 8)) return TtErr.Invalid_Stream_Operation;
            pos += 8;
            return ErrOk;
        }

        private int LoadSbitRangeCodes(ref long pos, bool loadOffsets)
        {
            unchecked
            {
                uint count;
                if (!ReadULong(ref pos, out count)) return TtErr.Invalid_Stream_Operation;

                uint size;
                if (loadOffsets)
                {
                    if (count >= 0x7FFFFFFFu / 4) return FtErr.Array_Too_Large;
                    size = count * 4u;
                }
                else size = count * 2u;

                if (count >= 0x7FFFFFFFu / 2) return FtErr.Array_Too_Large;
                if (!FrameOk(pos, size)) return TtErr.Invalid_Stream_Operation;
                pos += size;
                return ErrOk;
            }
        }

        /// <summary>Load_SBit_Range (the index data is validated, not kept).</summary>
        private int LoadSbitRange(int indexFormat, int firstGlyph, int lastGlyph, ref long pos)
        {
            switch (indexFormat)
            {
                case 1:
                case 3:
                    {
                        if (lastGlyph < firstGlyph) return FtErr.Invalid_File_Format;

                        long numGlyphs = (long)lastGlyph - firstGlyph + 1L;
                        numGlyphs++;
                        int sizeElem = indexFormat == 1 ? 4 : 2;
                        long size = numGlyphs * sizeElem;
                        if (!FrameOk(pos, size)) return TtErr.Invalid_Stream_Operation;
                        pos += size;
                        return ErrOk;
                    }
                case 2:
                    return LoadSbitConstMetrics(ref pos);
                case 4:
                    return LoadSbitRangeCodes(ref pos, true);
                case 5:
                    {
                        int error = LoadSbitConstMetrics(ref pos);
                        if (error == ErrOk) error = LoadSbitRangeCodes(ref pos, false);
                        return error;
                    }
                default:
                    return FtErr.Invalid_File_Format;
            }
        }

        /// <summary>FT_Match_Size (ignore_width is false for the truetype driver).</summary>
        private int MatchSize(FtSizeRequest req, out int strikeIndex)
        {
            strikeIndex = -1;
            if (!HasFixedSizes) return FtErr.Invalid_Face_Handle;

            if (req.Type != FtSizeRequestType.Nominal) return FtErr.Unimplemented_Feature;

            unchecked
            {
                int w = req.HoriResolution != 0 ? (int)((uint)req.Width * req.HoriResolution + 36) / 72 : req.Width;
                int h = req.VertResolution != 0 ? (int)((uint)req.Height * req.VertResolution + 36) / 72 : req.Height;

                if (req.Width != 0 && req.Height == 0) h = w;
                else if (req.Width == 0 && req.Height != 0) w = h;

                w = FtConst.PixRound(w);
                h = FtConst.PixRound(h);

                for (int i = 0; i < NumSbitStrikes; i++)
                {
                    if (h != FtConst.PixRound(StrikeYPpem[i])) continue;

                    if (w == FtConst.PixRound(StrikeXPpem[i]))
                    {
                        strikeIndex = i;
                        return FtErr.Ok;
                    }
                }
            }
            return FtErr.Invalid_Pixel_Size;
        }

        /// <summary>tt_size_request.</summary>
        private int RequestSizeCore(FtSizeRequest req)
        {
            if (req.Width < 0 || req.Height < 0 || req.Type >= FtSizeRequestType.Max) return FtErr.Invalid_Argument;

            if (HasFixedSizes)
            {
                int strike;
                int error = MatchSize(req, out strike);
                if (error == FtErr.Ok)
                {
                    // tt_size_select: FT_Select_Metrics, then tt_size_reset (its result is ignored)
                    FtSizeMetrics m = new FtSizeMetrics();
                    m.XPpem = (ushort)((StrikeXPpem[strike] + 32) >> 6);
                    m.YPpem = (ushort)((StrikeYPpem[strike] + 32) >> 6);
                    m.XScale = FtCalc.FT_DivFix(StrikeXPpem[strike], Root.UnitsPerEM);
                    m.YScale = FtCalc.FT_DivFix(StrikeYPpem[strike], Root.UnitsPerEM);
                    FtSize.RecomputeScaledMetrics(ref Root, ref m);
                    Size.RootMetrics = m;
                    Size.Reset();
                    return FtErr.Ok;
                }
            }

            FtSizeMetrics metrics;
            int e = FtSize.FT_Request_Size(ref Root, req, out metrics);
            if (e != FtErr.Ok) return e;
            Size.RootMetrics = metrics;
            return Size.Reset();
        }
    }
}
