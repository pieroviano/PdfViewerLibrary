// Ported from FreeType 2.4.3 (commit a5a32c15): src/sfnt/ttload.c, src/sfnt/sfobjs.c (sfnt_load_face, tt_face_get_name),
// src/sfnt/ttmtx.c, src/truetype/ttpload.c, src/truetype/ttobjs.c (tt_check_trickyness).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
using System;
using System.Text;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    public sealed partial class TtFace
    {
        // ---- sfnt_load_face

        private int SfntLoadFace(int faceIndex)
        {
            int error;
            bool hasOutline = LookupTable(TagGlyf) >= 0 || LookupTable(TagCff) >= 0;

            // head (the `bhed' bitmap-only fonts are not supported: the face needs a `head' table)
            error = LoadHead();
            if (error != ErrOk) return error;
            if (UnitsPerEM == 0) return FtErr.Invalid_Table;

            // maxp, cmap, name, post: errors are ignored (embedded fonts often lack them)
            LoadMaxp();
            LoadName();
            LoadPost();

            // hhea / hmtx
            error = LoadHhea(false);
            if (error == ErrOk)
            {
                error = LoadHmtx(false);
                if (error == FtErr.Table_Missing) error = TtErr.Hmtx_Table_Missing;
            }
            else if (error == FtErr.Table_Missing)
            {
                if (FormatTag == TagTrue)
                {
                    hasOutline = false;
                    error = ErrOk;
                }
                else
                {
                    error = TtErr.Horiz_Header_Missing;
                }
            }
            if (error != ErrOk) return error;

            // vhea / vmtx
            error = LoadHhea(true);
            if (error == ErrOk)
            {
                error = LoadHmtx(true);
                if (error == ErrOk) VerticalInfo = true;
            }
            if (error != ErrOk && error != FtErr.Table_Missing) return error;

            error = LoadOs2();
            if (error != ErrOk)
            {
                if (error != FtErr.Table_Missing) return error;
                Os2Version = 0xFFFF;
            }

            // embedded bitmaps: a malformed EBLC/bloc table makes the face fail; a missing one is fine
            error = LoadEblc();
            if (error != ErrOk && error != FtErr.Table_Missing) return error;

            // (PCLT)
            error = LoadPcltCheck();
            if (error != ErrOk) return error;

            NumGlyphsRoot = MaxProfile.NumGlyphs;

            // family name (tt_face_get_name)
            FamilyName = null;
            if (Os2Version != 0xFFFF && (Os2FsSelection & 256) != 0)
            {
                FamilyName = GetName(16);
                if (FamilyName == null) FamilyName = GetName(1);
            }
            else
            {
                FamilyName = GetName(21);
                if (FamilyName == null) FamilyName = GetName(16);
                if (FamilyName == null) FamilyName = GetName(1);
            }

            // root metrics (the face is always scalable here: has_outline or the "no bitmaps, no outlines" fallback)
            unchecked
            {
                Root.BBox.XMin = XMin; Root.BBox.YMin = YMin; Root.BBox.XMax = XMax; Root.BBox.YMax = YMax;
                Root.UnitsPerEM = UnitsPerEM;
                Root.Ascender = HAscender;
                Root.Descender = HDescender;
                Root.Height = (short)(Root.Ascender - Root.Descender + HLineGap);
                Root.MaxAdvanceWidth = (short)HAdvanceWidthMax;
            }
            // open_face (ftobjs.c) does not touch the height; FT_Open_Face keeps the face as loaded.
            return ErrOk;
        }

        private int LoadHead()
        {
            uint off, len;
            int error = GotoTable(TagHead, out off, out len);
            if (error != ErrOk) return error;
            if (!Avail(off, 54)) return TtErr.Invalid_Stream_Operation;
            long p = off;
            HeaderFlags = (ushort)U16(p + 16);
            UnitsPerEM = (ushort)U16(p + 18);
            XMin = S16(p + 36); YMin = S16(p + 38); XMax = S16(p + 40); YMax = S16(p + 42);
            MacStyle = (ushort)U16(p + 44);
            IndexToLocFormat = S16(p + 50);
            return ErrOk;
        }

        private int LoadMaxp()
        {
            uint off, len;
            int error = GotoTable(TagMaxp, out off, out len);
            if (error != ErrOk) return error;
            if (!Avail(off, 6)) return TtErr.Invalid_Stream_Operation;
            MaxProfile = new TtMaxProfile();
            MaxProfile.Version = (int)U32(off);
            MaxProfile.NumGlyphs = (ushort)U16(off + 4);
            if (MaxProfile.Version >= 0x10000)
            {
                if (!Avail(off + 6, 26)) return TtErr.Invalid_Stream_Operation;
                long p = off + 6;
                MaxProfile.MaxPoints = (ushort)U16(p); MaxProfile.MaxContours = (ushort)U16(p + 2);
                MaxProfile.MaxCompositePoints = (ushort)U16(p + 4); MaxProfile.MaxCompositeContours = (ushort)U16(p + 6);
                MaxProfile.MaxZones = (ushort)U16(p + 8); MaxProfile.MaxTwilightPoints = (ushort)U16(p + 10);
                MaxProfile.MaxStorage = (ushort)U16(p + 12); MaxProfile.MaxFunctionDefs = (ushort)U16(p + 14);
                MaxProfile.MaxInstructionDefs = (ushort)U16(p + 16); MaxProfile.MaxStackElements = (ushort)U16(p + 18);
                MaxProfile.MaxSizeOfInstructions = (ushort)U16(p + 20); MaxProfile.MaxComponentElements = (ushort)U16(p + 22);
                MaxProfile.MaxComponentDepth = (ushort)U16(p + 24);

                // an adjustment necessary for certain broken fonts like `Keystrokes MT'
                if (MaxProfile.MaxFunctionDefs < 64) MaxProfile.MaxFunctionDefs = 64;
                // we add 4 phantom points later
                if (MaxProfile.MaxTwilightPoints > (0xFFFFu - 4)) MaxProfile.MaxTwilightPoints = (ushort)(0xFFFFu - 4);
                // we arbitrarily limit recursion to avoid stack exhaustion
                if (MaxProfile.MaxComponentDepth > 100) MaxProfile.MaxComponentDepth = 100;
            }
            return ErrOk;
        }

        private int LoadPost()
        {
            uint off, len;
            int error = GotoTable(TagPost, out off, out len);
            if (error != ErrOk) return error;
            if (!Avail(off, 32)) return TtErr.Invalid_Stream_Operation;
            PostIsFixedPitch = U32(off + 12);
            return ErrOk;
        }

        private int LoadOs2()
        {
            uint off, len;
            int error = GotoTable(TagOs2, out off, out len);
            if (error != ErrOk) return error;
            if (!Avail(off, 78)) return TtErr.Invalid_Stream_Operation;
            Os2Version = (ushort)U16(off);
            Os2FsSelection = (ushort)U16(off + 62);
            Os2TypoAscender = S16(off + 68);
            Os2TypoDescender = S16(off + 70);
            if (Os2Version >= 0x0001)
            {
                if (!Avail(off + 78, 8)) return TtErr.Invalid_Stream_Operation;
                if (Os2Version >= 0x0002 && !Avail(off + 86, 10)) return TtErr.Invalid_Stream_Operation;
            }
            return ErrOk;
        }

        /// <summary>tt_face_load_pclt only fails when the table is present but truncated.</summary>
        private int LoadPcltCheck()
        {
            uint off, len;
            int error = GotoTable(TagPclt, out off, out len);
            if (error == FtErr.Table_Missing) return ErrOk;
            if (error != ErrOk) return error;
            if (!Avail(off, 54)) return TtErr.Invalid_Stream_Operation;
            return ErrOk;
        }

        /// <summary>tt_face_load_hhea (vertical: vhea).</summary>
        private int LoadHhea(bool vertical)
        {
            uint off, len;
            int error = GotoTable(vertical ? TagVhea : TagHhea, out off, out len);
            if (error != ErrOk) return error;
            if (!Avail(off, 36)) return TtErr.Invalid_Stream_Operation;
            if (vertical)
            {
                VAdvanceHeightMax = (ushort)U16(off + 10);
                VNumberOfVMetrics = (ushort)U16(off + 34);
                VLongAdvance = null; VLongBearing = null; VShortBearing = null;
            }
            else
            {
                HAscender = S16(off + 4);
                HDescender = S16(off + 6);
                HLineGap = S16(off + 8);
                HAdvanceWidthMax = (ushort)U16(off + 10);
                HNumberOfHMetrics = (ushort)U16(off + 34);
                HLongAdvance = null; HLongBearing = null; HShortBearing = null;
            }
            return ErrOk;
        }

        /// <summary>tt_face_load_hmtx, FT_CONFIG_OPTION_OLD_INTERNALS variant (vertical: vmtx).</summary>
        private int LoadHmtx(bool vertical)
        {
            unchecked
            {
                uint off, tableLen;
                int error = GotoTable(vertical ? TagVmtx : TagHmtx, out off, out tableLen);
                if (error != ErrOk) return error;

                uint numLongsU = vertical ? VNumberOfVMetrics : HNumberOfHMetrics;
                if (numLongsU > tableLen / 4) numLongsU = tableLen / 4;
                int numLongs = (int)numLongsU;
                if (vertical) VNumberOfVMetrics = 0; else HNumberOfHMetrics = 0;

                int numShorts = MaxProfile.NumGlyphs - numLongs;
                int numShortsChecked = (int)((tableLen - (uint)(numLongs * 4)) / 2);
                if (numShorts < 0) numShorts = 0;

                if (!Avail(off, tableLen)) return TtErr.Invalid_Stream_Operation;
                var adv = new ushort[numLongs];
                var bear = new short[numLongs];
                var shorts = new short[numShorts];
                long p = off;
                for (int i = 0; i < numLongs; i++)
                {
                    adv[i] = (ushort)U16(p); bear[i] = S16(p + 2); p += 4;
                }
                int limit = Math.Min(numShorts, numShortsChecked);
                int c = 0;
                for (; c < limit; c++) { shorts[c] = S16(p); p += 2; }
                if (numShorts > numShortsChecked && numShortsChecked > 0)
                {
                    short val = shorts[numShortsChecked - 1];
                    for (; c < numShorts; c++) shorts[c] = val;
                }

                if (vertical)
                {
                    VLongAdvance = adv; VLongBearing = bear; VShortBearing = shorts;
                    VNumberOfVMetrics = (ushort)numLongs;
                }
                else
                {
                    HLongAdvance = adv; HLongBearing = bear; HShortBearing = shorts;
                    HNumberOfHMetrics = (ushort)numLongs;
                }
                return ErrOk;
            }
        }

        /// <summary>tt_face_get_metrics (OLD_INTERNALS variant): bearing and advance in font units.</summary>
        internal void GetMetrics(bool vertical, uint gindex, out short bearing, out ushort advance)
        {
            ushort k = vertical ? VNumberOfVMetrics : HNumberOfHMetrics;
            ushort[] ladv = vertical ? VLongAdvance : HLongAdvance;
            short[] lbear = vertical ? VLongBearing : HLongBearing;
            short[] sbear = vertical ? VShortBearing : HShortBearing;
            if (k == 0 || ladv == null || gindex >= (uint)MaxProfile.NumGlyphs)
            {
                bearing = 0; advance = 0;
                return;
            }
            if (gindex < k)
            {
                bearing = lbear[gindex];
                advance = ladv[gindex];
            }
            else
            {
                bearing = sbear[gindex - k];
                advance = ladv[k - 1];
            }
        }

        /// <summary>TT_Get_HMetrics.</summary>
        internal void GetHMetrics(uint idx, bool check, out short lsb, out ushort aw)
        {
            GetMetrics(false, idx, out lsb, out aw);
            if (check && PostIsFixedPitch != 0) aw = HAdvanceWidthMax;
        }

        /// <summary>TT_Get_VMetrics.</summary>
        internal void GetVMetrics(uint idx, bool check, out short tsb, out ushort ah)
        {
            if (VerticalInfo) GetMetrics(true, idx, out tsb, out ah);
            else { tsb = 0; ah = (ushort)Root.UnitsPerEM; }
        }

        // ---- names (only to find the family name for the trickiness test)

        private struct NameRec { public int Platform, Encoding, Language, NameId, Length; public uint Offset; }
        private NameRec[] _names = new NameRec[0];

        private void LoadName()
        {
            _names = new NameRec[0];
            uint off, tableLen;
            if (GotoTable(TagName, out off, out tableLen) != ErrOk) return;
            if (!Avail(off, 6)) return;
            uint tablePos = off;
            int numRecords = U16(off + 2);
            int storageOffset = U16(off + 4);
            unchecked
            {
                uint storageStart = tablePos + 6 + 12u * (uint)numRecords;
                uint storageLimit = tablePos + tableLen;
                if (storageStart > storageLimit) return; // Name_Table_Missing
                if (!Avail(off + 6, 12L * numRecords)) return;

                var list = new NameRec[numRecords];
                int n = 0;
                for (int i = 0; i < numRecords; i++)
                {
                    long p = off + 6 + 12L * i;
                    var r = new NameRec
                    {
                        Platform = U16(p), Encoding = U16(p + 2), Language = U16(p + 4), NameId = U16(p + 6),
                        Length = U16(p + 8), Offset = (uint)U16(p + 10),
                    };
                    if (r.Length == 0) continue;
                    r.Offset += tablePos + (uint)storageOffset;
                    if (r.Offset < storageStart || r.Offset + (uint)r.Length > storageLimit) continue;
                    list[n++] = r;
                }
                Array.Resize(ref list, n);
                _names = list;
            }
        }

        /// <summary>tt_face_get_name: the English name record `nameid' converted to ASCII, or null.</summary>
        private string GetName(int nameId)
        {
            int foundApple, foundAppleRoman = -1, foundAppleEnglish = -1, foundWin = -1, foundUnicode = -1;
            bool isEnglish = false;
            for (int n = 0; n < _names.Length; n++)
            {
                NameRec rec = _names[n];
                if (rec.NameId == nameId && rec.Length > 0)
                {
                    switch (rec.Platform)
                    {
                        case 0: // TT_PLATFORM_APPLE_UNICODE
                        case 2: // TT_PLATFORM_ISO
                            foundUnicode = n;
                            break;
                        case 1: // TT_PLATFORM_MACINTOSH
                            if (rec.Language == 0) foundAppleEnglish = n;
                            else if (rec.Encoding == 0) foundAppleRoman = n;
                            break;
                        case 3: // TT_PLATFORM_MICROSOFT
                            if (foundWin == -1 || (rec.Language & 0x3FF) == 0x009)
                            {
                                switch (rec.Encoding)
                                {
                                    case 0: // symbol
                                    case 1: // unicode
                                    case 10: // UCS-4
                                        isEnglish = (rec.Language & 0x3FF) == 0x009;
                                        foundWin = n;
                                        break;
                                }
                            }
                            break;
                    }
                }
            }
            foundApple = foundAppleRoman;
            if (foundAppleEnglish >= 0) foundApple = foundAppleEnglish;

            int use = -1;
            bool utf16 = false;
            if (foundWin >= 0 && !(foundApple >= 0 && !isEnglish)) { use = foundWin; utf16 = true; }
            else if (foundApple >= 0) { use = foundApple; utf16 = false; }
            else if (foundUnicode >= 0) { use = foundUnicode; utf16 = true; }
            if (use < 0) return null;

            NameRec r = _names[use];
            if (!Avail(r.Offset, r.Length)) return null;
            var sb = new StringBuilder();
            if (utf16)
            {
                int len = r.Length / 2;
                for (int i = 0; i < len; i++)
                {
                    int code = U16(r.Offset + 2L * i);
                    if (code < 32 || code > 127) code = '?';
                    sb.Append((char)code);
                }
            }
            else
            {
                for (int i = 0; i < r.Length; i++)
                {
                    int code = Data[r.Offset + i];
                    if (code < 32 || code > 127) code = '?';
                    sb.Append((char)code);
                }
            }
            return sb.ToString();
        }

        private static readonly string[] TrickNames =
        {
            "DFKaiSho-SB", "DFKaiShu", "DFKai-SB", "HuaTianKaiTi?", "HuaTianSongTi?", "MingLiU", "PMingLiU", "MingLi43",
        };

        /// <summary>tt_check_trickyness: a face without a family name counts as tricky.</summary>
        private static bool CheckTrickyness(string name)
        {
            if (name == null) return true;
            for (int i = 0; i < TrickNames.Length; i++)
                if (name.IndexOf(TrickNames[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        // ---- truetype driver tables (ttpload.c)

        private int LoadLoca()
        {
            uint off;
            uint glyfLen;
            int error = GotoTable(TagGlyf, out off, out glyfLen);
            if (error == FtErr.Table_Missing) GlyfLen = 0;
            else if (error != ErrOk) return error;
            else { GlyfLen = (int)glyfLen; GlyfOffset = off; HasGlyf = true; }

            uint tableLen;
            error = GotoTable(TagLoca, out off, out tableLen);
            if (error != ErrOk) return TtErr.Locations_Missing;

            int shift;
            if (IndexToLocFormat != 0)
            {
                shift = 2;
                if (tableLen >= 0x40000u) return FtErr.Invalid_Table;
                NumLocations = (int)(tableLen >> shift);
            }
            else
            {
                shift = 1;
                if (tableLen >= 0x20000u) return FtErr.Invalid_Table;
                NumLocations = (int)(tableLen >> shift);
            }

            if ((uint)NumLocations != (uint)NumGlyphsRoot)
            {
                // we only handle the case where `maxp' gives a larger value
                if ((uint)NumLocations < (uint)NumGlyphsRoot)
                {
                    int newLocaLen = NumGlyphsRoot << shift;
                    int pos = (int)off;
                    int dist = 0x7FFFFFFF;
                    for (int i = 0; i < NumTables; i++)
                    {
                        int diff = unchecked((int)DirTables[i].Offset - pos);
                        if (diff > 0 && diff < dist) dist = diff;
                    }
                    if (newLocaLen <= dist)
                    {
                        NumLocations = NumGlyphsRoot;
                        tableLen = (uint)newLocaLen;
                    }
                }
            }

            if (!Avail(off, tableLen)) return TtErr.Invalid_Stream_Operation;
            GlyphLocations = new byte[tableLen];
            Array.Copy(Data, off, GlyphLocations, 0, tableLen);
            return ErrOk;
        }

        /// <summary>tt_face_get_location: offset of the glyph in `glyf' and its size (0 for broken locations).</summary>
        internal uint GetLocation(uint gindex, out int size)
        {
            unchecked
            {
                uint pos1 = 0, pos2 = 0;
                if (gindex < (uint)NumLocations)
                {
                    if (IndexToLocFormat != 0)
                    {
                        long p = (long)gindex * 4;
                        long limit = (long)NumLocations * 4;
                        pos1 = LocaU32(p);
                        pos2 = pos1;
                        if (p + 4 + 4 <= limit) pos2 = LocaU32(p + 4);
                    }
                    else
                    {
                        long p = (long)gindex * 2;
                        long limit = (long)NumLocations * 2;
                        pos1 = (uint)LocaU16(p);
                        pos2 = pos1;
                        if (p + 2 + 2 <= limit) pos2 = (uint)LocaU16(p + 2);
                        pos1 <<= 1;
                        pos2 <<= 1;
                    }
                }

                uint glyfLen = (uint)GlyfLen;
                if (pos1 >= glyfLen) { size = 0; return 0; }
                if (pos2 >= glyfLen) pos2 = glyfLen;
                if (pos2 >= pos1) size = (int)(pos2 - pos1);
                else size = (int)(glyfLen - pos1);
                return pos1;
            }
        }

        private uint LocaU32(long p)
        {
            return ((uint)GlyphLocations[p] << 24) | ((uint)GlyphLocations[p + 1] << 16) | ((uint)GlyphLocations[p + 2] << 8) | GlyphLocations[p + 3];
        }

        private int LocaU16(long p) { return (GlyphLocations[p] << 8) | GlyphLocations[p + 1]; }

        private int LoadCvt()
        {
            uint off, len;
            int error = GotoTable(TagCvt, out off, out len);
            if (error != ErrOk)
            {
                Cvt = new short[0];
                return ErrOk;
            }
            int n = (int)(len / 2);
            if (!Avail(off, (long)n * 2)) return TtErr.Invalid_Stream_Operation;
            Cvt = new short[n];
            for (int i = 0; i < n; i++) Cvt[i] = S16(off + 2L * i);
            return ErrOk;
        }

        private int LoadFpgm()
        {
            uint off, len;
            int error = GotoTable(TagFpgm, out off, out len);
            if (error != ErrOk) { FontProgram = null; return ErrOk; }
            if (!Avail(off, len)) return TtErr.Invalid_Stream_Operation;
            FontProgram = new byte[len];
            Array.Copy(Data, off, FontProgram, 0, len);
            return ErrOk;
        }

        private int LoadPrep()
        {
            uint off, len;
            int error = GotoTable(TagPrep, out off, out len);
            if (error != ErrOk) { CvtProgram = null; return ErrOk; }
            if (!Avail(off, len)) return TtErr.Invalid_Stream_Operation;
            CvtProgram = new byte[len];
            Array.Copy(Data, off, CvtProgram, 0, len);
            return ErrOk;
        }

        private int LoadHdmx()
        {
            uint off, tableSize;
            int error = GotoTable(TagHdmx, out off, out tableSize);
            if (error != ErrOk || tableSize < 8) return ErrOk;
            if (!Avail(off, tableSize)) return TtErr.Invalid_Stream_Operation;

            int version = U16(off);
            int numRecords = U16(off + 2);
            uint recordSize = U32(off + 4);

            // two fonts (HANNOM-A/B 2.0) get the size wrong: the upper two bytes are 0xFF instead of 0x00
            if (recordSize >= 0xFFFF0000u) recordSize &= 0xFFFFu;

            if (version != 0 || numRecords > 255 || recordSize > 0x10001u)
            {
                HdmxTable = null;
                return FtErr.Invalid_File_Format;
            }

            HdmxTable = new byte[tableSize];
            Array.Copy(Data, off, HdmxTable, 0, tableSize);
            HdmxRecordSizes = new byte[numRecords];
            long limit = tableSize;
            long q = 8;
            int nn;
            for (nn = 0; nn < numRecords; nn++)
            {
                if (q + recordSize > limit) break;
                HdmxRecordSizes[nn] = HdmxTable[q];
                q += recordSize;
            }
            HdmxRecordCount = nn;
            HdmxRecordSize = recordSize;
            return ErrOk;
        }

        /// <summary>tt_face_get_device_metrics: the hdmx advance for a ppem and glyph, or -1.</summary>
        internal int GetDeviceMetrics(uint ppem, uint gindex)
        {
            int result = -1;
            if (HdmxTable == null) return result;
            for (int nn = 0; nn < HdmxRecordCount; nn++)
            {
                if (HdmxRecordSizes[nn] == ppem)
                {
                    gindex += 2;
                    if (gindex < HdmxRecordSize)
                    {
                        long pos = 8 + (long)nn * HdmxRecordSize + gindex;
                        result = HdmxTable[pos];
                    }
                    break;
                }
            }
            return result;
        }
    }
}
