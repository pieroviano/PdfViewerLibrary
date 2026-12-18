// Ported from pdf.js src/core/fonts.js (Font.convert, Font.checkAndRepair's glyph mapping decisions, adjustMapping,
// adjustType1ToUnicode, adjustTrueTypeToUnicode, fillToUnicodeFromGlyphNames) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: building the sanitized OpenType file (see Font.cs). The original font program is kept in Font.Data and the
// glyph ids pdf.js stores in the rewritten font's cmap are kept in Font.FontCharToGlyphId, so outlines can be drawn
// from the original program (Font.GetGlyphOutline).
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>A CFF font program: a <see cref="CFFFont"/> (Type1C/CIDFontType0C) or a Type 1 font converted to CFF.</summary>
    internal sealed class CffProgram
    {
        private readonly CFFFont _cff;
        private readonly Type1Font _type1;

        public CffProgram(CFFFont cff) { _cff = cff; }

        public CffProgram(Type1Font type1) { _type1 = type1; }

        public bool IsCompiled { get { return _cff != null ? _cff.IsCompiled : _type1.IsCompiled; } }

        public byte[] Data { get { return _cff != null ? _cff.Data : _type1.Data; } }

        /// <summary>
        /// Glyph 0 is reserved for .notdef, hence characters using glyph 0 are mapped to a copy of it. Type 1 fonts have
        /// a .notdef inserted at the beginning, so glyph 0 becomes glyph 1. CFF fonts get a copy appended (or written over
        /// an empty glyph), 0 when no slot was available.
        /// </summary>
        public int GlyphZeroId { get { return _cff != null ? _cff.GlyphZeroId : 1; } }

        public Dictionary<int, double[]> Seacs { get { return _cff != null ? _cff.Seacs : _type1.Seacs; } }

        public Dictionary<int, int> GetGlyphMapping(FontProperties properties)
        {
            return _cff != null ? _cff.GetGlyphMapping() : _type1.GetGlyphMapping(properties);
        }

        public bool HasGlyphId(int id) { return _cff != null ? _cff.HasGlyphId(id) : _type1.HasGlyphId(id); }

        /// <summary>The glyph names by glyph id (null for CID values).</summary>
        public List<string> GetCharset()
        {
            if (_type1 != null) return _type1.GetCharset();
            var result = new List<string>();
            foreach (object o in _cff.GetCharset()) result.Add(o as string);
            return result;
        }
    }

    public sealed partial class Font
    {
        private Func<CompiledFont> _rendererFactory;
        private CompiledFont _renderer;
        private bool _isCffCompiled;
        private readonly Dictionary<int, object> _outlines = new Dictionary<int, object>();

        /// <summary>
        /// The font program: the original TrueType/OpenType file (<see cref="FontDataFormat.TrueType"/>,
        /// <see cref="FontDataFormat.OpenTypeCff"/>) or a bare CFF (<see cref="FontDataFormat.Cff"/>, also for Type 1 fonts,
        /// which are converted). Null when the font has no usable program.
        /// </summary>
        public byte[] Data { get; private set; }

        public FontDataFormat DataFormat { get; private set; }

        /// <summary>The original Type 1 program (PFA/PFB bytes) of a simple Type 1 font; null otherwise.</summary>
        internal byte[] Type1Raw { get; private set; }

        /// <summary>The glyph name of each glyph id of <see cref="Data"/> for a font with <see cref="Type1Raw"/>.</summary>
        internal List<string> Type1GlyphNames { get; private set; }

        /// <summary>The glyph outline renderer of the font program (null without a program).</summary>
        public CompiledFont Renderer
        {
            get
            {
                if (_renderer == null && _rendererFactory != null) _renderer = _rendererFactory();
                return _renderer;
            }
        }

        /// <summary>
        /// The outline of a glyph of <see cref="Data"/> (the ids of <see cref="Glyph.GlyphId"/>); null when the font has
        /// no program or the id is outside it. A glyph that cannot be compiled throws, every time.
        /// </summary>
        public GlyphOutline GetGlyphOutline(int glyphId)
        {
            CompiledFont renderer = Renderer;
            if (renderer == null || glyphId < 0 || glyphId >= renderer.Glyphs.Count) return null;
            object cached;
            if (!_outlines.TryGetValue(glyphId, out cached))
            {
                try
                {
                    cached = renderer.CompileGlyph(renderer.Glyphs[glyphId], glyphId);
                }
                catch (Exception ex)
                {
                    cached = ex; // Avoid attempting to re-compile a corrupt glyph.
                }
                _outlines[glyphId] = cached;
            }
            var error = cached as Exception;
            if (error != null) throw new PdfException(error.Message, error);
            return (GlyphOutline)cached;
        }

        private void ResetEmbeddedState()
        {
            Data = null;
            Type1Raw = null;
            Type1GlyphNames = null;
            DataFormat = FontDataFormat.None;
            _rendererFactory = null;
            _renderer = null;
            IsOpenType = false;
            FontCharToGlyphId = null;
            ToFontChar = new Dictionary<int, object>();
            SeacMap = null;
        }

        private sealed class AdjustedMapping
        {
            public Dictionary<int, int> ToFontChar = new Dictionary<int, int>();
            public Dictionary<int, int> CharCodeToGlyphId = new Dictionary<int, int>();
            public int NextAvailableFontCharCode;
        }

        /// <summary>
        /// Rebuilds the char code to glyph ID map by moving all char codes to the private use area. This is done to avoid
        /// issues with various problematic unicode areas where either a glyph won't be drawn or is deformed by a shaper.
        /// (The unicode extras of the generated cmap table are left out.)
        /// </summary>
        private static AdjustedMapping AdjustMapping(Dictionary<int, int> charCodeToGlyphId, Func<int, bool> hasGlyph, int newGlyphZeroId)
        {
            var result = new AdjustedMapping();
            int privateUseAreaIndex = 0;
            int nextAvailableFontCharCode = PrivateUseAreas[privateUseAreaIndex][0];
            int privateUseOffetEnd = PrivateUseAreas[privateUseAreaIndex][1];

            foreach (KeyValuePair<int, int> kv in charCodeToGlyphId)
            {
                int charCode = kv.Key, gid = kv.Value;
                // For missing glyphs don't create the mappings so the glyph isn't drawn.
                if (!hasGlyph(gid)) continue;
                if (nextAvailableFontCharCode > privateUseOffetEnd)
                {
                    privateUseAreaIndex++;
                    if (privateUseAreaIndex >= PrivateUseAreas.Length)
                    {
                        PdfLog.Warn("Ran out of space in font private use area.");
                        break;
                    }
                    nextAvailableFontCharCode = PrivateUseAreas[privateUseAreaIndex][0];
                    privateUseOffetEnd = PrivateUseAreas[privateUseAreaIndex][1];
                }
                int fontCharCode = nextAvailableFontCharCode++;
                int glyphId = gid == 0 ? newGlyphZeroId : gid;
                result.CharCodeToGlyphId[fontCharCode] = glyphId;
                result.ToFontChar[charCode] = fontCharCode;
            }
            result.NextAvailableFontCharCode = nextAvailableFontCharCode;
            return result;
        }

        private void SetMapping(AdjustedMapping newMapping)
        {
            var toFontChar = new Dictionary<int, object>();
            foreach (KeyValuePair<int, int> kv in newMapping.ToFontChar) toFontChar[kv.Key] = kv.Value;
            ToFontChar = toFontChar;
            FontCharToGlyphId = newMapping.CharCodeToGlyphId;
        }

        /// <summary>pdf.js adjustType1ToUnicode: use the font's built-in encoding to improve text selection.</summary>
        private static void AdjustType1ToUnicode(FontProperties properties, string[] builtInEncoding)
        {
            if (properties.HasIncludedToUnicodeMap) return; // The font dictionary has a `ToUnicode` entry.
            if (ReferenceEquals(builtInEncoding, properties.DefaultEncoding)) return; // No point if the encodings match.
            if (properties.ToUnicode is IdentityToUnicodeMap) return;
            var toUnicode = new CharCodeMap();
            GlyphsUnicodeTextMap glyphsUnicodeMap = Unicode.GetGlyphsUnicodeForText(properties.Name);
            for (int charCode = 0; charCode < builtInEncoding.Length; charCode++)
            {
                string glyphName = builtInEncoding[charCode];
                if (glyphName == null) continue; // a hole
                if (properties.HasEncoding)
                {
                    if (!string.IsNullOrEmpty(properties.BaseEncodingName) || (properties.Differences != null && properties.Differences.ContainsKey(charCode)))
                    {
                        continue; // The font dictionary has an `Encoding`/`Differences` entry.
                    }
                }
                object unicode = FontHelpers.GetUnicodeForGlyph(glyphName, glyphsUnicodeMap);
                if (FontHelpers.IsMinusOne(unicode))
                {
                    // Ignore the suffix, as for the `Differences` entries (e.g. "a.sc").
                    unicode = FontHelpers.GetUnicodeForGlyphBaseName(glyphName, glyphsUnicodeMap);
                }
                if (!FontHelpers.IsMinusOne(unicode)) toUnicode.Set((uint)charCode, Unicode.GlyphUnicodeToString(unicode));
            }
            properties.ToUnicode.Amend(toUnicode);
        }

        /// <summary>pdf.js adjustTrueTypeToUnicode: infer WinAnsiEncoding from the name table of a symbolic font.</summary>
        private static void AdjustTrueTypeToUnicode(FontProperties properties, bool isSymbolicFont, List<TtNameRecord> nameRecords)
        {
            if (properties.HasIncludedToUnicodeMap) return; // The font dictionary has a `ToUnicode` entry.
            if (properties.HasEncoding) return; // The font dictionary has an `Encoding` entry.
            if (properties.ToUnicode is IdentityToUnicodeMap) return;
            if (!isSymbolicFont) return; // A non-symbolic font should default to `StandardEncoding`.
            if (nameRecords.Count == 0) return;

            // Try to infer if the fallback encoding should really be `WinAnsiEncoding`.
            if (ReferenceEquals(properties.DefaultEncoding, Encodings.WinAnsiEncoding)) return;
            foreach (TtNameRecord r in nameRecords)
            {
                if (!TrueTypeTables.IsWinNameRecord(r)) return; // Not Windows, hence `WinAnsiEncoding` wouldn't make sense.
            }
            string[] encoding = Encodings.WinAnsiEncoding;

            var toUnicode = new CharCodeMap();
            GlyphsUnicodeTextMap glyphsUnicodeMap = Unicode.GetGlyphsUnicodeForText(properties.Name);
            for (int charCode = 0; charCode < encoding.Length; charCode++)
            {
                string glyphName = encoding[charCode];
                if (string.IsNullOrEmpty(glyphName)) continue;
                object unicode = glyphsUnicodeMap[glyphName];
                if (unicode == null) continue;
                toUnicode.Set((uint)charCode, Unicode.GlyphUnicodeToString(unicode));
            }
            properties.ToUnicode.Amend(toUnicode);
        }

        /// <summary>Fill the gaps of an incomplete ToUnicode map with the names of the glyphs drawn by the font.</summary>
        private static void FillToUnicodeFromGlyphNames(IToUnicodeMap toUnicode, Dictionary<int, int> charCodeToGlyphId, List<string> glyphNames,
            Func<int, bool> hasGlyph, string fontName)
        {
            var map = new CharCodeMap();
            GlyphsUnicodeTextMap glyphsUnicodeMap = Unicode.GetGlyphsUnicodeForText(fontName);
            foreach (KeyValuePair<int, int> kv in charCodeToGlyphId)
            {
                int charCode = kv.Key, glyphId = kv.Value;
                if (toUnicode.Has(charCode) || !hasGlyph(glyphId)) continue;
                object unicode = FontHelpers.GetUnicodeForGlyphBaseName(glyphId >= 0 && glyphId < glyphNames.Count ? glyphNames[glyphId] : null, glyphsUnicodeMap);
                if (!FontHelpers.IsMinusOne(unicode) && !FontHelpers.IsZero(unicode)) map.Set((uint)charCode, Unicode.GlyphUnicodeToString(unicode));
            }
            toUnicode.Amend(map);
        }

        private void ConvertCff(string fontName, CffProgram font, FontProperties properties)
        {
            _isCffCompiled = font.IsCompiled;

            // TODO (pdf.js): Check the charstring widths to determine this.
            properties.FixedPitch = false;

            if (properties.BuiltInEncoding != null)
            {
                // For Type1 fonts that do not include either `ToUnicode` or `Encoding` data, attempt to use the
                // `builtInEncoding` to improve text selection.
                AdjustType1ToUnicode(properties, properties.BuiltInEncoding);
            }

            int glyphZeroId = font.GlyphZeroId;
            Dictionary<int, int> mapping = font.GetGlyphMapping(properties);
            Func<int, bool> hasGlyph = font.HasGlyphId;

            AdjustedMapping newMapping = AdjustMapping(mapping, hasGlyph, glyphZeroId);
            SetMapping(newMapping);

            List<string> charset = null;
            // Done after `adjustMapping` to only use the explicit entries for the cmap.
            if (properties.HasIncludedToUnicodeMap && !properties.Composite && ToUnicode is ToUnicodeMap)
            {
                charset = font.GetCharset();
                FillToUnicodeFromGlyphNames(ToUnicode, mapping, charset, hasGlyph, properties.Name);
            }

            Dictionary<int, double[]> seacs = font.Seacs;
            if (FontsUtils.SeacAnalysisEnabled && seacs != null && seacs.Count > 0)
            {
                double[] matrix = properties.FontMatrix ?? new[] { 0.001, 0, 0, 0.001, 0, 0 };
                if (charset == null) charset = font.GetCharset();
                var seacMap = new Dictionary<int, SeacEntry>();
                foreach (KeyValuePair<int, double[]> kv in seacs)
                {
                    int glyphId = kv.Key;
                    double[] seac = kv.Value;
                    string baseGlyphName = FontHelpers.EncodingName(Encodings.StandardEncoding, (int)seac[2]);
                    string accentGlyphName = FontHelpers.EncodingName(Encodings.StandardEncoding, (int)seac[3]);
                    int baseGlyphId = baseGlyphName == null ? -1 : charset.IndexOf(baseGlyphName);
                    int accentGlyphId = accentGlyphName == null ? -1 : charset.IndexOf(accentGlyphName);
                    if (baseGlyphId < 0 || accentGlyphId < 0) continue;
                    var accentOffset = new[]
                    {
                        seac[0] * matrix[0] + seac[1] * matrix[2] + matrix[4],
                        seac[0] * matrix[1] + seac[1] * matrix[3] + matrix[5],
                    };

                    // There's no point in mapping it if the char code was never mapped to begin with.
                    var charCodes = mapping.Where(m => m.Value == glyphId).Select(m => m.Key).ToList();
                    foreach (int charCode in charCodes)
                    {
                        // Find a fontCharCode that maps to the base and accent glyphs. If one doesn't exists, create it.
                        Dictionary<int, int> charCodeToGlyphId = newMapping.CharCodeToGlyphId;
                        int baseFontCharCode = CreateCharCode(newMapping, charCodeToGlyphId, baseGlyphId);
                        int accentFontCharCode = CreateCharCode(newMapping, charCodeToGlyphId, accentGlyphId);
                        seacMap[charCode] = new SeacEntry
                        {
                            BaseFontCharCode = baseFontCharCode,
                            AccentFontCharCode = accentFontCharCode,
                            AccentOffset = accentOffset,
                        };
                    }
                }
                properties.SeacMap = seacMap;
            }

            byte[] data = font.Data;
            Data = data;
            DataFormat = FontDataFormat.Cff;
            double[] fontMatrix = properties.FontMatrix;
            bool validate = !_isCffCompiled;
            _rendererFactory = () =>
            {
                CffFontInfo info = FontRendererFactory.ParseCff(data, 0, data.Length, FontsUtils.SeacAnalysisEnabled, validate);
                return new Type2Compiled(info, null, fontMatrix);
            };
        }

        private static int CreateCharCode(AdjustedMapping newMapping, Dictionary<int, int> charCodeToGlyphId, int glyphId)
        {
            foreach (KeyValuePair<int, int> kv in charCodeToGlyphId)
            {
                if (glyphId == kv.Value) return kv.Key;
            }
            newMapping.CharCodeToGlyphId[newMapping.NextAvailableFontCharCode] = glyphId;
            return newMapping.NextAvailableFontCharCode++;
        }

        private static TtTable GetTable(Dictionary<string, TtTable> tables, string tag)
        {
            TtTable t;
            return tables.TryGetValue(tag, out t) ? t : null;
        }

        private static object ConvertCidStringStrict(int charCode, string cid)
        {
            switch (cid.Length)
            {
                case 1: return (int)cid[0];
                case 2: return (cid[0] << 8) | cid[1];
            }
            throw new FormatError("Unsupported CID string (charCode " + charCode + "): \"" + cid + "\".");
        }

        /// <summary>
        /// pdf.js checkAndRepair, reduced to the glyph mapping decisions: reads the tables of a TrueType/OpenType file and
        /// maps the char codes to glyph ids exactly like pdf.js, without rewriting the file.
        /// </summary>
        private void CheckAndRepair(string name, BaseStream fileStream, FontProperties properties)
        {
            byte[] fileBytes = fileStream.GetBytes();
            var font = new Stream(fileBytes);

            TtHeader header;
            Dictionary<string, TtTable> tables;
            if (TrueTypeTables.IsTrueTypeCollectionFile(font))
            {
                tables = TrueTypeTables.ReadTrueTypeCollectionData(font, Name, out header);
            }
            else
            {
                header = TrueTypeTables.ReadOpenTypeHeader(font);
                tables = TrueTypeTables.ReadTables(font, header.NumTables);
            }

            TtTable cffTable = GetTable(tables, "CFF ");
            bool isTrueType = cffTable == null;
            CFF parsedCff = null;
            if (!isTrueType)
            {
                try
                {
                    parsedCff = new CFFParser(new Stream(cffTable.Data), properties, FontsUtils.SeacAnalysisEnabled).Parse();
                }
                catch (Exception)
                {
                    PdfLog.Warn("Failed to parse font " + properties.LoadedName);
                }

                // OpenType font (skip composite fonts with non-default glyph mapping).
                if ((header.Version == "OTTO" && (!properties.Composite || (properties.FontFileN == "FontFile3" && parsedCff != null && parsedCff.IsCIDFont)))
                    || GetTable(tables, "head") == null || GetTable(tables, "hhea") == null || GetTable(tables, "maxp") == null || GetTable(tables, "post") == null)
                {
                    // No major tables: throwing everything at `CFFFont`.
                    ConvertCff(name, new CffProgram(new CFFFont(new Stream(cffTable.Data), properties)), properties);
                    return;
                }

                IsOpenType = true;
            }
            else
            {
                if (GetTable(tables, "loca") == null) throw new FormatError("Required \"loca\" table is not found");
                if (GetTable(tables, "glyf") == null)
                {
                    PdfLog.Warn("Required \"glyf\" table is not found -- trying to recover.");
                    tables["glyf"] = new TtTable { Tag = "glyf", Data = new byte[0] };
                }
                IsOpenType = false;
            }

            TtTable maxp = GetTable(tables, "maxp"), head = GetTable(tables, "head"), loca = isTrueType ? GetTable(tables, "loca") : null;
            if (maxp == null) throw new FormatError("Required \"maxp\" table is not found");

            int numGlyphsFromCFF = -1;
            byte[] cffBytes = null;
            bool cffCompiled = false;
            int cffGlyphZeroId = 0;
            if (parsedCff != null)
            {
                try
                {
                    int dupId = parsedCff.DuplicateFirstGlyph();
                    cffBytes = new CFFCompiler(parsedCff).Compile();
                    cffTable.Data = cffBytes;
                    cffCompiled = true;
                    cffGlyphZeroId = dupId;
                    _isCffCompiled = true;
                    numGlyphsFromCFF = parsedCff.CharStrings.Count;
                }
                catch (Exception)
                {
                    PdfLog.Warn("Failed to compile font " + properties.LoadedName);
                }
            }
            if (cffBytes == null && cffTable != null) cffBytes = cffTable.Data;

            font.Pos = font.Start + (int)maxp.Offset;
            int version = font.GetInt32();
            int numGlyphs = numGlyphsFromCFF >= 0 ? numGlyphsFromCFF : font.GetUint16();

            if (version != 0x00010000 && version != 0x00005000)
            {
                // https://learn.microsoft.com/en-us/typography/opentype/spec/maxp
                if (maxp.Length != 6 && maxp.Length < 32) throw new FormatError("\"maxp\" table has a wrong version number");
            }

            if (head == null) throw new FormatError("Required \"head\" table is not found");
            int isGlyphLocationsLong = TrueTypeTables.Int16U(TrueTypeTables.At(head.Data, 50), TrueTypeTables.At(head.Data, 51));
            if (loca != null)
            {
                int locaLength = isGlyphLocationsLong != 0 ? (numGlyphs + 1) * 4 : (numGlyphs + 1) * 2;
                if (loca.Length != locaLength)
                {
                    PdfLog.Warn("Incorrect 'loca' table length -- attempting to fix it.");
                    // The length of the loca table is wrong (see #13425), so we check if we have enough space to fix it.
                    List<TtTable> sortedTables = tables.Values.Where(t => t != null).OrderBy(t => t.Offset).ToList();
                    int locaIndex = sortedTables.IndexOf(loca);
                    TtTable nextTable = locaIndex + 1 < sortedTables.Count ? sortedTables[locaIndex + 1] : null;
                    if (nextTable != null && loca.Offset + locaLength < nextTable.Offset)
                    {
                        var data = new byte[locaLength];
                        long avail = Math.Max(0, Math.Min(locaLength, fileBytes.Length - loca.Offset));
                        if (avail > 0) Buffer.BlockCopy(fileBytes, (int)loca.Offset, data, 0, (int)avail);
                        loca.Data = avail == locaLength ? data : data.Take((int)avail).ToArray();
                        loca.Length = locaLength;
                    }
                }
            }

            // sanitizeHead: the indexToLocFormat of the loca table.
            int indexToLocFormat = TrueTypeTables.SignedInt16(TrueTypeTables.At(head.Data, 50), TrueTypeTables.At(head.Data, 51));
            bool locaIsLong = indexToLocFormat == 1;
            if (indexToLocFormat < 0 || indexToLocFormat > 1)
            {
                PdfLog.Information("Attempting to fix invalid indexToLocFormat in head table: " + indexToLocFormat);
                // The number of entries in the loca table should be numGlyphs + 1; work backwards to deduce the size of
                // each offset.
                int numGlyphsPlusOne = numGlyphs + 1;
                int locaDataLength = isTrueType ? loca.Length : 0;
                if (locaDataLength == numGlyphsPlusOne << 1) locaIsLong = false;
                else if (locaDataLength == numGlyphsPlusOne << 2) locaIsLong = true;
                else throw new FormatError("Could not fix indexToLocFormat: " + indexToLocFormat);
            }

            bool[] missingGlyphs = null;
            TtTable glyf = isTrueType ? GetTable(tables, "glyf") : null;
            if (isTrueType)
            {
                missingGlyphs = TrueTypeTables.FindMissingGlyphs(loca.Data, glyf.Data, numGlyphs, isGlyphLocationsLong != 0);
            }
            TtTable hhea = GetTable(tables, "hhea");
            if (hhea == null) throw new FormatError("Required \"hhea\" table is not found");

            // Extract some more font properties from the OpenType head and hhea tables; yMin and descent value are
            // always negative. PDF FontDescriptor metrics lie -- using data from actual font, unless they're obviously wrong.
            int unitsPerEm = TrueTypeTables.Int16U(TrueTypeTables.At(head.Data, 18), TrueTypeTables.At(head.Data, 19));
            int ascent = TrueTypeTables.SignedInt16(TrueTypeTables.At(hhea.Data, 4), TrueTypeTables.At(hhea.Data, 5));
            int descent = TrueTypeTables.SignedInt16(TrueTypeTables.At(hhea.Data, 6), TrueTypeTables.At(hhea.Data, 7));
            int lineGap = TrueTypeTables.SignedInt16(TrueTypeTables.At(hhea.Data, 8), TrueTypeTables.At(hhea.Data, 9));
            // Four ems leaves room for unusually tall fonts while filtering out implausible heights.
            if (ascent > 0 && descent <= 0 && ascent - descent <= 4 * unitsPerEm)
            {
                Ascent = (double)ascent / unitsPerEm;
                Descent = (double)descent / unitsPerEm;
                LineGap = (double)lineGap / unitsPerEm;
            }
            else
            {
                LineGap = 0;
            }
            LineHeight = Ascent - Descent + LineGap;

            // The 'post' table has glyphs names.
            TtTable post = GetTable(tables, "post");
            if (post != null) TrueTypeTables.ReadPostScriptTable(font, post, properties, numGlyphs);

            var charCodeToGlyphId = new Dictionary<int, int>();

            // Helper function to try to skip mapping of empty glyphs.
            Func<int, bool> hasGlyph = glyphId => missingGlyphs == null || glyphId < 0 || glyphId >= missingGlyphs.Length || !missingGlyphs[glyphId];

            if (properties.Composite)
            {
                Dictionary<int, int> cidToGidMap = properties.CidToGidMap;
                bool isCidToGidMapEmpty = cidToGidMap == null || cidToGidMap.Count == 0;

                properties.CMap.ForEach((charCodeU, cidObj) =>
                {
                    int charCode = unchecked((int)charCodeU);
                    var cidString = cidObj as string;
                    if (cidString != null) cidObj = ConvertCidStringStrict(charCode, cidString);
                    int cid = (int)cidObj;
                    if (cid > 0xffff) throw new FormatError("Max size of CID is 65,535");
                    int glyphId;
                    if (isCidToGidMapEmpty) glyphId = cid;
                    else if (!cidToGidMap.TryGetValue(cid, out glyphId)) glyphId = -1;

                    if (glyphId >= 0 && glyphId < numGlyphs && hasGlyph(glyphId)) charCodeToGlyphId[charCode] = glyphId;
                });
            }
            else
            {
                // Most of the following logic in this code branch is based on the 9.6.6.4 of the PDF spec.
                TtCmap cmapTable = TrueTypeTables.ReadCmapTable(GetTable(tables, "cmap"), font, IsSymbolicFont, properties.HasEncoding, numGlyphs);
                int cmapPlatformId = cmapTable.PlatformId;
                int cmapEncodingId = cmapTable.EncodingId;
                List<TtMapping> cmapMappings = cmapTable.Mappings;
                string[] baseEncoding = new string[0];
                bool forcePostTable = false;
                if (properties.HasEncoding && (properties.BaseEncodingName == "MacRomanEncoding" || properties.BaseEncodingName == "WinAnsiEncoding"))
                {
                    baseEncoding = Encodings.GetEncoding(properties.BaseEncodingName);
                }

                // If the font has an encoding and is not symbolic then follow the rules in section 9.6.6.4 of the spec on
                // how to map 3,1 and 1,0 cmaps.
                if (properties.HasEncoding && !IsSymbolicFont && ((cmapPlatformId == 3 && cmapEncodingId == 1) || (cmapPlatformId == 1 && cmapEncodingId == 0)))
                {
                    Dictionary<string, int> glyphsUnicodeMap = GlyphList.GetGlyphsUnicode();
                    var byCharCode = new Dictionary<int, int>();
                    foreach (TtMapping m in cmapMappings) if (!byCharCode.ContainsKey(m.CharCode)) byCharCode[m.CharCode] = m.GlyphId;

                    for (int charCode = 0; charCode < 256; charCode++)
                    {
                        string glyphName;
                        if (Differences.ContainsKey(charCode)) glyphName = Differences[charCode];
                        else if (baseEncoding.Length > 0 && baseEncoding[charCode] != "") glyphName = baseEncoding[charCode];
                        else glyphName = Encodings.StandardEncoding[charCode];
                        if (string.IsNullOrEmpty(glyphName)) continue;
                        // Ensure that non-standard glyph names are resolved to valid ones.
                        string standardGlyphName = FontsUtils.RecoverGlyphName(glyphName, glyphsUnicodeMap);

                        int unicodeOrCharCode = int.MinValue; // int.MinValue: undefined
                        if (cmapPlatformId == 3 && cmapEncodingId == 1)
                        {
                            int u;
                            if (glyphsUnicodeMap.TryGetValue(standardGlyphName, out u)) unicodeOrCharCode = u;
                        }
                        else
                        {
                            // TODO (pdf.js): the encoding needs to be updated with mac os table.
                            unicodeOrCharCode = Array.IndexOf(Encodings.MacRomanEncoding, standardGlyphName);
                        }

                        if (unicodeOrCharCode == int.MinValue)
                        {
                            // Not a valid glyph name, fallback to using the /ToUnicode map when no post-table exists
                            // (fixes issue13316_reduced.pdf).
                            if (properties.GlyphNames == null && properties.HasIncludedToUnicodeMap && !(ToUnicode is IdentityToUnicodeMap))
                            {
                                var unicode = ToUnicode.Get(charCode) as string;
                                if (!string.IsNullOrEmpty(unicode)) unicodeOrCharCode = FontHelpers.CodePointAt(unicode, 0);
                            }
                            if (unicodeOrCharCode == int.MinValue) continue; // No valid glyph mapping found.
                        }

                        int mappedGlyphId;
                        if (byCharCode.TryGetValue(unicodeOrCharCode, out mappedGlyphId)) charCodeToGlyphId[charCode] = mappedGlyphId;
                    }
                }
                else if (cmapPlatformId == 0)
                {
                    // Default Unicode semantics, use the charcodes as is.
                    foreach (TtMapping m in cmapMappings) charCodeToGlyphId[m.CharCode] = m.GlyphId;
                    // Always prefer the BaseEncoding/Differences entries, when they exist (fixes issue13433.pdf).
                    forcePostTable = true;
                }
                else if (cmapPlatformId == 3 && cmapEncodingId == 0)
                {
                    // When a (3, 0) cmap table is present, it is used instead but the spec has special rules for char
                    // codes in the range of 0xF000 to 0xF0FF and it says the (3, 0) table should map the values from the
                    // (1, 0) table by prepending 0xF0 to the char codes. To reverse this, the upper bits of the char code
                    // are cleared, but only for the special range since some PDFs have char codes outside of this range.
                    foreach (TtMapping m in cmapMappings)
                    {
                        int charCode = m.CharCode;
                        if (charCode >= 0xf000 && charCode <= 0xf0ff) charCode &= 0xff;
                        charCodeToGlyphId[charCode] = m.GlyphId;
                    }
                }
                else
                {
                    // When there is only a (1, 0) cmap table, the char code is a single byte and it is used directly.
                    foreach (TtMapping m in cmapMappings) charCodeToGlyphId[m.CharCode] = m.GlyphId;
                }

                // Last, try to map any missing charcodes using the post table.
                if (properties.GlyphNames != null && (baseEncoding.Length > 0 || Differences.Count > 0))
                {
                    for (int i = 0; i < 256; ++i)
                    {
                        if (!forcePostTable && charCodeToGlyphId.ContainsKey(i)) continue;
                        string glyphName = FontHelpers.DifferenceOrEncoding(Differences, baseEncoding, i);
                        if (string.IsNullOrEmpty(glyphName)) continue;
                        int glyphId = Array.IndexOf(properties.GlyphNames, glyphName);
                        if (glyphId > 0 && hasGlyph(glyphId)) charCodeToGlyphId[i] = glyphId;
                    }
                }

                // The char code 0 isn't associated with any glyph name in the standard encodings, hence it can only refer
                // to glyph 0 (i.e. the ".notdef" glyph). Some embedded fonts use a non-empty glyph 0 (e.g. a checkbox in a
                // symbol font) and the page content draws it with the char code 0, so map it explicitly when it would
                // otherwise be left unmapped, but only when the glyph is non-empty (issue 17333).
                if (!charCodeToGlyphId.ContainsKey(0) && hasGlyph(0)) charCodeToGlyphId[0] = 0;
            }

            if (charCodeToGlyphId.Count == 0)
            {
                // defines at least one glyph
                charCodeToGlyphId[0] = 0;
            }

            // Typically glyph 0 is duplicated by pdf.js and the mapping updated. The original program is kept here, so a
            // TrueType glyph 0 stays 0; the glyph a CFF glyph 0 was duplicated to is used.
            int glyphZeroId = isTrueType ? 0 : cffGlyphZeroId;
            SetMapping(AdjustMapping(charCodeToGlyphId, hasGlyph, glyphZeroId));

            // Use the original name table as a prototype when rebuilding it.
            TtTable nameTable = GetTable(tables, "name");
            if (nameTable != null)
            {
                List<TtNameRecord> nameRecords;
                Dictionary<int, string>[] names = TrueTypeTables.ReadNameTable(font, nameTable, out nameRecords);
                string psName;
                PsName = names[0].TryGetValue(6, out psName) && !string.IsNullOrEmpty(psName) ? psName : null;
                if (!properties.Composite)
                {
                    // For TrueType fonts that do not include `ToUnicode` or `Encoding` data, attempt to use the name-table
                    // to improve text selection.
                    AdjustTrueTypeToUnicode(properties, IsSymbolicFont, nameRecords);
                }
            }

            Data = fileBytes;
            if (isTrueType)
            {
                DataFormat = FontDataFormat.TrueType;
                byte[] glyfData = glyf.Data, locaData = loca.Data;
                bool isLong = locaIsLong;
                double[] fontMatrix = properties.FontMatrix;
                _rendererFactory = () =>
                {
                    double[] matrix = unitsPerEm == 0 ? fontMatrix : new[] { 1.0 / unitsPerEm, 0, 0, 1.0 / unitsPerEm, 0, 0 };
                    return new TrueTypeCompiled(FontRendererFactory.ParseGlyfTable(glyfData, locaData, isLong), null, matrix);
                };
            }
            else
            {
                DataFormat = FontDataFormat.OpenTypeCff;
                byte[] cff = cffBytes;
                bool validate = !cffCompiled;
                double[] fontMatrix = properties.FontMatrix;
                _rendererFactory = () =>
                {
                    CffFontInfo info = FontRendererFactory.ParseCff(cff, 0, cff.Length, FontsUtils.SeacAnalysisEnabled, validate);
                    return new Type2Compiled(info, null, fontMatrix);
                };
            }
        }
    }
}
