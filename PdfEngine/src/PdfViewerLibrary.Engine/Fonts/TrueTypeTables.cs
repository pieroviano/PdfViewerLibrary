// Ported from pdf.js src/core/fonts.js (Font.checkAndRepair: readTables, readTableEntry, readOpenTypeHeader,
// readTrueTypeCollectionData, readCmapTable, readPostScriptTable, readNameTable, sanitizeGlyph/sanitizeGlyphLocations
// as a validity check only) and src/core/glyf.js (pruneCompositeGlyphCycles, detection part)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: everything that only rewrites the font for the browser (table sanitizing/rebuilding, hinting program
// checks, loca/glyf rewriting, cmap/OS/2/post/name creation). The functions here only read the original tables to take
// the same glyph mapping decisions pdf.js takes.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    internal sealed class TtTable
    {
        public string Tag;
        public long Offset;
        public int Length;
        public byte[] Data;
    }

    internal sealed class TtMapping
    {
        public int CharCode;
        public int GlyphId;
    }

    internal sealed class TtCmap
    {
        public int PlatformId = -1;
        public int EncodingId = -1;
        public List<TtMapping> Mappings = new List<TtMapping>();
        public bool HasShortCmap;
    }

    internal sealed class TtNameRecord
    {
        public int Platform, Encoding, Language, Name, Length, Offset;
    }

    internal sealed class TtHeader
    {
        public string Version;
        public int NumTables;
    }

    internal static class TrueTypeTables
    {
        private static readonly string[] ValidTables =
        {
            "OS/2", "cmap", "head", "hhea", "hmtx", "maxp", "name", "post", "loca", "glyf", "fpgm", "prep", "cvt ", "CFF ",
        };

        public static int Int16U(int b0, int b1) { return (b0 << 8) + b1; }

        public static int SignedInt16(int b0, int b1) { return (short)((b0 << 8) | (b1 & 0xff)); }

        public static byte At(byte[] d, int i) { return d != null && i >= 0 && i < d.Length ? d[i] : (byte)0; }

        public static bool IsTrueTypeFile(BaseStream file)
        {
            string str = CoreUtils.BytesToString(file.PeekBytes(4));
            return str == "\0\x01\0\0" || str == "true";
        }

        public static bool IsTrueTypeCollectionFile(BaseStream file)
        {
            return CoreUtils.BytesToString(file.PeekBytes(4)) == "ttcf";
        }

        public static bool IsOpenTypeFile(BaseStream file)
        {
            return CoreUtils.BytesToString(file.PeekBytes(4)) == "OTTO";
        }

        public static bool IsType1File(BaseStream file)
        {
            byte[] header = file.PeekBytes(2);
            if (header.Length < 2) return false;
            // All Type1 font programs must begin with the comment '%!' (0x25 + 0x21).
            if (header[0] == 0x25 && header[1] == 0x21) return true;
            // ... obviously some fonts violate that part of the specification (pfb file header).
            return header[0] == 0x80 && header[1] == 0x01;
        }

        /// <summary>Compared to other font formats the CFF header is not constant, so check the other formats first.</summary>
        public static bool IsCffFile(BaseStream file)
        {
            byte[] header = file.PeekBytes(4);
            return header.Length >= 4 && header[0] >= 1 && header[3] >= 1 && header[3] <= 4;
        }

        public static TtHeader ReadOpenTypeHeader(Stream ttf)
        {
            var h = new TtHeader { Version = ttf.GetString(4), NumTables = ttf.GetUint16() };
            ttf.GetUint16(); // searchRange
            ttf.GetUint16(); // entrySelector
            ttf.GetUint16(); // rangeShift
            return h;
        }

        public static Dictionary<string, TtTable> ReadTables(Stream file, int numTables)
        {
            var tables = new Dictionary<string, TtTable>();
            foreach (string tag in new[] { "OS/2", "cmap", "head", "hhea", "hmtx", "maxp", "name", "post" }) tables[tag] = null;

            for (int i = 0; i < numTables; i++)
            {
                TtTable table = ReadTableEntry(file);
                if (Array.IndexOf(ValidTables, table.Tag) < 0) continue; // not a required or optional table
                if (table.Length == 0) continue; // skipping empty tables
                tables[table.Tag] = table;
            }
            return tables;
        }

        private static TtTable ReadTableEntry(Stream file)
        {
            string tag = file.GetString(4);
            file.GetInt32(); // checksum
            long offset = (uint)file.GetInt32();
            int length = (int)Math.Min((uint)file.GetInt32(), int.MaxValue);

            byte[] data;
            byte[] all = file.Bytes;
            if (offset >= all.Length || length <= 0)
            {
                data = new byte[0];
            }
            else
            {
                int n = (int)Math.Min(length, all.Length - offset);
                data = new byte[n];
                Buffer.BlockCopy(all, (int)offset, data, 0, n);
            }
            return new TtTable { Tag = tag, Offset = offset, Length = length, Data = data };
        }

        /// <summary>Reads the table directory of the TrueType Collection font that carries <paramref name="fontName"/>.</summary>
        public static Dictionary<string, TtTable> ReadTrueTypeCollectionData(Stream ttc, string fontName, out TtHeader header)
        {
            string ttcTag = ttc.GetString(4);
            if (ttcTag != "ttcf") throw new PdfException("Must be a TrueType Collection font.");
            int majorVersion = ttc.GetUint16();
            ttc.GetUint16(); // minorVersion
            int numFonts = ttc.GetInt32();
            var offsetTable = new List<long>();
            for (int i = 0; i < (uint)numFonts && i < ttc.Length; i++) offsetTable.Add((uint)ttc.GetInt32());
            if (majorVersion != 1 && majorVersion != 2)
            {
                throw new FormatError("Invalid TrueType Collection majorVersion: " + majorVersion + ".");
            }

            string[] fontNameParts = fontName.Split('+');
            TtHeader fallbackHeader = null;
            Dictionary<string, TtTable> fallbackTables = null;
            string fallbackName = null;

            for (int i = 0; i < offsetTable.Count; i++)
            {
                ttc.Pos = ttc.Start + (int)Math.Min(offsetTable[i], int.MaxValue / 2);
                TtHeader potentialHeader = ReadOpenTypeHeader(ttc);
                Dictionary<string, TtTable> potentialTables = ReadTables(ttc, potentialHeader.NumTables);

                if (potentialTables["name"] == null)
                {
                    throw new FormatError("TrueType Collection font must contain a \"name\" table.");
                }
                List<TtNameRecord> records;
                Dictionary<int, string>[] nameTable = ReadNameTable(ttc, potentialTables["name"], out records);

                foreach (Dictionary<int, string> nameArr in nameTable)
                {
                    foreach (string entry in nameArr.Values)
                    {
                        string nameEntry = entry == null ? null : string.Concat(entry.Where(c => !FontData.IsJsWhiteSpace(c)));
                        if (string.IsNullOrEmpty(nameEntry)) continue;
                        if (nameEntry == fontName)
                        {
                            header = potentialHeader;
                            return potentialTables;
                        }
                        if (fontNameParts.Length < 2) continue;
                        foreach (string part in fontNameParts)
                        {
                            if (nameEntry == part)
                            {
                                fallbackName = part;
                                fallbackHeader = potentialHeader;
                                fallbackTables = potentialTables;
                            }
                        }
                    }
                }
            }
            if (fallbackTables != null)
            {
                PdfLog.Warn("TrueType Collection does not contain \"" + fontName + "\" font, falling back to \"" + fallbackName + "\" font instead.");
                header = fallbackHeader;
                return fallbackTables;
            }
            throw new FormatError("TrueType Collection does not contain \"" + fontName + "\" font.");
        }

        private static TtCmap EmptyCmap() { return new TtCmap(); }

        /// <summary>Reads the appropriate subtable of the cmap according to 9.6.6.4 of the PDF specification.</summary>
        public static TtCmap ReadCmapTable(TtTable cmap, Stream file, bool isSymbolicFont, bool hasEncoding, int numGlyphs)
        {
            if (cmap == null)
            {
                PdfLog.Warn("No cmap table available.");
                return EmptyCmap();
            }
            int start = file.Start + (int)cmap.Offset;
            file.Pos = start;

            file.Skip(2); // version
            int numTables = file.GetUint16();

            bool havePotential = false;
            int potPlatform = 0, potEncoding = 0;
            long potOffset = 0;
            bool canBreak = false;
            // There's an order of preference in terms of which cmap subtable to use:
            // - non-symbolic fonts the preference is a 3,1 table then a 1,0 table
            // - symbolic fonts the preference is a 3,0 table then a 1,0 table
            // The following takes advantage of the fact that the tables are sorted to work.
            for (int i = 0; i < numTables; i++)
            {
                int platformId = file.GetUint16();
                int encodingId = file.GetUint16();
                long offset = (uint)file.GetInt32();
                bool useTable = false;

                // Sometimes there are multiple of the same type of table. Default to choosing the first table and skip the rest.
                if (havePotential && potPlatform == platformId && potEncoding == encodingId) continue;

                if (platformId == 0 && (encodingId == /* Unicode Default */ 0 || encodingId == /* Unicode 1.1 */ 1 || encodingId == /* Unicode BMP */ 3))
                {
                    useTable = true;
                    // Continue the loop since there still may be a higher priority table.
                }
                else if (platformId == 1 && encodingId == 0)
                {
                    useTable = true;
                }
                else if (platformId == 3 && encodingId == 1 && (hasEncoding || !havePotential))
                {
                    useTable = true;
                    if (!isSymbolicFont) canBreak = true;
                }
                else if (isSymbolicFont && platformId == 3 && encodingId == 0)
                {
                    useTable = true;

                    bool correctlySorted = true;
                    if (i < numTables - 1)
                    {
                        byte[] nextBytes = file.PeekBytes(2);
                        int nextPlatformId = nextBytes.Length >= 2 ? Int16U(nextBytes[0], nextBytes[1]) : 0;
                        if (nextPlatformId < platformId) correctlySorted = false;
                    }
                    if (correctlySorted) canBreak = true;
                }

                if (useTable)
                {
                    havePotential = true;
                    potPlatform = platformId;
                    potEncoding = encodingId;
                    potOffset = offset;
                }
                if (canBreak) break;
            }

            if (havePotential) file.Pos = (int)Math.Min(start + potOffset, int.MaxValue);
            if (!havePotential || file.PeekByte() == -1)
            {
                PdfLog.Warn("Could not find a preferred cmap table.");
                return EmptyCmap();
            }

            int format = file.GetUint16();
            bool hasShortCmap = false;
            var mappings = new List<TtMapping>();
            int j, glyphId;

            if (format == 0)
            {
                file.Skip(2 + 2); // length + language
                for (j = 0; j < 256; j++)
                {
                    int index = file.GetByte();
                    if (index <= 0) continue;
                    mappings.Add(new TtMapping { CharCode = j, GlyphId = index });
                }
                hasShortCmap = true;
            }
            else if (format == 2)
            {
                file.Skip(2 + 2); // length + language

                var subHeaderKeys = new List<int>();
                int maxSubHeaderKey = 0;
                // If subHeaderKeys[i] === 0, then i is a single-byte character. Otherwise, i is the first byte of a
                // multi-byte character, and the value is 8*index into subHeaders.
                for (int i = 0; i < 256; i++)
                {
                    int subHeaderKey = file.GetUint16() >> 3;
                    subHeaderKeys.Add(subHeaderKey);
                    maxSubHeaderKey = Math.Max(subHeaderKey, maxSubHeaderKey);
                }
                // The number of subHeaders entries is determined dynamically based on the subHeaderKeys found above.
                var subHeaders = new List<int[]>(); // firstCode, entryCount, idDelta, idRangePos
                for (int i = 0; i <= maxSubHeaderKey; i++)
                {
                    int firstCode = file.GetUint16();
                    int entryCount = file.GetUint16();
                    int b0 = file.GetByte();
                    int b1 = file.GetByte();
                    int idDelta = SignedInt16(b0, b1);
                    int idRangePos = file.Pos + file.GetUint16();
                    subHeaders.Add(new[] { firstCode, entryCount, idDelta, idRangePos });
                }
                for (int i = 0; i < 256; i++)
                {
                    if (subHeaderKeys[i] == 0)
                    {
                        // i is a single-byte code.
                        file.Pos = subHeaders[0][3] + 2 * i;
                        glyphId = file.GetUint16();
                        mappings.Add(new TtMapping { CharCode = i, GlyphId = glyphId });
                    }
                    else
                    {
                        // i is the first byte of a two-byte code.
                        int[] s = subHeaders[subHeaderKeys[i]];
                        for (j = 0; j < s[1]; j++)
                        {
                            int charCode = (i << 8) + j + s[0];
                            file.Pos = s[3] + 2 * j;
                            glyphId = file.GetUint16();
                            if (glyphId != 0) glyphId = (glyphId + s[2]) % 65536;
                            mappings.Add(new TtMapping { CharCode = charCode, GlyphId = glyphId });
                        }
                    }
                }
            }
            else if (format == 4)
            {
                file.Skip(2 + 2); // length + language

                // re-creating the table in format 4 since the encoding might be changed
                int segCount = file.GetUint16() >> 1;
                file.Skip(6); // skipping range fields
                var segEnd = new int[segCount];
                var segStart = new int[segCount];
                var segDelta = new int[segCount];
                var segOffsetIndex = new int[segCount];
                int segIndex;
                for (segIndex = 0; segIndex < segCount; segIndex++) segEnd[segIndex] = file.GetUint16();
                file.Skip(2);
                for (segIndex = 0; segIndex < segCount; segIndex++) segStart[segIndex] = file.GetUint16();
                for (segIndex = 0; segIndex < segCount; segIndex++) segDelta[segIndex] = file.GetUint16();

                int offsetsCount = 0;
                for (segIndex = 0; segIndex < segCount; segIndex++)
                {
                    int rangeOffset = file.GetUint16();
                    if (rangeOffset == 0)
                    {
                        segOffsetIndex[segIndex] = -1;
                        continue;
                    }
                    int offsetIndex = (rangeOffset >> 1) - (segCount - segIndex);
                    segOffsetIndex[segIndex] = offsetIndex;
                    offsetsCount = Math.Max(offsetsCount, offsetIndex + segEnd[segIndex] - segStart[segIndex] + 1);
                }

                var offsets = new List<int>();
                for (j = 0; j < offsetsCount; j++) offsets.Add(file.GetUint16());

                for (segIndex = 0; segIndex < segCount; segIndex++)
                {
                    int end = segEnd[segIndex];
                    int delta = segDelta[segIndex];
                    int offsetIndex = segOffsetIndex[segIndex];
                    for (j = segStart[segIndex]; j <= end; j++)
                    {
                        if (j == 0xffff) continue;
                        int gid;
                        if (offsetIndex < 0) gid = j;
                        else
                        {
                            int k = offsetIndex + j - segStart[segIndex];
                            // An offset past the data reads undefined in JS: NaN & 0xffff is 0, without the delta.
                            if (k < 0 || k >= offsets.Count) { mappings.Add(new TtMapping { CharCode = j, GlyphId = 0 }); continue; }
                            gid = offsets[k];
                        }
                        gid = (gid + delta) & 0xffff;
                        mappings.Add(new TtMapping { CharCode = j, GlyphId = gid });
                    }
                }
            }
            else if (format == 6)
            {
                file.Skip(2 + 2); // length + language
                int firstCode = file.GetUint16();
                int entryCount = file.GetUint16();
                for (j = 0; j < entryCount; j++)
                {
                    glyphId = file.GetUint16();
                    mappings.Add(new TtMapping { CharCode = firstCode + j, GlyphId = glyphId });
                }
            }
            else if (format == 12)
            {
                file.Skip(2); // reserved
                long length = (uint)file.GetInt32();
                file.Skip(4); // language

                // The header is 16 bytes; each group is 12 bytes. Bound the count by both the declared length and the
                // remaining stream bytes.
                long nGroupsRaw = (uint)file.GetInt32();
                long maxGroups = Math.Min((length - 16) / 12, (file.End - file.Pos) / 12);
                long nGroups = Math.Max(0, Math.Min(nGroupsRaw, maxGroups));
                // Stop after exceeding Unicode's 0x110000 code points, allowing the last group to finish.
                for (long g = 0; g < nGroups && mappings.Count <= 0x110000; g++)
                {
                    long startCharCode = (uint)file.GetInt32();
                    long endCharCode = (uint)file.GetInt32();
                    long glyphCode = (uint)file.GetInt32();

                    // Restrict glyph IDs to [0, numGlyphs) and char codes to Unicode.
                    long lastCharCode = glyphCode < numGlyphs
                        ? Math.Min(Math.Min(endCharCode, startCharCode + (numGlyphs - glyphCode - 1)), 0x10ffff)
                        : startCharCode - 1;

                    for (long charCode = startCharCode; charCode <= lastCharCode; charCode++)
                    {
                        mappings.Add(new TtMapping { CharCode = (int)charCode, GlyphId = (int)glyphCode++ });
                    }
                }
            }
            else
            {
                PdfLog.Warn("cmap table has unsupported format: " + format);
                return EmptyCmap();
            }

            // removing duplicate entries
            var finalMappings = new List<TtMapping>();
            var seen = new HashSet<int>();
            foreach (TtMapping m in mappings)
            {
                if (!seen.Add(m.CharCode)) continue;
                finalMappings.Add(m);
            }

            return new TtCmap
            {
                PlatformId = potPlatform,
                EncodingId = potEncoding,
                Mappings = finalMappings.OrderBy(m => m.CharCode).ToList(), // stable, like Array.sort
                HasShortCmap = hasShortCmap,
            };
        }

        /// <summary>Reads the glyph names of the post table; returns false when the table is invalid.</summary>
        public static bool ReadPostScriptTable(Stream font, TtTable post, FontProperties props, int maxpNumGlyphs)
        {
            int start = font.Start + (int)post.Offset;
            font.Pos = start;

            int length = post.Length, end = start + length;
            int version = font.GetInt32();
            // skip rest to the tables
            font.Skip(28);

            string[] glyphNames = null;
            bool valid = true;
            int i;

            switch (version)
            {
                case 0x00010000:
                    glyphNames = FontsUtils.MacStandardGlyphOrdering;
                    break;
                case 0x00020000:
                    {
                        int numGlyphs = font.GetUint16();
                        if (numGlyphs != maxpNumGlyphs)
                        {
                            valid = false;
                            break;
                        }
                        var glyphNameIndexes = new List<int>();
                        for (i = 0; i < numGlyphs; ++i)
                        {
                            int index = font.GetUint16();
                            if (index >= 32768)
                            {
                                valid = false;
                                break;
                            }
                            glyphNameIndexes.Add(index);
                        }
                        if (!valid) break;
                        var customNames = new List<string>();
                        while (font.Pos < end)
                        {
                            int strLen = font.GetByte();
                            if (strLen < 0) break;
                            // Like pdf.js, a zero length reads the rest of the stream.
                            customNames.Add(font.GetString(strLen));
                        }
                        glyphNames = new string[numGlyphs];
                        for (i = 0; i < numGlyphs; ++i)
                        {
                            int j = glyphNameIndexes[i];
                            if (j < 258)
                            {
                                glyphNames[i] = FontsUtils.MacStandardGlyphOrdering[j];
                                continue;
                            }
                            glyphNames[i] = j - 258 < customNames.Count ? customNames[j - 258] : null;
                        }
                        break;
                    }
                case 0x00030000:
                    break;
                default:
                    PdfLog.Warn("Unknown/unsupported post table version " + version);
                    valid = false;
                    if (props.DefaultEncoding != null) glyphNames = props.DefaultEncoding;
                    break;
            }
            props.GlyphNames = glyphNames;
            return valid;
        }

        /// <summary>Returns the Macintosh [0] and Windows [1] names by name id, plus the Mac/Windows name records.</summary>
        public static Dictionary<int, string>[] ReadNameTable(Stream font, TtTable nameTable, out List<TtNameRecord> records)
        {
            int start = font.Start + (int)nameTable.Offset;
            font.Pos = start;

            var names = new[] { new Dictionary<int, string>(), new Dictionary<int, string>() };
            records = new List<TtNameRecord>();
            int length = nameTable.Length, end = start + length;
            int format = font.GetUint16();
            const int Format0HeaderLength = 6;
            if (format != 0 || length < Format0HeaderLength)
            {
                // unsupported name table format or table "too" small
                return names;
            }
            int numRecords = font.GetUint16();
            int stringsStart = font.GetUint16();
            const int NameRecordLength = 12;
            int i;

            for (i = 0; i < numRecords && font.Pos + NameRecordLength <= end; i++)
            {
                var r = new TtNameRecord
                {
                    Platform = font.GetUint16(),
                    Encoding = font.GetUint16(),
                    Language = font.GetUint16(),
                    Name = font.GetUint16(),
                    Length = font.GetUint16(),
                    Offset = font.GetUint16(),
                };
                // using only Macintosh and Windows platform/encoding names
                if (IsMacNameRecord(r) || IsWinNameRecord(r)) records.Add(r);
            }
            for (i = 0; i < records.Count; i++)
            {
                TtNameRecord record = records[i];
                if (record.Length <= 0) continue; // Nothing to process, ignoring.
                int pos = start + stringsStart + record.Offset;
                if (pos + record.Length > end) continue; // outside of name table, ignoring
                font.Pos = pos;
                int nameIndex = record.Name;
                if (record.Encoding != 0)
                {
                    // unicode
                    var sb = new System.Text.StringBuilder();
                    for (int j = 0; j < record.Length; j += 2) sb.Append((char)(font.GetUint16() & 0xffff));
                    names[1][nameIndex] = sb.ToString();
                }
                else
                {
                    names[0][nameIndex] = font.GetString(record.Length);
                }
            }
            return names;
        }

        public static bool IsMacNameRecord(TtNameRecord r) { return r.Platform == 1 && r.Encoding == 0 && r.Language == 0; }

        public static bool IsWinNameRecord(TtNameRecord r) { return r.Platform == 3 && r.Encoding == 1 && r.Language == 0x409; }

        private sealed class LocaEntry
        {
            public int Index;
            public long Offset;
            public long EndOffset;
        }

        private const int GlyphHeaderSize = 10;

        /// <summary>
        /// The glyphs pdf.js would drop when sanitizing the glyf table (sanitizeGlyphLocations): out of range or tiny
        /// glyphs, bad contour counts, glyphs without coordinates, composite glyph cycles. Index is the glyph id.
        /// </summary>
        public static bool[] FindMissingGlyphs(byte[] locaData, byte[] glyfData, int numGlyphs, bool isGlyphLocationsLong)
        {
            int itemSize = isGlyphLocationsLong ? 4 : 2;
            long oldGlyfDataLength = glyfData.Length;
            var locaEntries = new List<LocaEntry>();
            int i, j;
            // There are numGlyphs + 1 loca table entries.
            for (i = 0, j = 0; i < numGlyphs + 1; i++, j += itemSize)
            {
                long offset;
                if (isGlyphLocationsLong)
                {
                    offset = (int)((At(locaData, j) << 24) | (At(locaData, j + 1) << 16) | (At(locaData, j + 2) << 8) | At(locaData, j + 3));
                }
                else
                {
                    offset = (At(locaData, j) << 9) | (At(locaData, j + 1) << 1);
                }
                if (offset > oldGlyfDataLength) offset = oldGlyfDataLength;
                locaEntries.Add(new LocaEntry { Index = i, Offset = offset });
            }
            // The offsets might not be in order, so sort them to find the end offset of each glyph.
            List<LocaEntry> sorted = locaEntries.OrderBy(e => e.Offset).ToList();
            for (i = 0; i < numGlyphs; i++) sorted[i].EndOffset = sorted[i + 1].Offset;
            // Calculate the endOffset of the "first" glyph correctly when there are *multiple* empty ones at the start.
            for (i = 0; i < numGlyphs; i++)
            {
                LocaEntry e = locaEntries[i];
                if (e.Offset != 0 || e.EndOffset != 0) break;
                long nextOffset = locaEntries[i + 1].Offset;
                if (nextOffset == 0) continue;
                e.EndOffset = nextOffset;
                break;
            }
            // If the last offset is 0 in the loca table the endOffset of the last glyph is the end of the data.
            if (numGlyphs >= 1)
            {
                LocaEntry last = locaEntries[numGlyphs - 1];
                if (last.Offset != 0 && last.EndOffset == 0) last.EndOffset = oldGlyfDataLength;
            }

            HashSet<int> dropped = PruneCompositeGlyphCycles(glyfData, locaEntries, numGlyphs);
            var missing = new bool[numGlyphs];
            for (i = 0; i < numGlyphs; i++)
            {
                missing[i] = dropped.Contains(i) || !IsValidGlyph(glyfData, locaEntries[i].Offset, locaEntries[i].EndOffset);
            }
            return missing;
        }

        private static int S16(byte[] d, long p) { return (short)((At(d, (int)p) << 8) | At(d, (int)p + 1)); }

        /// <summary>The checks of sanitizeGlyph that leave a glyph empty (a glyph profile of length 0).</summary>
        private static bool IsValidGlyph(byte[] source, long sourceStart, long sourceEnd)
        {
            if (sourceStart < 0 || sourceStart >= source.Length || sourceEnd > source.Length || sourceEnd - sourceStart <= 12)
            {
                // If the offsets are wrong or the glyph is too small, remove it.
                return false;
            }
            int s = (int)sourceStart;
            int glyfLength = (int)(sourceEnd - sourceStart);
            Func<int, int> g = idx => idx < glyfLength ? source[s + idx] : 0;

            int contoursCount = (short)((g(0) << 8) | g(1));
            if (contoursCount < 0)
            {
                // OTS doesn't like contour count to be less than -1: the glyph data offsets are very likely wrong.
                return contoursCount >= -1;
            }

            int i, j = 10, flagsCount = 0;
            for (i = 0; i < contoursCount; i++)
            {
                int endPoint = (g(j) << 8) | g(j + 1);
                flagsCount = endPoint + 1;
                j += 2;
            }
            // skipping instructions
            int instructionsLength = (g(j) << 8) | g(j + 1);
            j += 2 + instructionsLength;
            // validating flags
            double coordinatesLength = 0;
            for (i = 0; i < flagsCount; i++)
            {
                int flag = j < glyfLength ? g(j) : 0;
                j++;
                int xLength = 2;
                if ((flag & 2) != 0) xLength = 1;
                else if ((flag & 16) != 0) xLength = 0;
                int yLength = 2;
                if ((flag & 4) != 0) yLength = 1;
                else if ((flag & 32) != 0) yLength = 0;
                int xyLength = xLength + yLength;
                coordinatesLength += xyLength;
                if ((flag & 8) != 0)
                {
                    if (j >= glyfLength)
                    {
                        // The repeat count is undefined in JS: the sums turn NaN and the glyph is kept.
                        return true;
                    }
                    int repeat = g(j++);
                    i += repeat;
                    coordinatesLength += repeat * xyLength;
                }
            }
            // glyph without coordinates will be rejected
            if (coordinatesLength == 0) return false;
            // not enough data for coordinates
            return j + coordinatesLength <= glyfLength;
        }

        private sealed class Component
        {
            public int Gid;
        }

        private static HashSet<int> PruneCompositeGlyphCycles(byte[] glyf, List<LocaEntry> locaEntries, int numGlyphs)
        {
            const int ArgsAreWords = 1, HaveScale = 1 << 3, MoreComponents = 1 << 5, HaveXyScale = 1 << 6, HaveTwoByTwo = 1 << 7;
            var components = new List<Component>[numGlyphs];
            for (int i = 0; i < numGlyphs; i++)
            {
                long offset = locaEntries[i].Offset;
                long endOffset = Math.Min(locaEntries[i].EndOffset, glyf.Length);
                if (endOffset - offset <= GlyphHeaderSize || S16(glyf, offset) >= 0) continue;
                var comps = new List<Component>();
                long p = offset + GlyphHeaderSize;
                while (p + 4 <= endOffset)
                {
                    int flags = (At(glyf, (int)p) << 8) | At(glyf, (int)p + 1);
                    int gid = (At(glyf, (int)p + 2) << 8) | At(glyf, (int)p + 3);
                    int size = 4 + ((flags & ArgsAreWords) != 0 ? 4 : 2);
                    if ((flags & HaveScale) != 0) size += 2;
                    else if ((flags & HaveXyScale) != 0) size += 4;
                    else if ((flags & HaveTwoByTwo) != 0) size += 8;
                    comps.Add(new Component { Gid = gid });
                    p += size;
                    if ((flags & MoreComponents) == 0) break;
                }
                if (comps.Count > 0) components[i] = comps;
            }

            const int White = 0, Gray = 1, Black = 2;
            var state = new byte[numGlyphs];
            var backEdges = new Dictionary<int, HashSet<int>>();
            for (int start = 0; start < numGlyphs; start++)
            {
                if (state[start] != White || components[start] == null) continue;
                var stack = new List<int[]> { new[] { start, 0 } };
                state[start] = Gray;
                while (stack.Count > 0)
                {
                    int[] top = stack[stack.Count - 1];
                    List<Component> comps = components[top[0]];
                    if (comps == null || top[1] >= comps.Count)
                    {
                        state[top[0]] = Black;
                        stack.RemoveAt(stack.Count - 1);
                        continue;
                    }
                    int compIdx = top[1]++;
                    int next = comps[compIdx].Gid;
                    if (next >= numGlyphs || state[next] == Black) continue;
                    if (state[next] == White)
                    {
                        state[next] = Gray;
                        stack.Add(new[] { next, 0 });
                        continue;
                    }
                    HashSet<int> set;
                    if (!backEdges.TryGetValue(top[0], out set)) backEdges[top[0]] = set = new HashSet<int>();
                    set.Add(compIdx);
                }
            }

            var droppedGlyphs = new HashSet<int>();
            foreach (KeyValuePair<int, HashSet<int>> kv in backEdges)
            {
                // A glyph whose components are all cyclic is dropped; otherwise only the cyclic components are removed.
                if (components[kv.Key].Count - kv.Value.Count == 0) droppedGlyphs.Add(kv.Key);
            }
            return droppedGlyphs;
        }
    }
}
