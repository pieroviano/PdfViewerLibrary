// Ported from pdf.js src/core/fonts.js (Glyph, Font, ErrorFont) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What is kept: the properties of the Font, the glyph mapping decisions (which glyph of the embedded font program a
// char code draws, via adjustMapping's private-use "fontChar" codes, kept as Font.FontCharToGlyphId), the standard
// font fallback logic for fonts without a font file, the width/vertical metric/unicode of every glyph, charsToGlyphs,
// encodeString.
//
// What is left out (browser only): the re-encoding of the font program into a sanitized OpenType file for the DOM
// (table rewriting, adjustMapping's cmap/OS/2/post/name table creation, TrueType hint program checks), the system font
// substitution (systemFontInfo, Hellbox generated fonts, cssFontInfo), exportData/compileFontInfo (worker transfer),
// the glyph shape lookup of isUnicodeVisual for fonts with an included ToUnicode map and normalizedUnicode/category.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>The accent of a seac glyph: drawn with the glyph at <see cref="Offset"/>.</summary>
    public sealed class GlyphAccent
    {
        /// <summary>The private-use font char of the accent glyph.</summary>
        public string FontChar { get; set; }

        /// <summary>The glyph id of the accent in the font program, -1 when unknown.</summary>
        public int GlyphId { get; set; }

        /// <summary>[x, y].</summary>
        public double[] Offset { get; set; }
    }

    /// <summary>pdf.js Glyph: how a char code is drawn and measured.</summary>
    public sealed class Glyph
    {
        public int OriginalCharCode { get; set; }

        /// <summary>The font char (private-use code point for an embedded font, the char code or Unicode otherwise).</summary>
        public string FontChar { get; set; }

        /// <summary>The glyph id in <see cref="Font.Data"/>'s program that this char code draws; -1 when none.</summary>
        public int GlyphId { get; set; }

        public string Unicode { get; set; }
        public GlyphAccent Accent { get; set; }

        /// <summary>The advance in glyph space units (1/1000 text space unit, except Type 3).</summary>
        public double Width { get; set; }

        /// <summary>[w1y, vx, vy] of a vertical font; null otherwise.</summary>
        public double[] VMetric { get; set; }

        /// <summary>The glyph name (Type 3: the char proc key) or the char code, for a Type 3 font.</summary>
        public object OperatorListId { get; set; }

        public bool IsSpace { get; set; }
        public bool IsInFont { get; set; }
        public bool IsRotated { get; set; }

        /// <summary>Whether a mirrored <see cref="Unicode"/> is the character of the glyph shape (pdf.js isUnicodeVisual).</summary>
        public bool IsUnicodeVisual { get; set; }
    }

    /// <summary>pdf.js getMissingFileGlyphs entry.</summary>
    public sealed class MissingFileGlyph
    {
        public int CodePoint { get; set; }
        public double Width { get; set; }
        public List<int> CharCodes { get; set; }
    }

    /// <summary>What <see cref="FontLoader"/> returns for a font: a <see cref="Font"/> or an <see cref="ErrorFont"/>.</summary>
    public interface IPdfFont
    {
        string LoadedName { get; }
        bool MissingFile { get; }
        bool IsType3Font { get; }
        List<Glyph> CharsToGlyphs(string chars);
        List<string> EncodeString(string str);
    }

    /// <summary>pdf.js ErrorFont: stands in for a font that could not be loaded.</summary>
    public sealed class ErrorFont : IPdfFont
    {
        public ErrorFont(string error)
        {
            Error = error;
            LoadedName = "g_font_error";
            MissingFile = true;
        }

        public string Error { get; private set; }
        public string LoadedName { get; private set; }
        public bool MissingFile { get; private set; }
        public bool IsType3Font { get { return false; } }

        public List<Glyph> CharsToGlyphs(string chars) { return new List<Glyph>(); }

        public List<string> EncodeString(string chars) { return new List<string> { chars }; }
    }

    /// <summary>The format of <see cref="Font.Data"/>.</summary>
    public enum FontDataFormat
    {
        /// <summary>No font program (non-embedded, Type 3 or a program that failed to load).</summary>
        None,

        /// <summary>The original TrueType (or TrueType Collection) file, glyph outlines in the glyf table.</summary>
        TrueType,

        /// <summary>The original OpenType file with a CFF table (the CFF is parsed from the table).</summary>
        OpenTypeCff,

        /// <summary>A bare CFF (a Type1C/CIDFontType0C file, or a Type 1 font converted to CFF).</summary>
        Cff,
    }

    public sealed partial class Font : IPdfFont
    {
        private const int SupplementaryPrivateUseAreaB = 0x100000;

        // Unicode Private Use Areas.
        private static readonly int[][] PrivateUseAreas = { new[] { 0xe000, 0xf8ff }, new[] { SupplementaryPrivateUseAreaB, 0x10fffd } };

        // PDF Glyph Space Units are one Thousandth of a TextSpace Unit except for Type 3 fonts.
        private const int PdfGlyphSpaceUnits = 1000;

        private static readonly Regex InvalidFontName = new Regex(@"^InvalidPDFjsFont_(.*)_\d+$", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, List<Glyph>> _charsCache = new Dictionary<string, List<Glyph>>();
        private readonly Dictionary<int, Glyph> _glyphCache = new Dictionary<int, Glyph>();
        private readonly bool _hasIncludedToUnicodeMap;
        private bool _withoutFile;
        private double? _spaceWidth;

        public Font(string name, BaseStream file, FontProperties properties)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (properties == null) throw new ArgumentNullException("properties");
            Name = name;
            LoadedName = properties.LoadedName;
            IsType3Font = properties.IsType3Font;
            MissingFile = false;
            ToFontChar = new Dictionary<int, object>();

            bool isSerifFont = (properties.Flags & FontFlags.Serif) != 0;
            // Fallback to checking the font name, in order to improve text-selection, since the /Flags-entry is often
            // wrong (fixes issue13845.pdf).
            if (!isSerifFont && !properties.IsSimulatedFlags)
            {
                Dictionary<string, string> stdFontMap = StandardFonts.GetStdFontMap(), nonStdFontMap = StandardFonts.GetNonStdFontMap();
                HashSet<string> serifFonts = StandardFonts.GetSerifFonts();
                foreach (string namePart in name.Split('+'))
                {
                    string fontName = FontsUtils.NormalizeFontName(namePart);
                    string mapped;
                    if (stdFontMap.TryGetValue(fontName, out mapped) && mapped.Length > 0) fontName = mapped;
                    else if (nonStdFontMap.TryGetValue(fontName, out mapped) && mapped.Length > 0) fontName = mapped;
                    fontName = fontName.Split('-')[0];
                    if (serifFonts.Contains(fontName))
                    {
                        isSerifFont = true;
                        break;
                    }
                }
            }
            IsSerifFont = isSerifFont;

            IsSymbolicFont = (properties.Flags & FontFlags.Symbolic) != 0;
            IsMonospace = (properties.Flags & FontFlags.FixedPitch) != 0;

            string type = properties.Type, subtype = properties.Subtype;
            Type = type;
            Subtype = subtype;

            Match matches = InvalidFontName.Match(name);
            IsInvalidPDFjsFont = matches.Success;
            if (IsInvalidPDFjsFont) FallbackName = matches.Groups[1].Value;
            else if (IsMonospace) FallbackName = "monospace";
            else if (IsSerifFont) FallbackName = "serif";
            else FallbackName = "sans-serif";

            Differences = properties.Differences ?? new Dictionary<int, string>();
            Widths = properties.Widths ?? new Dictionary<int, double>();
            DefaultWidth = properties.DefaultWidth;
            Composite = properties.Composite;
            CMap = properties.CMap;
            CidToGidMap = properties.CidToGidMap;
            CapHeight = properties.CapHeight / PdfGlyphSpaceUnits;
            Ascent = properties.Ascent / PdfGlyphSpaceUnits;
            Descent = properties.Descent / PdfGlyphSpaceUnits;
            LineHeight = Ascent - Descent;
            FontMatrix = properties.FontMatrix;
            BBox = properties.Bbox;
            DefaultEncoding = properties.DefaultEncoding ?? new string[0];
            BaseEncodingName = properties.BaseEncodingName;
            ToUnicode = properties.ToUnicode;
            _hasIncludedToUnicodeMap = properties.HasIncludedToUnicodeMap;
            Vertical = properties.Vertical;

            if (properties.Type == "Type3")
            {
                for (int charCode = 0; charCode < 256; charCode++)
                {
                    // The glyph name; "" and missing names stay as they are in pdf.js ("||" falls through to undefined).
                    string glyphName = FontHelpers.DifferenceOrEncoding(Differences, DefaultEncoding, charCode);
                    if (glyphName != null) ToFontChar[charCode] = glyphName;
                    else ToFontChar[charCode] = FontHelpers.EncodingName(DefaultEncoding, charCode) ?? "";
                }
                return;
            }

            CidEncoding = properties.CidEncoding ?? "";
            if (Vertical)
            {
                VMetrics = properties.Vmetrics;
                DefaultVMetrics = properties.DefaultVMetrics;
            }

            if (file == null || file.IsEmpty)
            {
                if (file != null)
                {
                    // Some bad PDF generators will include empty font files, attempting to recover by assuming that no
                    // file exists.
                    PdfLog.Warn("Font file is empty in \"" + name + "\" (" + LoadedName + ")");
                }
                FallbackToSystemFont(properties);
                return;
            }

            // Parse the font file to determine the correct type/subtype, rather than relying on the (often incorrect)
            // data in the font dictionary; (see e.g. issue6782.pdf, issue7598.pdf, and issue9949.pdf).
            file.Reset();
            string fileType, fileSubtype;
            GetFontFileType(file, properties, out fileType, out fileSubtype);
            type = fileType;
            subtype = fileSubtype;

            if (type != Type || subtype != Subtype)
            {
                PdfLog.Information("Inconsistent font file Type/SubType, expected: " + Type + "/" + Subtype + " but found: " + type + "/" + subtype + ".");
            }

            try
            {
                switch (type)
                {
                    case "MMType1":
                    case "Type1":
                    case "CIDFontType0":
                        {
                            if (type == "MMType1") PdfLog.Information("MMType1 font (" + name + "), falling back to Type1.");
                            if (subtype == "Type1C" || subtype == "CIDFontType0C")
                            {
                                ConvertCff(name, new CffProgram(new CFFFont(file, properties)), properties);
                            }
                            else
                            {
                                // Keep the original program for the FreeType PostScript hinter (the converted CFF has lost hints).
                                int type1Pos = file.Pos;
                                byte[] rawType1 = properties.Composite ? null : file.GetBytes();
                                file.Pos = type1Pos;
                                var cffProgram = new CffProgram(new Type1Font(name, file, properties));
                                ConvertCff(name, cffProgram, properties);
                                if (rawType1 != null && rawType1.Length > 0)
                                {
                                    Type1Raw = rawType1;
                                    Type1GlyphNames = cffProgram.GetCharset();
                                }
                            }
                            AdjustWidths(properties);
                            break;
                        }
                    case "OpenType":
                    case "TrueType":
                    case "CIDFontType2":
                        CheckAndRepair(name, file, properties);
                        AdjustWidths(properties);
                        if (IsOpenType) type = "OpenType";
                        break;
                    default:
                        throw new FormatError("Font " + type + " is not supported");
                }
            }
            catch (Exception e)
            {
                PdfLog.Warn(e.Message);
                ResetEmbeddedState();
                FallbackToSystemFont(properties);
                return;
            }

            AmendFallbackToUnicode(properties);

            // Transfer some properties again that could change during font conversion.
            Type = type;
            Subtype = subtype;
            FontMatrix = properties.FontMatrix;
            Widths = properties.Widths;
            DefaultWidth = properties.DefaultWidth;
            ToUnicode = properties.ToUnicode;
            SeacMap = properties.SeacMap;
        }

        #region Properties

        public string Name { get; private set; }
        public string PsName { get; private set; }
        public string LoadedName { get; private set; }
        public bool IsType3Font { get; private set; }

        /// <summary>No usable font program: the font is drawn with a substitute (or not at all).</summary>
        public bool MissingFile { get; private set; }

        public bool IsSerifFont { get; private set; }
        public bool IsSymbolicFont { get; private set; }
        public bool IsMonospace { get; private set; }
        public string Type { get; private set; }
        public string Subtype { get; private set; }
        public bool IsInvalidPDFjsFont { get; private set; }
        public string FallbackName { get; private set; }
        public Dictionary<int, string> Differences { get; private set; }

        /// <summary>Code (or CID) to advance width.</summary>
        public Dictionary<int, double> Widths { get; private set; }
        public double DefaultWidth { get; private set; }
        public bool Composite { get; private set; }
        public CMap CMap { get; private set; }
        public Dictionary<int, int> CidToGidMap { get; private set; }
        public double CapHeight { get; private set; }
        public double Ascent { get; private set; }
        public double Descent { get; private set; }
        public double LineGap { get; private set; }
        public double LineHeight { get; private set; }
        public double[] FontMatrix { get; private set; }
        public double[] BBox { get; private set; }
        public string[] DefaultEncoding { get; private set; }
        public string BaseEncodingName { get; private set; }
        public IToUnicodeMap ToUnicode { get; private set; }
        public bool Vertical { get; private set; }
        public string CidEncoding { get; private set; }
        public Dictionary<int, double[]> VMetrics { get; private set; }
        public double[] DefaultVMetrics { get; private set; }

        /// <summary>The standard 14 font a non-embedded font maps to, else null.</summary>
        public string StandardFontName { get; private set; }

        public bool Bold { get; private set; }
        public bool Italic { get; private set; }
        public bool Black { get; private set; }
        public bool Remeasure { get; private set; }
        public bool IsOpenType { get; private set; }

        /// <summary>
        /// Char code to font char: the private-use code point (an <c>int</c>) that stands for the glyph in an embedded font
        /// (see <see cref="FontCharToGlyphId"/>), the Unicode of a non-embedded font, or a glyph name (<c>string</c>)
        /// for a Type 3 font.
        /// </summary>
        public Dictionary<int, object> ToFontChar { get; private set; }

        /// <summary>The font char (private-use code) to the glyph id in <see cref="Data"/> (pdf.js: the rewritten font's cmap).</summary>
        public Dictionary<int, int> FontCharToGlyphId { get; private set; }

        public Dictionary<int, SeacEntry> SeacMap { get; private set; }

        #endregion

        /// <summary>pdf.js widths of simple fonts with a FontMatrix other than 0.001 are scaled to 1/1000 units.</summary>
        private static void AdjustWidths(FontProperties properties)
        {
            if (properties.FontMatrix == null || properties.FontMatrix[0] == 0.001) return;
            // adjusting width to fontMatrix scale
            double scale = 0.001 / properties.FontMatrix[0];
            var keys = new List<int>(properties.Widths.Keys);
            foreach (int k in keys) properties.Widths[k] *= scale;
            properties.DefaultWidth *= scale;
        }

        private static void GetFontFileType(BaseStream file, FontProperties properties, out string fileType, out string fileSubtype)
        {
            bool composite = properties.Composite;
            string type = properties.Type;
            fileSubtype = null;
            if (TrueTypeTables.IsTrueTypeFile(file) || TrueTypeTables.IsTrueTypeCollectionFile(file))
            {
                fileType = composite ? "CIDFontType2" : "TrueType";
            }
            else if (TrueTypeTables.IsOpenTypeFile(file))
            {
                fileType = composite ? "CIDFontType2" : "OpenType";
            }
            else if (TrueTypeTables.IsType1File(file))
            {
                fileType = composite ? "CIDFontType0" : type == "MMType1" ? "MMType1" : "Type1";
            }
            else if (TrueTypeTables.IsCffFile(file))
            {
                if (composite)
                {
                    fileType = "CIDFontType0";
                    fileSubtype = "CIDFontType0C";
                }
                else
                {
                    fileType = type == "MMType1" ? "MMType1" : "Type1";
                    fileSubtype = "Type1C";
                }
            }
            else
            {
                PdfLog.Warn("getFontFileType: Unable to detect correct font file Type/Subtype.");
                fileType = type;
                fileSubtype = properties.Subtype;
            }
        }

        private static void ApplyStandardFontGlyphMap(Dictionary<int, object> map, Dictionary<int, int> glyphMap)
        {
            foreach (KeyValuePair<int, int> kv in glyphMap) map[kv.Key] = kv.Value;
        }

        // The glyphs of the (Windows) Symbol font are ordered by char code, hence build an encoding indexed by glyph id;
        // note that the char codes 0x7F-0xA0 are unused and that the glyph ids 0-2 are `.notdef`/`.null`/`nonmarkingreturn`.
        private static readonly Lazy<string[]> SymbolGlyphIdEncoding = new Lazy<string[]>(() =>
        {
            var t = new List<string> { null, null, null };
            foreach (int[] range in new[] { new[] { 0x20, 0x7e }, new[] { 0xa1, 0xfe } })
            {
                for (int charCode = range[0]; charCode <= range[1]; charCode++) t.Add(Encodings.SymbolSetEncoding[charCode]);
            }
            return t.ToArray();
        });

        private static Dictionary<int, object> BuildToFontChar(string[] encoding, Dictionary<string, int> glyphsUnicodeMap, Dictionary<int, string> differences)
        {
            var toFontChar = new Dictionary<int, object>();
            for (int i = 0, ii = encoding.Length; i < ii; i++)
            {
                int unicode = Unicode.GetUnicodeForGlyph(encoding[i], glyphsUnicodeMap);
                if (unicode != -1) toFontChar[i] = unicode;
            }
            foreach (KeyValuePair<int, string> kv in differences)
            {
                int unicode = Unicode.GetUnicodeForGlyph(kv.Value, glyphsUnicodeMap);
                if (unicode != -1) toFontChar[kv.Key] = unicode;
            }
            return toFontChar;
        }

        /// <summary>pdf.js amendFallbackToUnicode. Only called at the end of font parsing.</summary>
        private static void AmendFallbackToUnicode(FontProperties properties)
        {
            if (properties.FallbackToUnicode == null || properties.ToUnicode is IdentityToUnicodeMap) return;
            var toUnicode = new CharCodeMap();
            IToUnicodeMap existing = properties.ToUnicode;
            properties.FallbackToUnicode.ForEach((charCode, entry) =>
            {
                if (existing.Has((int)charCode)) return; // Preserve existing mappings.
                toUnicode.Set(charCode, entry);
            });
            existing.Amend(toUnicode);
        }

        private void FallbackToSystemFont(FontProperties properties)
        {
            MissingFile = _withoutFile = true;
            // The file data is not specified. Trying to fix the font name to be used with the canvas.font.
            string name = Name, type = Type;
            string fontName = FontsUtils.NormalizeFontName(name);
            Dictionary<string, string> stdFontMap = StandardFonts.GetStdFontMap(), nonStdFontMap = StandardFonts.GetNonStdFontMap();
            bool isStandardFont = Truthy(Lookup(stdFontMap, fontName));
            string nonStd = Lookup(nonStdFontMap, fontName);
            bool isMappedToStandardFont = Truthy(nonStd) && Truthy(Lookup(stdFontMap, nonStd));

            fontName = Or(Lookup(stdFontMap, fontName), Or(nonStd, fontName));
            if (isStandardFont || isMappedToStandardFont) StandardFontName = Lookup(stdFontMap, fontName);

            FontBasicMetrics metrics;
            if (FontMetrics.GetFontBasicMetrics().TryGetValue(fontName, out metrics))
            {
                if (double.IsNaN(Ascent)) Ascent = metrics.Ascent / PdfGlyphSpaceUnits;
                if (double.IsNaN(Descent)) Descent = metrics.Descent / PdfGlyphSpaceUnits;
                if (double.IsNaN(CapHeight)) CapHeight = metrics.CapHeight / PdfGlyphSpaceUnits;
            }

            Bold = Regex.IsMatch(fontName, "bold", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            Italic = Regex.IsMatch(fontName, "oblique|italic", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            // Use 'name' instead of 'fontName' here because the original name ArialBlack for example will be replaced by Helvetica.
            Black = name.Contains("Black");

            // Use 'name' instead of 'fontName' here because the original name ArialNarrow for example will be replaced by Helvetica.
            bool isNarrow = name.Contains("Narrow");

            // if at least one width is present, remeasure all chars when exists
            Remeasure = (!isStandardFont || isNarrow) && Widths.Count > 0;
            if ((isStandardFont || isMappedToStandardFont) && type == "CIDFontType2" && CidEncoding.StartsWith("Identity-", StringComparison.Ordinal))
            {
                Dictionary<int, int> cidToGidMap = properties.CidToGidMap;
                // Standard fonts might be embedded as CID font without glyph mapping. Building one based on GlyphMapForStandardFonts.
                var map = new Dictionary<int, object>();
                if (Regex.IsMatch(name, "Trebuchet", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    // TrebuchetMS doesn't share the glyph ordering of the standard fonts, hence using the latter would
                    // map e.g. "s caron" to "z caron" (issue 21713).
                    ApplyStandardFontGlyphMap(map, StandardFonts.GetGlyphMapForMacOrderedFonts());
                    ApplyStandardFontGlyphMap(map, StandardFonts.GetSupplementalGlyphMapForTrebuchetMS());
                }
                else
                {
                    ApplyStandardFontGlyphMap(map, StandardFonts.GetGlyphMapForStandardFonts());

                    if (Regex.IsMatch(name, "Arial-?Black", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        ApplyStandardFontGlyphMap(map, StandardFonts.GetSupplementalGlyphMapForArialBlack());
                    }
                    else if (Regex.IsMatch(name, "Calibri", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        ApplyStandardFontGlyphMap(map, StandardFonts.GetSupplementalGlyphMapForCalibri());
                    }
                }

                // Always update the glyph mapping with the `cidToGidMap` when it exists (fixes issue12418_reduced.pdf).
                if (cidToGidMap != null)
                {
                    foreach (int charCode in new List<int>(map.Keys))
                    {
                        int mapped;
                        if (cidToGidMap.TryGetValue((int)map[charCode], out mapped)) map[charCode] = mapped;
                    }
                    // Fall back to the included identity /ToUnicode-map for an incomplete /CIDToGIDMap (issue11915.pdf).
                    //
                    // Removing an entry makes `_charToGlyph` fall back to its char code. For non-embedded fonts,
                    // `isInFont` does not prevent rendering.
                    if (cidToGidMap.Count != ToUnicode.Size && properties.HasIncludedToUnicodeMap && ToUnicode is IdentityToUnicodeMap)
                    {
                        // Like pdf.js, this tests the (possibly already remapped) value of the entry.
                        // Rebuilt instead of removing in place, so the insertion order stays like a JS Map.
                        var kept = new Dictionary<int, object>();
                        foreach (KeyValuePair<int, object> kv in map)
                        {
                            if (!cidToGidMap.ContainsKey((int)kv.Value) && ToUnicode.Has(kv.Key)) continue;
                            kept[kv.Key] = kv.Value;
                        }
                        map = kept;
                    }
                }

                if (!(ToUnicode is IdentityToUnicodeMap))
                {
                    ToUnicode.ForEach((charCode, unicodeCharCode) => { map[charCode] = unicodeCharCode; });
                }
                ToFontChar = map;
                var toUnicode = new CharCodeMap();
                foreach (KeyValuePair<int, object> kv in map) toUnicode.Set((uint)kv.Key, kv.Value);
                ToUnicode = new ToUnicodeMap(toUnicode);
            }
            else if (Regex.IsMatch(fontName, "Symbol", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                // The non-embedded SymbolMT font in issue 21523 uses Identity encoding and an Identity CIDToGIDMap,
                // hence its CIDs are glyph ids.
                bool isCidKeyed = Composite && CidEncoding.StartsWith("Identity-", StringComparison.Ordinal);
                ToFontChar = BuildToFontChar(isCidKeyed ? SymbolGlyphIdEncoding.Value : Encodings.SymbolSetEncoding, GlyphList.GetGlyphsUnicode(), Differences);
            }
            else if (Regex.IsMatch(fontName, "Dingbats", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                ToFontChar = BuildToFontChar(Encodings.ZapfDingbatsEncoding, GlyphList.GetDingbatsGlyphsUnicode(), Differences);
            }
            else if (isStandardFont || isMappedToStandardFont)
            {
                Dictionary<int, object> map = BuildToFontChar(DefaultEncoding, GlyphList.GetGlyphsUnicode(), Differences);

                if (type == "CIDFontType2" && !CidEncoding.StartsWith("Identity-", StringComparison.Ordinal) && !(ToUnicode is IdentityToUnicodeMap))
                {
                    ToUnicode.ForEach((charCode, unicodeCharCode) => { map[charCode] = unicodeCharCode; });
                }
                ToFontChar = map;
            }
            else
            {
                Dictionary<string, int> glyphsUnicodeMap = GlyphList.GetGlyphsUnicode();
                var map = new Dictionary<int, object>();
                ToUnicode.ForEach((charCode, unicodeCharCode) =>
                {
                    if (!Composite)
                    {
                        string glyphName = FontHelpers.DifferenceOrEncoding(Differences, DefaultEncoding, charCode);
                        int unicode = Unicode.GetUnicodeForGlyph(glyphName, glyphsUnicodeMap);
                        if (unicode != -1) unicodeCharCode = unicode;
                    }
                    map[charCode] = unicodeCharCode;
                });

                // Attempt to improve the glyph mapping for (some) composite fonts that appear to lack meaningful ToUnicode data.
                if (Composite && ToUnicode is IdentityToUnicodeMap)
                {
                    if (Regex.IsMatch(name, "Tahoma|Verdana", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    {
                        // Fixes issue15719.pdf and issue11242_reduced.pdf.
                        ApplyStandardFontGlyphMap(map, StandardFonts.GetGlyphMapForStandardFonts());
                    }
                }
                ToFontChar = map;
            }

            AmendFallbackToUnicode(properties);
            LoadedName = fontName.Split('-')[0];
        }

        private static string Lookup(Dictionary<string, string> map, string key)
        {
            string v;
            return key != null && map.TryGetValue(key, out v) ? v : null;
        }

        private static bool Truthy(string s) { return !string.IsNullOrEmpty(s); }

        private static string Or(string a, string b) { return Truthy(a) ? a : b; }

        /// <summary>
        /// pdf.js getMissingFileGlyphs: the distinct glyphs of a font without a font file.
        /// </summary>
        /// <param name="distinctWidths">Keep widths, or mark conflicts as NaN.</param>
        public List<MissingFileGlyph> GetMissingFileGlyphs(bool distinctWidths)
        {
            var charCodes = new List<int>();
            var seen = new HashSet<int>();
            Action<int> add = c => { if (seen.Add(c)) charCodes.Add(c); };
            foreach (int k in ToFontChar.Keys) add(k);
            bool isIdentity = Composite && CidEncoding.StartsWith("Identity-", StringComparison.Ordinal);
            if (!Composite || isIdentity)
            {
                var keys = new List<int>(Widths.Keys);
                keys.Sort();
                foreach (int k in keys) add(k);
            }
            if (isIdentity)
            {
                Dictionary<string, int> glyphsUnicode = GlyphList.GetGlyphsUnicode();
                foreach (string[] encoding in new[] { Encodings.StandardEncoding, Encodings.WinAnsiEncoding, Encodings.MacRomanEncoding })
                {
                    foreach (string glyphName in encoding)
                    {
                        int codePoint;
                        if (glyphsUnicode.TryGetValue(glyphName, out codePoint)) add(codePoint); // Added last, after the font's own char codes.
                    }
                }
            }
            var glyphs = new List<MissingFileGlyph>();
            var byKey = new Dictionary<string, MissingFileGlyph>();
            foreach (int charCode in charCodes)
            {
                Glyph g = CharToGlyph(charCode, false);
                if (string.IsNullOrEmpty(g.FontChar)) continue;
                int codePoint = FontHelpers.CodePointAt(g.FontChar, 0);
                string key = distinctWidths ? codePoint.ToString(CultureInfo.InvariantCulture) + "_" + g.Width.ToString("R", CultureInfo.InvariantCulture) : codePoint.ToString(CultureInfo.InvariantCulture);
                MissingFileGlyph glyph;
                if (!byKey.TryGetValue(key, out glyph))
                {
                    glyph = new MissingFileGlyph { CodePoint = codePoint, Width = g.Width, CharCodes = new List<int>() };
                    byKey[key] = glyph;
                    glyphs.Add(glyph);
                }
                else if (!distinctWidths && !glyph.Width.Equals(g.Width))
                {
                    glyph.Width = double.NaN;
                }
                glyph.CharCodes.Add(charCode);
            }
            return glyphs;
        }

        /// <summary>The width of the space glyph (pdf.js spaceWidth).</summary>
        public double SpaceWidth
        {
            get
            {
                if (_spaceWidth.HasValue) return _spaceWidth.Value;
                double width = double.NaN; // NaN: undefined
                foreach (string glyphName in new[] { "space", "minus", "one", "i", "I" })
                {
                    int unicode = GlyphList.GetGlyphsUnicode()[glyphName];
                    object cid = LookupCid(unicode);
                    width = WidthOf(cid ?? unicode);
                    int charCode = -1;
                    if (cid == null)
                    {
                        if (glyphName == "space" && ToUnicode is ToUnicodeMap)
                        {
                            // Check the conventional code before scanning the map in reverse.
                            object mapped = ToUnicode.Get(unicode);
                            bool mappedIsSpace = mapped is string && (string)mapped == " ";
                            bool mappedIsUnicode = mapped is int && (int)mapped == unicode;
                            if (!Truthy(width) || (!mappedIsSpace && !mappedIsUnicode))
                            {
                                charCode = ToUnicode.CharCodeOf(" ");
                                if (charCode == -1) charCode = ToUnicode.CharCodeOf(unicode);
                            }
                        }
                        else
                        {
                            charCode = ToUnicode != null ? ToUnicode.CharCodeOf(unicode) : -1;
                        }
                    }
                    if (charCode >= 0)
                    {
                        double w = WidthOf(LookupCid(charCode) ?? charCode);
                        width = Truthy(w) ? w : width;
                    }
                    if (Truthy(width)) break;
                }
                _spaceWidth = Truthy(width) ? width : DefaultWidth;
                return _spaceWidth.Value;
            }
        }

        private static bool Truthy(double d) { return d != 0 && !double.IsNaN(d); }

        // widths[key]: NaN (undefined) when the key is not a number with an entry.
        private double WidthOf(object key)
        {
            double w;
            return key is int && Widths.TryGetValue((int)key, out w) ? w : double.NaN;
        }

        /// <summary>The CID of a char code through the CMap: an int, a string (unusable), or null when unmapped.</summary>
        private object LookupCid(int charCode)
        {
            if (CMap == null || charCode < 0) return null;
            object cid = CMap.Lookup((uint)charCode);
            var s = cid as string;
            if (s != null) return ConvertCidString(charCode, s);
            return cid;
        }

        private static object ConvertCidString(int charCode, string cid)
        {
            switch (cid.Length)
            {
                case 1: return (int)cid[0];
                case 2: return (cid[0] << 8) | cid[1];
            }
            PdfLog.Warn("Unsupported CID string (charCode " + charCode + "): \"" + cid + "\".");
            return cid;
        }

        /// <summary>pdf.js _charToGlyph.</summary>
        public Glyph CharToGlyph(int charcode, bool isSpace)
        {
            Glyph glyph;
            // All `Glyph`-properties, except `isSpace` in multi-byte strings, depend indirectly on the `charcode`.
            if (_glyphCache.TryGetValue(charcode, out glyph) && glyph.IsSpace == isSpace) return glyph;

            object widthCode = LookupCid(charcode) ?? charcode;
            double width = WidthOf(widthCode);
            if (double.IsNaN(width) && !(widthCode is int && Widths.ContainsKey((int)widthCode))) width = DefaultWidth;
            double[] vmetric = null;
            if (VMetrics != null && widthCode is int) VMetrics.TryGetValue((int)widthCode, out vmetric);
            if (vmetric == null && DefaultVMetrics != null)
            {
                // Without a W2 entry, vx is half the glyph width (PDF 32000-1, 9.7.4.3).
                vmetric = new[] { DefaultVMetrics[0], width * 0.5, DefaultVMetrics[2] };
            }

            object mappedUnicode = ToUnicode != null ? ToUnicode.Get(charcode) : null;
            string unicode;
            if (mappedUnicode is string && ((string)mappedUnicode).Length > 0) unicode = (string)mappedUnicode;
            else if (mappedUnicode is int && (int)mappedUnicode != 0) unicode = FontHelpers.FromCharCode((int)mappedUnicode);
            else unicode = FontHelpers.FromCharCode(charcode);
            if (unicode.Length > 1)
            {
                // Text extraction infers line breaks from the glyph positions.
                string collapsed = FontHelpers.CollapseLineBreaks(unicode);
                unicode = collapsed.Length > 0 ? collapsed : unicode;
            }
            if (unicode.Length == 1 && char.GetUnicodeCategory(unicode[0]) == UnicodeCategory.Control)
            {
                // Keep whitespace from a ToUnicode map (e.g. a tab). Give other controls distinct code points that can
                // represent drawn glyphs.
                bool isMappedWhitespace = _hasIncludedToUnicodeMap && ToUnicode is ToUnicodeMap && mappedUnicode is string
                    && ((string)mappedUnicode).Length == 1 && char.IsWhiteSpace(((string)mappedUnicode)[0]);
                if (!isMappedWhitespace) unicode = FontHelpers.FromCodePoint(SupplementaryPrivateUseAreaB + unicode[0]);
            }

            object tfc;
            bool isInFont = ToFontChar.TryGetValue(charcode, out tfc);
            // First try the toFontChar map, if it's not there then try falling back to the char code.
            object fontCharCode = IsFalsy(tfc) ? (object)charcode : tfc;
            if (_withoutFile)
            {
                string glyphName = FontHelpers.DifferenceOrEncoding(Differences, DefaultEncoding, charcode);
                if ((glyphName == ".notdef" || glyphName == "") && Type == "Type1")
                {
                    // .notdef glyphs should be invisible in non-embedded Type1 fonts, so replace them with spaces.
                    fontCharCode = 0x20;

                    if (glyphName == "")
                    {
                        // Ensure that other relevant glyph properties are also updated (fixes issue18059.pdf).
                        if (!Truthy(width)) width = SpaceWidth;
                        if (ToUnicode == null || !ToUnicode.Has(charcode)) unicode = " ";
                    }
                }
                if (fontCharCode is int) fontCharCode = Unicode.MapSpecialUnicodeValues((int)fontCharCode);
            }

            object operatorListId = null;
            if (IsType3Font)
            {
                // Font char code in this case is actually a glyph name.
                operatorListId = fontCharCode;
            }

            GlyphAccent accent = null;
            SeacEntry seac = null;
            if (SeacMap != null) SeacMap.TryGetValue(charcode, out seac);
            if (seac != null)
            {
                isInFont = true;
                fontCharCode = seac.BaseFontCharCode;
                accent = new GlyphAccent
                {
                    FontChar = FontHelpers.FromCodePoint(seac.AccentFontCharCode),
                    GlyphId = GlyphIdOf(seac.AccentFontCharCode),
                    Offset = seac.AccentOffset,
                };
            }

            string fontChar = "";
            int glyphId = -1;
            if (fontCharCode is int)
            {
                int code = (int)fontCharCode;
                if (code >= 0 && code <= 0x10ffff)
                {
                    fontChar = FontHelpers.FromCodePoint(code);
                    if (isInFont) glyphId = GlyphIdOf(code);
                }
                else
                {
                    PdfLog.Warn("charToGlyph - invalid fontCharCode: " + code);
                }
            }

            bool isRotated = false;
            if (_withoutFile && Vertical && fontChar.Length == 1 && HasVerticalVariant(charcode))
            {
                int charCode = fontChar[0];
                int vertical;
                if (FontsUtils.GetVerticalPresentationForm().TryGetValue(charCode, out vertical) && vertical != 0)
                {
                    fontChar = unicode = FontHelpers.FromCharCode(vertical);
                }
                else
                {
                    isRotated = FontsUtils.VerticalRotatedChars.Contains(charCode);
                }
            }

            glyph = new Glyph
            {
                OriginalCharCode = charcode,
                FontChar = fontChar,
                GlyphId = glyphId,
                Unicode = unicode,
                Accent = accent,
                Width = width,
                VMetric = vmetric,
                OperatorListId = operatorListId,
                IsSpace = isSpace,
                IsInFont = isInFont,
                IsRotated = isRotated,
                IsUnicodeVisual = ComputeIsUnicodeVisual(charcode),
            };
            _glyphCache[charcode] = glyph;
            return glyph;
        }

        // pdf.js #isUnicodeVisual. Left out: the glyph shapes of a font with an included ToUnicode map
        // (getMirroredGlyphShapes) and the encoding's Unicode; such a font is treated as having the logical character.
        private bool ComputeIsUnicodeVisual(int charcode)
        {
            string unicode = ToUnicode != null ? ToUnicode.Get(charcode) as string : null;
            if (string.IsNullOrEmpty(unicode) || !Evaluator.BidiTables.HasMirroredChar(unicode))
            {
                return false;
            }
            if (!_hasIncludedToUnicodeMap)
            {
                // The characters come from the glyph names or the CID ordering.
                return !(ToUnicode is IdentityToUnicodeMap);
            }
            return false;
        }

        private static bool IsFalsy(object o)
        {
            if (o == null) return true;
            if (o is int) return (int)o == 0;
            var s = o as string;
            return s != null && s.Length == 0;
        }

        private int GlyphIdOf(int fontChar)
        {
            int gid;
            return FontCharToGlyphId != null && FontCharToGlyphId.TryGetValue(fontChar, out gid) ? gid : -1;
        }

        private bool HasVerticalVariant(int charcode)
        {
            CMap cMap = CMap;
            if (cMap == null || !cMap.BuiltInCMap) return true;
            // Compare CIDs with the horizontal base, when present.
            CMap useCMap = cMap.UseCMap;
            while (useCMap != null && useCMap.Vertical) useCMap = useCMap.UseCMap;
            return useCMap == null || !Equals(cMap.Lookup((uint)charcode), useCMap.Lookup((uint)charcode));
        }

        /// <summary>pdf.js charsToGlyphs: the glyphs of a string shown with this font (multi-byte through the CMap).</summary>
        public List<Glyph> CharsToGlyphs(string chars)
        {
            // If we translated this string before, just grab it from the cache.
            List<Glyph> glyphs;
            if (_charsCache.TryGetValue(chars, out glyphs)) return glyphs;
            glyphs = new List<Glyph>();

            if (CMap != null)
            {
                // Composite fonts have multi-byte strings, convert the string from single-byte to multi-byte.
                int i = 0, ii = chars.Length;
                while (i < ii)
                {
                    uint charcode;
                    int length;
                    CMap.ReadCharCode(chars, i, out charcode, out length);
                    i += length;
                    // Space is char with code 0x20 and length 1 in multiple-byte codes.
                    glyphs.Add(CharToGlyph(unchecked((int)charcode), length == 1 && chars[i - 1] == 0x20));
                }
            }
            else
            {
                for (int i = 0, ii = chars.Length; i < ii; ++i)
                {
                    int charcode = chars[i];
                    glyphs.Add(CharToGlyph(charcode, charcode == 0x20));
                }
            }

            // Enter the translated string into the cache.
            _charsCache[chars] = glyphs;
            return glyphs;
        }

        /// <summary>Chars can have different sizes (depends on the encoding): the [start, end) positions of each char.</summary>
        public List<int[]> GetCharPositions(string chars)
        {
            var positions = new List<int[]>();
            if (CMap != null)
            {
                int i = 0;
                while (i < chars.Length)
                {
                    uint charcode;
                    int length;
                    CMap.ReadCharCode(chars, i, out charcode, out length);
                    positions.Add(new[] { i, i + length });
                    i += length;
                }
            }
            else
            {
                for (int i = 0, ii = chars.Length; i < ii; ++i) positions.Add(new[] { i, i + 1 });
            }
            return positions;
        }

        /// <summary>
        /// Encode a string using the font encoding. The result alternates an encoded string (at even positions, can be
        /// empty) with a non-encoded one (at odd positions).
        /// </summary>
        public List<string> EncodeString(string str)
        {
            return EncodeString(ToUnicode, CMap, str);
        }

        internal static List<string> EncodeString(IToUnicodeMap toUnicode, CMap cMap, string str)
        {
            var buffers = new List<string>();
            var currentBuf = new System.Text.StringBuilder();

            // buffers will contain: encoded, non-encoded, encoded, ... currentBuf is pushed in buffers each time there is
            // a change. So when buffers.length is odd then the last string is an encoded one and currentBuf contains
            // non-encoded chars.
            Func<bool> hasCurrentBufErrors = () => buffers.Count % 2 == 1;

            bool identity = toUnicode is IdentityToUnicodeMap;
            for (int i = 0, ii = str.Length; i < ii; i++)
            {
                int unicode = FontHelpers.CodePointAt(str, i);
                if (unicode > 0xffff)
                {
                    // unicode is represented by two uint16
                    i++;
                }
                if (toUnicode != null)
                {
                    int charCode = identity ? toUnicode.CharCodeOf(unicode) : toUnicode.CharCodeOf(FontHelpers.FromCodePoint(unicode));
                    if (charCode != -1)
                    {
                        if (hasCurrentBufErrors())
                        {
                            buffers.Add(currentBuf.ToString());
                            currentBuf.Length = 0;
                        }
                        int charCodeLength = cMap != null ? cMap.GetCharCodeLength((uint)charCode) : 1;
                        for (int j = charCodeLength - 1; j >= 0; j--)
                        {
                            currentBuf.Append((char)((charCode >> (8 * j)) & 0xff));
                        }
                        continue;
                    }
                }

                // unicode can't be encoded
                if (!hasCurrentBufErrors())
                {
                    buffers.Add(currentBuf.ToString());
                    currentBuf.Length = 0;
                }
                currentBuf.Append(FontHelpers.FromCodePoint(unicode));
            }

            buffers.Add(currentBuf.ToString());
            return buffers;
        }

        /// <summary>The glyphs created so far (pdf.js glyphCacheValues).</summary>
        public IEnumerable<Glyph> GlyphCacheValues { get { return _glyphCache.Values; } }
    }
}
