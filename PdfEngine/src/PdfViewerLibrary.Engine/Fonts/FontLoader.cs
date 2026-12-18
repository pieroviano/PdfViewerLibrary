// Ported from pdf.js src/core/evaluator.js (PartialEvaluator.loadFont, preEvaluateFont, translateFont,
// extractDataStructures, _simpleFontToUnicode, buildToUnicode, readToUnicode, readCidToGidMap, extractWidths,
// isSerifFont, getBaseFontMetrics, buildCharCodeToWidth, fallbackFontDict; TranslatedFont)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: promises/async (everything is synchronous), the system font substitution (useSystemFonts, Hellbox,
// systemFontInfo), XFA fonts (cssFontInfo), the worker messaging of TranslatedFont (send/fallback/buildFontPaths), the
// MurmurHash3 of the font alias hash (a plain string of the same inputs is used) and the execution of Type 3 CharProcs
// (TranslatedFont.loadType3Data): the CharProcs, Resources and FontMatrix are kept as data in Type3FontData.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>The options of the evaluator that matter for fonts.</summary>
    public sealed class FontLoaderOptions
    {
        public FontLoaderOptions() { IgnoreErrors = true; }

        /// <summary>pdf.js ignoreErrors: recover from bad font data instead of failing the font. Default true.</summary>
        public bool IgnoreErrors { get; set; }
    }

    /// <summary>The data of a Type 3 font that is needed to draw its glyphs (executing the CharProcs is a later task).</summary>
    public sealed class Type3FontData
    {
        /// <summary>The /CharProcs dictionary: glyph name to content stream.</summary>
        public Dict CharProcs { get; set; }

        /// <summary>The font's own /Resources, else the resources of the page the font was loaded from.</summary>
        public Dict Resources { get; set; }

        /// <summary>The /FontMatrix (default [0.001 0 0 0.001 0 0]).</summary>
        public double[] FontMatrix { get; set; }

        /// <summary>The /FontBBox, normalized ([0 0 0 0] when absent).</summary>
        public double[] FontBBox { get; set; }

        /// <summary>
        /// The operator list of each CharProc by glyph name, filled by the evaluator when the font is first used
        /// (pdf.js TranslatedFont.loadType3Data). Null until then.
        /// </summary>
        public Dictionary<string, Evaluator.OperatorList> CharProcOperatorList { get; set; }

        /// <summary>The union of the glyph bounding boxes of the d1 operators (pdf.js font.glyphBBox), or null.</summary>
        public double[] GlyphBBox { get; set; }

        /// <summary>True when <see cref="FontBBox"/> was derived from the glyphs (pdf.js font.isCharBBox).</summary>
        public bool IsCharBBox { get; set; }

        /// <summary>The object ids (images, patterns, fonts) the CharProcs depend on (pdf.js type3Dependencies).</summary>
        public HashSet<string> Dependencies { get; set; }
    }

    /// <summary>pdf.js TranslatedFont, without the worker messaging.</summary>
    public sealed class TranslatedFont
    {
        public string LoadedName { get; internal set; }
        public IPdfFont Font { get; internal set; }

        /// <summary>The font dictionary (null when the font could not be fetched).</summary>
        public Dict Dict { get; internal set; }

        /// <summary>Set for Type 3 fonts.</summary>
        public Type3FontData Type3Data { get; internal set; }
    }

    /// <summary>The result of <see cref="FontLoader.PreEvaluateFont"/>.</summary>
    public sealed class PreEvaluatedFont
    {
        public Dict Descriptor { get; internal set; }
        public Dict Dict { get; internal set; }
        public Dict BaseDict { get; internal set; }
        public bool Composite { get; internal set; }
        public string Type { get; internal set; }
        public int FirstChar { get; internal set; }
        public int LastChar { get; internal set; }

        /// <summary>The raw /ToUnicode entry (a stream, a name or null).</summary>
        public object ToUnicode { get; internal set; }

        /// <summary>Fonts with the same hash share a font ID; empty without a descriptor.</summary>
        public string Hash { get; internal set; }
    }

    /// <summary>
    /// Loads the fonts of a document: the font part of pdf.js' PartialEvaluator. Fonts are cached by their Ref.
    /// </summary>
    public sealed class FontLoader
    {
        private const int DefaultVerticalOriginY = 880;
        private const int DefaultVerticalAdvance = 1000;

        private static readonly double[] FontIdentityMatrix = { 0.001, 0, 0, 0.001, 0, 0 };

        private static readonly string[] ChineseFontNames =
        {
            "\u00CB\u00CE\u00CC\u00E5", // SimSun
            "\u00BA\u00DA\u00CC\u00E5", // SimHei
            "\u00BF\u00AC\u00CC\u00E5", // SimKai
            "\u00B7\u00C2\u00CB\u00CE", // SimFang
            "\u00BF\u00AC\u00CC\u00E5-GB2312", // SimKai
            "\u00B7\u00C2\u00CB\u00CE-GB2312", // SimFang
            "\u00C1\u00A5\u00CA\u00E9", // SimLi
            "\u00D0\u00C2\u00CB\u00CE", // SimSun
            "\u00B7\u00C2\u00CB\u00CE\u00CC\u00E5", // SimFang variant
            "\u00D0\u00A1\u00B1\u00EA\u00CB\u00CE", // XiaoBiaoSong
        };

        private sealed class FontAlias
        {
            public string FontId;
            public Ref AliasRef;
        }

        private static Dict _fallbackFontDict;

        private readonly IXRef _xref;
        private readonly Func<string, CMapData> _fetchBuiltInCMap;
        private readonly string _docId;
        private int _fontId;
        private readonly Dictionary<Dict, Dictionary<string, FontAlias>> _fontAliases = new Dictionary<Dict, Dictionary<string, FontAlias>>();
        private readonly Dictionary<Dict, TranslatedFont> _dictCache = new Dictionary<Dict, TranslatedFont>();

        /// <param name="xref">Resolves references; may be null when only direct objects are used.</param>
        /// <param name="options">Defaults to <see cref="FontLoaderOptions"/>.</param>
        /// <param name="fetchBuiltInCMap">Loads built-in CMaps; defaults to the bundled ones.</param>
        /// <param name="docId">The document part of the loaded names ("g_d0_f1").</param>
        public FontLoader(IXRef xref = null, FontLoaderOptions options = null, Func<string, CMapData> fetchBuiltInCMap = null, string docId = "g_d0")
        {
            _xref = xref;
            Options = options ?? new FontLoaderOptions();
            _fetchBuiltInCMap = fetchBuiltInCMap ?? BuiltInCMaps.Fetch;
            _docId = docId;
            FontCache = new RefMap<TranslatedFont>();
            ParsingType3Font = false;
        }

        public FontLoaderOptions Options { get; private set; }

        /// <summary>The loaded fonts by Ref.</summary>
        public RefMap<TranslatedFont> FontCache { get; private set; }

        /// <summary>The Type 3 fonts being loaded (a font may not use itself); set by the code that draws Type 3 glyphs.</summary>
        public RefSet Type3FontRefs { get; set; }

        public bool ParsingType3Font { get; set; }

        /// <summary>The font used when a font is not available (pdf.js PartialEvaluator.fallbackFontDict).</summary>
        public static Dict FallbackFontDict
        {
            get
            {
                if (_fallbackFontDict == null)
                {
                    var dict = new Dict();
                    dict.Set("BaseFont", Name.Get("Helvetica"));
                    dict.Set("Type", Name.Get("FallbackType"));
                    dict.Set("Subtype", Name.Get("FallbackType"));
                    dict.Set("Encoding", Name.Get("WinAnsiEncoding"));
                    _fallbackFontDict = dict;
                }
                return _fallbackFontDict;
            }
        }

        private object Fetch(object o)
        {
            return _xref != null ? _xref.FetchIfRef(o) : o;
        }

        private string NewFontId() { return "f" + (++_fontId).ToString(CultureInfo.InvariantCulture); }

        private static TranslatedFont ErrorFontResult(string fontName, Dict dict)
        {
            return new TranslatedFont
            {
                LoadedName = "g_font_error",
                Font = new ErrorFont("Font \"" + fontName + "\" is not available."),
                Dict = dict,
            };
        }

        /// <summary>
        /// pdf.js loadFont: loads a font by name from <paramref name="resources"/> (<paramref name="font"/> null), or the
        /// font given as a Ref or a Dict. Always returns a result; a font that cannot be loaded is an <see cref="ErrorFont"/>.
        /// </summary>
        public TranslatedFont LoadFont(string fontName, object font, Dict resources, Dict fallbackFontDict = null)
        {
            Ref fontRef = null;
            object inlineFont = null;
            if (font != null)
            {
                // Loading by ref.
                fontRef = font as Ref;
                if (fontRef == null) inlineFont = font;
            }
            else if (resources != null)
            {
                // Loading by name.
                var fontRes = resources.Get("Font") as Dict;
                if (fontRes != null)
                {
                    object raw = fontRes.GetRaw(fontName);
                    fontRef = raw as Ref;
                    if (fontRef == null) inlineFont = raw;
                }
            }
            if (fontRef != null)
            {
                if (Type3FontRefs != null && Type3FontRefs.Has(fontRef)) return ErrorFontResult(fontName, font as Dict);

                if (FontCache.Has(fontRef)) return FontCache.Get(fontRef);

                try
                {
                    font = Fetch(fontRef);
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("loadFont - lookup failed: \"" + ex.Message + "\".");
                    font = null;
                }
            }
            else if (inlineFont != null)
            {
                font = inlineFont;
            }

            var fontDict = font as Dict;
            if (fontDict == null)
            {
                if (!Options.IgnoreErrors && !ParsingType3Font)
                {
                    PdfLog.Warn("Font \"" + fontName + "\" is not available.");
                    return ErrorFontResult(fontName, null);
                }
                PdfLog.Warn("Font \"" + fontName + "\" is not available -- attempting to fallback to a default font.");

                // Falling back to a default font to avoid completely broken rendering, but note that there're no
                // guarantees that things will look "correct".
                fontDict = fallbackFontDict ?? FallbackFontDict;
            }

            // We are holding the cache entry only for fonts that are not actually `Ref`s, but rather `Dict`s.
            TranslatedFont cachedByDict;
            if (_dictCache.TryGetValue(fontDict, out cachedByDict)) return cachedByDict;

            PreEvaluatedFont preEvaluatedFont;
            try
            {
                preEvaluatedFont = PreEvaluateFont(fontDict);
            }
            catch (Exception reason)
            {
                PdfLog.Warn("loadFont - preEvaluateFont failed: \"" + reason.Message + "\".");
                return ErrorFontResult(fontName, fontDict);
            }
            Dict descriptor = preEvaluatedFont.Descriptor;
            string hash = preEvaluatedFont.Hash;

            bool fontRefIsRef = fontRef != null;
            string fontID;

            if (!string.IsNullOrEmpty(hash) && descriptor != null)
            {
                Dictionary<string, FontAlias> fontAliases;
                if (!_fontAliases.TryGetValue(descriptor, out fontAliases)) _fontAliases[descriptor] = fontAliases = new Dictionary<string, FontAlias>();

                FontAlias alias;
                if (fontAliases.TryGetValue(hash, out alias))
                {
                    Ref aliasFontRef = alias.AliasRef;
                    if (fontRefIsRef && aliasFontRef != null && FontCache.Has(aliasFontRef))
                    {
                        FontCache.PutAlias(fontRef, aliasFontRef);
                        return FontCache.Get(fontRef);
                    }
                }
                else
                {
                    fontAliases[hash] = alias = new FontAlias { FontId = NewFontId() };
                }

                if (fontRefIsRef) alias.AliasRef = fontRef;
                fontID = alias.FontId;
            }
            else
            {
                fontID = NewFontId();
            }

            // Keep names local: fallback loads share a dictionary.
            string loadedName = _docId + "_" + fontID;

            TranslatedFont translated;
            try
            {
                IPdfFont translatedFont = TranslateFont(preEvaluatedFont, loadedName);
                translated = new TranslatedFont { LoadedName = loadedName, Font = translatedFont, Dict = fontDict };

                if (translatedFont.IsType3Font)
                {
                    try
                    {
                        translated.Type3Data = LoadType3Data(fontDict, resources);
                    }
                    catch (Exception reason)
                    {
                        throw new PdfException("Type3 font load error: " + reason.Message, reason);
                    }
                }
            }
            catch (Exception reason)
            {
                PdfLog.Warn("loadFont - translateFont failed: \"" + reason.Message + "\".");
                translated = new TranslatedFont { LoadedName = loadedName, Font = new ErrorFont(reason.Message), Dict = fontDict };
            }

            // Workaround for bad PDF generators that reference fonts incorrectly, where the font is a `Dict` rather than
            // a `Ref` (fixes bug946506.pdf): it is cached by the dictionary itself.
            if (fontRefIsRef) FontCache.Put(fontRef, translated);
            else _dictCache[fontDict] = translated;
            return translated;
        }

        /// <summary>The data of a Type 3 font that the glyph drawing needs: the CharProcs are not executed here.</summary>
        private Type3FontData LoadType3Data(Dict dict, Dict resources)
        {
            var charProcs = dict.Get("CharProcs") as Dict;
            if (charProcs == null) throw new FormatError("Type3 font without CharProcs.");
            return new Type3FontData
            {
                CharProcs = charProcs,
                Resources = dict.Get("Resources") as Dict ?? resources,
                FontMatrix = LookupMatrix(dict.GetArray("FontMatrix"), FontIdentityMatrix),
                FontBBox = DocumentUtils.LookupNormalRect(dict.GetArray("FontBBox"), new double[] { 0, 0, 0, 0 }),
            };
        }

        private static double[] LookupMatrix(object arr, double[] fallback)
        {
            if (!DocumentUtils.IsNumberArray(arr, 6)) return fallback;
            var list = (List<object>)arr;
            var m = new double[6];
            for (int i = 0; i < 6; i++) m[i] = PdfNumber.ToDouble(list[i]);
            return m;
        }

        private static string HashObject(object o)
        {
            // pdf.js hashes entry.toString(): a number, or a Ref "5R".
            if (o is Ref) return o.ToString();
            if (PdfNumber.IsNumber(o)) return JsNumber.ToString(PdfNumber.ToDouble(o));
            return null;
        }

        private static string HashBytes(BaseStream stream)
        {
            int pos = stream.Pos;
            stream.Reset();
            byte[] bytes = stream.GetBytes();
            stream.Pos = pos;
            return BitConverter.ToString(CryptoHashes.CalculateMD5(bytes, 0, bytes.Length)).Replace("-", "");
        }

        /// <summary>pdf.js preEvaluateFont: validates the dictionaries and computes the hash that identifies equal fonts.</summary>
        public PreEvaluatedFont PreEvaluateFont(Dict dict)
        {
            Dict baseDict = dict;
            var type = dict.Get("Subtype") as Name;
            if (type == null) throw new FormatError("invalid font Subtype");

            bool composite = false;
            if (type.Value == "Type0")
            {
                // If font is a composite
                //  - get the descendant font
                //  - set the type according to the descendant font
                //  - get the FontDescriptor from the descendant font
                object df = dict.Get("DescendantFonts");
                if (df == null) throw new FormatError("Descendant fonts are not specified");
                var list = df as List<object>;
                object d = list != null ? (list.Count > 0 ? Fetch(list[0]) : null) : df;
                dict = d as Dict;
                if (dict == null) throw new FormatError("Descendant font is not a dictionary.");
                type = dict.Get("Subtype") as Name;
                if (type == null) throw new FormatError("invalid font Subtype");
                composite = true;
            }

            object fc = dict.Get("FirstChar");
            int firstChar = PdfNumber.IsInteger(fc) ? PdfNumber.ToInt(fc) : 0;
            object lc = dict.Get("LastChar");
            int lastChar = PdfNumber.IsInteger(lc) ? PdfNumber.ToInt(lc) : (composite ? 0xffff : 0xff);
            var descriptor = dict.Get("FontDescriptor") as Dict;
            object toUnicode = dict.Get("ToUnicode") ?? baseDict.Get("ToUnicode");
            string hash = "";

            if (descriptor != null)
            {
                var sb = new StringBuilder();
                object encoding = baseDict.GetRaw("Encoding");
                if (encoding is Name) sb.Append(((Name)encoding).Value);
                else if (encoding is Ref) sb.Append(encoding.ToString());
                else if (encoding is Dict)
                {
                    foreach (object entry in ((Dict)encoding).GetRawValues())
                    {
                        if (entry is Name) sb.Append(((Name)entry).Value);
                        else if (entry is Ref) sb.Append(entry.ToString());
                        else if (entry is List<object>)
                        {
                            // 'Differences' array (fixes bug1157493.pdf).
                            var parts = new List<string>();
                            foreach (object diffEntry in (List<object>)entry)
                            {
                                var n = diffEntry as Name;
                                parts.Add(n != null ? n.Value : HashObject(diffEntry) ?? "");
                            }
                            sb.Append(string.Join(",", parts.ToArray()));
                        }
                    }
                }

                sb.Append(firstChar + "-" + lastChar); // Fixes issue10665_reduced.pdf

                var toUnicodeStream = toUnicode as BaseStream;
                if (toUnicodeStream != null) sb.Append(HashBytes(toUnicodeStream));
                else if (toUnicode is Name) sb.Append(((Name)toUnicode).Value);

                var widths = (dict.Get("Widths") ?? baseDict.Get("Widths")) as List<object>;
                if (widths != null)
                {
                    sb.Append(string.Join(",", widths.Select(HashObject).Where(s => s != null).ToArray()));
                }

                if (composite)
                {
                    sb.Append("compositeFont");

                    var compositeWidths = (dict.Get("W") ?? baseDict.Get("W")) as List<object>;
                    if (compositeWidths != null)
                    {
                        var widthsBuf = new List<string>();
                        foreach (object entry in compositeWidths)
                        {
                            string h = HashObject(entry);
                            if (h != null) widthsBuf.Add(h);
                            else if (entry is List<object>)
                            {
                                widthsBuf.Add("[" + string.Join(",", ((List<object>)entry).Select(HashObject).Where(s => s != null).ToArray()) + "]");
                            }
                        }
                        sb.Append(string.Join(",", widthsBuf.ToArray()));
                    }

                    object cidToGidMap = dict.GetRaw("CIDToGIDMap") ?? baseDict.GetRaw("CIDToGIDMap");
                    if (cidToGidMap is Name) sb.Append(((Name)cidToGidMap).Value);
                    else if (cidToGidMap is Ref) sb.Append(cidToGidMap.ToString());
                    else if (cidToGidMap is BaseStream) sb.Append(HashBytes((BaseStream)cidToGidMap));
                }

                if (type.Value == "Type3")
                {
                    // Type3 fonts with the same metrics/encoding but different CharProcs must not be aliased, since their
                    // glyphs may render completely differently (see issue 19634).
                    var charProcs = baseDict.Get("CharProcs") as Dict;
                    if (charProcs != null)
                    {
                        foreach (KeyValuePair<string, object> kv in charProcs.GetRawEntries())
                        {
                            sb.Append(kv.Value is Ref ? kv.Key + "\0" + kv.Value : kv.Key);
                        }
                    }
                }
                hash = sb.ToString();
            }

            return new PreEvaluatedFont
            {
                Descriptor = descriptor,
                Dict = dict,
                BaseDict = baseDict,
                Composite = composite,
                Type = type.Value,
                FirstChar = firstChar,
                LastChar = lastChar,
                ToUnicode = toUnicode,
                Hash = hash,
            };
        }

        private static FontProperties NewProperties(string type, string name, string loadedName)
        {
            return new FontProperties
            {
                Type = type,
                Name = name,
                LoadedName = loadedName,
                Ascent = double.NaN,
                Descent = double.NaN,
            };
        }

        /// <summary>pdf.js translateFont: builds the <see cref="Font"/> of an evaluated font dictionary.</summary>
        public IPdfFont TranslateFont(PreEvaluatedFont preEvaluated, string loadedName)
        {
            Dict descriptor = preEvaluated.Descriptor, dict = preEvaluated.Dict, baseDict = preEvaluated.BaseDict;
            bool composite = preEvaluated.Composite;
            string type = preEvaluated.Type;
            int firstChar = preEvaluated.FirstChar, lastChar = preEvaluated.LastChar;
            object toUnicode = preEvaluated.ToUnicode;
            bool isType3Font = type == "Type3";

            if (descriptor == null)
            {
                if (isType3Font)
                {
                    // FontDescriptor is only required for Type3 fonts when the document is a tagged pdf.
                    descriptor = Dict.Empty;
                }
                else if (composite)
                {
                    // Some PDFs omit the FontDescriptor on the descendant CIDFont when referencing one of the standard
                    // Acrobat CJK fonts via a predefined CMap; the CMap is loaded by the composite-font path below.
                    descriptor = Dict.Empty;
                }
                else
                {
                    // Before PDF 1.5 if the font was one of the base 14 fonts, having a FontDescriptor was not required.
                    // This case is here for compatibility.
                    var baseFontNameObj = dict.Get("BaseFont") as Name;
                    if (baseFontNameObj == null) throw new FormatError("Base font is not specified");

                    // Using base font name as a font name.
                    string baseFontName = FontsUtils.NormalizeFontName(baseFontNameObj.Value);
                    BaseFontMetrics metrics = GetBaseFontMetrics(baseFontName);

                    // Simulating descriptor flags attribute
                    string fontNameWoStyle = baseFontName.Split('-')[0];
                    int flags = (IsSerifFont(fontNameWoStyle) ? FontFlags.Serif : 0)
                                | (metrics.Monospace ? FontFlags.FixedPitch : 0)
                                | (StandardFonts.GetSymbolsFonts().Contains(fontNameWoStyle) ? FontFlags.Symbolic : FontFlags.Nonsymbolic);

                    FontProperties properties = NewProperties(type, baseFontName, loadedName);
                    properties.IsSimulatedFlags = true;
                    properties.Flags = flags;
                    properties.FirstChar = firstChar;
                    properties.LastChar = lastChar;
                    properties.IsType3Font = isType3Font;

                    ExtractDataStructures(dict, properties, toUnicode);
                    ExtractWidths(dict, Dict.Empty, properties, false, metrics);
                    return new Font(baseFontName, null, properties);
                }
            }

            // According to the spec if 'FontDescriptor' is declared, 'FirstChar', 'LastChar' and 'Widths' should exist
            // too, but some PDF encoders seem to ignore this rule when a variant of a standard font is used.

            object fontNameObj = descriptor.Get("FontName");
            object baseFontObj = dict.Get("BaseFont");
            // Some bad PDFs have a string as the font name.
            if (fontNameObj is string) fontNameObj = Name.Get((string)fontNameObj);
            if (baseFontObj is string) baseFontObj = Name.Get((string)baseFontObj);
            var fontName = fontNameObj as Name;
            var baseFont = baseFontObj as Name;

            string fontNameStr = fontName != null ? fontName.Value : null;
            string baseFontStr = baseFont != null ? baseFont.Value : null;
            if (isType3Font)
            {
                if (string.IsNullOrEmpty(fontNameStr))
                {
                    // Since the /FontDescriptor is optional in Type3 fonts, ensure that we always have a "valid"
                    // /FontName (fixes issue19954.pdf).
                    fontName = Name.Get(type);
                }
            }
            else if (fontNameStr != baseFontStr)
            {
                PdfLog.Information("The FontDescriptor's FontName is \"" + fontNameStr + "\" but should be the same as the Font's BaseFont \"" + baseFontStr + "\".");
                // - Workaround for cases where e.g. fontNameStr = 'Arial' and baseFontStr = 'Arial,Bold' (needed when no
                //   font file is embedded).
                // - Workaround for cases where e.g. fontNameStr = 'wg09np' and baseFontStr = 'Wingdings-Regular'
                //   (fixes issue7454.pdf).
                if (!string.IsNullOrEmpty(fontNameStr) && !string.IsNullOrEmpty(baseFontStr)
                    && (baseFontStr.StartsWith(fontNameStr, StringComparison.Ordinal) || (!StandardFonts.IsKnownFontName(fontNameStr) && StandardFonts.IsKnownFontName(baseFontStr))))
                {
                    fontName = null;
                }
                fontName = fontName ?? baseFont;
            }

            if (fontName == null) throw new FormatError("invalid font name");

            BaseStream fontFile = null;
            string fontFileN = null, subtype = null;
            int length1 = 0, length2 = 0;
            try
            {
                foreach (string n in new[] { "FontFile", "FontFile2", "FontFile3" })
                {
                    object f = descriptor.Get(n);
                    if (f != null && !(f is bool && !(bool)f))
                    {
                        if (!(f is BaseStream)) throw new FormatError("FontFile should be a stream");
                        fontFile = (BaseStream)f;
                        fontFileN = n;
                        break;
                    }
                }

                if (fontFile != null && fontFile.IsEmpty) throw new FormatError("FontFile is empty");
            }
            catch (Exception ex)
            {
                if (!Options.IgnoreErrors) throw;
                PdfLog.Warn("translateFont - fetching \"" + fontName.Value + "\" font file: \"" + ex.Message + "\".");
                fontFile = null;
            }
            if (fontFile != null && fontFile.Dict != null)
            {
                var subtypeEntry = fontFile.Dict.Get("Subtype") as Name;
                if (subtypeEntry != null) subtype = subtypeEntry.Value;
                object l1 = fontFile.Dict.Get("Length1"), l2 = fontFile.Dict.Get("Length2");
                if (PdfNumber.IsNumber(l1)) length1 = PdfNumber.ToInt(l1);
                if (PdfNumber.IsNumber(l2)) length2 = PdfNumber.ToInt(l2);
            }

            double[] fontMatrix = LookupMatrix(dict.GetArray("FontMatrix"), FontIdentityMatrix);
            double[] bbox = DocumentUtils.LookupNormalRect(descriptor.GetArray("FontBBox") ?? dict.GetArray("FontBBox"),
                isType3Font ? new double[] { 0, 0, 0, 0 } : null);
            object ascent = descriptor.Get("Ascent");
            object descent = descriptor.Get("Descent");
            object xHeight = descriptor.Get("XHeight");
            object capHeight = descriptor.Get("CapHeight");
            object flagsObj = descriptor.Get("Flags");
            object italicAngle = descriptor.Get("ItalicAngle");

            FontProperties props = NewProperties(type, fontName.Value, loadedName);
            props.Subtype = subtype;
            props.File = fontFile;
            props.FontFileN = fontFileN;
            props.Length1 = length1;
            props.Length2 = length2;
            props.Composite = composite;
            props.FixedPitch = false;
            props.FontMatrix = fontMatrix;
            props.FirstChar = firstChar;
            props.LastChar = lastChar;
            props.Bbox = bbox;
            props.Ascent = PdfNumber.IsNumber(ascent) ? PdfNumber.ToDouble(ascent) : double.NaN;
            props.Descent = PdfNumber.IsNumber(descent) ? PdfNumber.ToDouble(descent) : double.NaN;
            props.XHeight = PdfNumber.IsNumber(xHeight) ? PdfNumber.ToDouble(xHeight) : 0;
            props.CapHeight = PdfNumber.IsNumber(capHeight) ? PdfNumber.ToDouble(capHeight) : 0;
            props.Flags = PdfNumber.IsInteger(flagsObj) ? PdfNumber.ToInt(flagsObj) : 0;
            props.ItalicAngle = PdfNumber.IsNumber(italicAngle) ? PdfNumber.ToDouble(italicAngle) : 0;
            props.IsType3Font = isType3Font;

            if (composite)
            {
                object cidEncoding = baseDict.Get("Encoding");
                var cidEncodingName = cidEncoding as Name;
                if (cidEncodingName != null) props.CidEncoding = cidEncodingName.Value;
                props.CMap = CMapFactory.Create(cidEncoding, _fetchBuiltInCMap, null);
                props.Vertical = props.CMap.Vertical;
            }

            ExtractDataStructures(dict, props, toUnicode);
            ExtractWidths(dict, descriptor, props, composite, null);

            return new Font(fontName.Value, fontFile, props);
        }

        #region Data structures

        /// <summary>pdf.js extractDataStructures: Encoding/Differences, ToUnicode, CIDSystemInfo and CIDToGIDMap.</summary>
        public void ExtractDataStructures(Dict dict, FontProperties properties, object toUnicodeRaw)
        {
            byte[] cidToGidBytes = null;
            // 9.10.2
            IToUnicodeMap toUnicodePromise = ReadToUnicode(toUnicodeRaw);

            if (properties.Composite)
            {
                // CIDSystemInfo helps to match CID to glyphs
                var cidSystemInfo = dict.Get("CIDSystemInfo") as Dict;
                if (cidSystemInfo != null && properties.CidSystemInfo == null)
                {
                    properties.CidSystemInfo = new CidSystemInfo
                    {
                        Registry = PdfString(cidSystemInfo.Get("Registry")),
                        Ordering = PdfString(cidSystemInfo.Get("Ordering")),
                        Supplement = cidSystemInfo.Get("Supplement"),
                    };
                }

                try
                {
                    var cidToGidMap = dict.Get("CIDToGIDMap") as BaseStream;
                    if (cidToGidMap != null) cidToGidBytes = cidToGidMap.GetBytes();
                }
                catch (Exception ex)
                {
                    if (!Options.IgnoreErrors) throw;
                    PdfLog.Warn("extractDataStructures - ignoring CIDToGIDMap data: \"" + ex.Message + "\".");
                }
            }

            // Based on 9.6.6 of the spec the encoding can come from multiple places and depends on the font type. The
            // base encoding and differences are read here, but the encoding that is actually used is chosen during glyph
            // mapping in the font.
            var differences = new Dictionary<int, string>();
            string baseEncodingName = null;
            object encoding;
            if (dict.Has("Encoding"))
            {
                encoding = dict.Get("Encoding");
                var encodingDict = encoding as Dict;
                if (encodingDict != null)
                {
                    var baseEncoding = encodingDict.Get("BaseEncoding") as Name;
                    baseEncodingName = baseEncoding != null ? baseEncoding.Value : null;
                    // Load the differences between the base and original
                    if (encodingDict.Has("Differences"))
                    {
                        var diffEncoding = encodingDict.Get("Differences") as List<object>;
                        if (diffEncoding == null) throw new FormatError("Invalid 'Differences' array.");
                        int index = 0;
                        foreach (object entry in diffEncoding)
                        {
                            object data = Fetch(entry);
                            if (PdfNumber.IsNumber(data))
                            {
                                index = PdfNumber.ToInt(data);
                            }
                            else if (data is Name)
                            {
                                differences[index++] = ((Name)data).Value;
                            }
                            else
                            {
                                throw new FormatError("Invalid entry in 'Differences' array: " + data);
                            }
                        }
                    }
                }
                else if (encoding is Name)
                {
                    baseEncodingName = ((Name)encoding).Value;
                }
                else
                {
                    const string msg = "Encoding is not a Name nor a Dict";
                    if (!Options.IgnoreErrors) throw new FormatError(msg);
                    PdfLog.Warn(msg);
                }
                // According to table 114 if the encoding is a named encoding it must be one of these predefined encodings.
                if (baseEncodingName != "MacRomanEncoding" && baseEncodingName != "MacExpertEncoding" && baseEncodingName != "WinAnsiEncoding")
                {
                    baseEncodingName = null;
                }
            }

            bool nonEmbeddedFont = properties.File == null;
            bool isSymbolsFontName = properties.Name != null && StandardFonts.GetSymbolsFonts().Contains(properties.Name);
            // Ignore an incorrectly specified named encoding for non-embedded symbol fonts (fixes issue16464.pdf).
            if (baseEncodingName != null && nonEmbeddedFont && isSymbolsFontName) baseEncodingName = null;

            // Ignore incorrectly specified WinAnsiEncoding for non-embedded CJK fonts (fixes issue20489). Some chinese
            // fonts often have WinAnsiEncoding in the PDF even though they should use Identity-H or GB-EUC-H.
            if (baseEncodingName == "WinAnsiEncoding" && nonEmbeddedFont && !string.IsNullOrEmpty(properties.Name) && properties.Name[0] >= 0xb7)
            {
                // This list is built from some names from Pdfium and mupdf. Check for common Chinese font names and their
                // GBK-encoded equivalents (which may appear as Latin-1 when incorrectly decoded).
                if (Array.IndexOf(ChineseFontNames, FontsUtils.NormalizeFontName(properties.Name)) >= 0)
                {
                    baseEncodingName = null;
                    properties.Composite = true;
                    properties.CidEncoding = "GBK-EUC-H";
                    properties.CMap = CMapFactory.Create(Name.Get(properties.CidEncoding), _fetchBuiltInCMap, null);
                    properties.Vertical = properties.CMap.Vertical;
                    properties.CidSystemInfo = new CidSystemInfo { Registry = "Adobe", Ordering = "GB1", Supplement = 0 };
                }
            }

            if (baseEncodingName != null)
            {
                properties.DefaultEncoding = Encodings.GetEncoding(baseEncodingName);
            }
            else
            {
                bool isSymbolicFont = (properties.Flags & FontFlags.Symbolic) != 0;
                bool isNonsymbolicFont = (properties.Flags & FontFlags.Nonsymbolic) != 0;

                // The PDF specs state that the flags Symbolic and Nonsymbolic must be mutually exclusive. However, some
                // fonts are marked as both. In that case we ignore the Symbolic flag when there is a Differences entry
                // (which indicates that the font is used as a non-symbolic font).
                if (properties.Type == "TrueType" && isSymbolicFont && isNonsymbolicFont && differences.Count > 0)
                {
                    properties.Flags &= ~FontFlags.Symbolic;
                    isSymbolicFont = false;
                }

                // According to "Table 114" in section "9.6.6.1 General" (under "9.6.6 Character Encoding") of the PDF
                // specification, a Nonsymbolic font should use the `StandardEncoding` if no encoding is specified.
                string[] defaultEncoding = Encodings.StandardEncoding;
                if (properties.Type == "TrueType" && !isNonsymbolicFont) defaultEncoding = Encodings.WinAnsiEncoding;
                // The Symbolic attribute can be misused for regular fonts. Heuristic: we have to check if the font is a
                // standard one also.
                if (isSymbolicFont || isSymbolsFontName)
                {
                    defaultEncoding = Encodings.MacRomanEncoding;
                    if (nonEmbeddedFont)
                    {
                        string n = properties.Name ?? "";
                        if (Regex.IsMatch(n, "Symbol", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) defaultEncoding = Encodings.SymbolSetEncoding;
                        else if (Regex.IsMatch(n, "Dingbats", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) defaultEncoding = Encodings.ZapfDingbatsEncoding;
                        else if (Regex.IsMatch(n, "Wingdings", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) defaultEncoding = Encodings.WinAnsiEncoding;
                    }
                }
                properties.DefaultEncoding = defaultEncoding;
            }

            properties.Differences = differences;
            properties.BaseEncodingName = baseEncodingName;
            properties.HasEncoding = baseEncodingName != null || differences.Count > 0;
            properties.Dict = dict;

            properties.ToUnicode = toUnicodePromise;

            IToUnicodeMap builtToUnicode = BuildToUnicode(properties);
            properties.ToUnicode = builtToUnicode;

            if (cidToGidBytes != null) properties.CidToGidMap = ReadCidToGidMap(cidToGidBytes, builtToUnicode);
        }

        private static string PdfString(object o)
        {
            var s = o as string;
            return s != null ? PdfStringUtils.StringToPdfString(s) : "";
        }

        private static string[] CopyEncoding(string[] encoding)
        {
            return (string[])encoding.Clone();
        }

        /// <summary>
        /// pdf.js _simpleFontToUnicode: the char code to Unicode map of a simple font from its encoding and differences
        /// (9.10.2, with the heuristics for unknown glyph names).
        /// </summary>
        public CharCodeMap SimpleFontToUnicode(FontProperties properties, bool forceGlyphs = false)
        {
            if (properties.Composite) throw new InvalidOperationException("Must be a simple font.");

            var toUnicode = new CharCodeMap();
            // The encoding with the differences merged in; iterated by ascending char code, like `for (key in encoding)`.
            var encoding = new SortedDictionary<int, string>();
            string[] defaultEncoding = properties.DefaultEncoding;
            for (int i = 0; i < defaultEncoding.Length; i++) encoding[i] = defaultEncoding[i];
            string baseEncodingName = properties.BaseEncodingName;
            // Merge in the differences.
            foreach (KeyValuePair<int, string> kv in properties.Differences)
            {
                if (kv.Value == ".notdef")
                {
                    // Skip .notdef to prevent rendering errors, e.g. boxes appearing where there should be spaces
                    // (fixes issue5256.pdf).
                    continue;
                }
                if (kv.Key >= 0) encoding[kv.Key] = kv.Value;
            }
            GlyphsUnicodeTextMap glyphsUnicodeMap = Unicode.GetGlyphsUnicodeForText(properties.Name);
            foreach (KeyValuePair<int, string> entry in encoding)
            {
                // a) Map the character code to a character name.
                int charCode = entry.Key;
                string glyphName = entry.Value;
                if (glyphName == "") continue;
                // b) Look up the character name in the Adobe Glyph List (see the Bibliography) to obtain the corresponding
                //    Unicode value.
                string glyphBaseName = glyphName.Split('.')[0];
                object unicode = glyphsUnicodeMap[glyphName] ?? glyphsUnicodeMap[glyphBaseName];
                if (unicode != null)
                {
                    toUnicode.Set((uint)charCode, Unicode.GlyphUnicodeToString(unicode));
                    continue;
                }
                // (undocumented) c) Few heuristics to recognize unknown glyphs.
                // NOTE: Adobe Reader does not do this step, but OSX Preview does.
                double code = 0;
                foreach (string name in new[] { glyphName, glyphBaseName })
                {
                    char first = name.Length > 0 ? name[0] : '\0';
                    switch (first)
                    {
                        case 'G': // Gxx glyph
                            if (name.Length == 3) code = FontHelpers.ParseHex(name.Substring(1));
                            break;
                        case 'g': // g00xx glyph
                            if (name.Length == 5) code = FontHelpers.ParseHex(name.Substring(1));
                            break;
                        case 'C': // Cdd{d} glyph
                        case 'c': // cdd{d} glyph
                            if (name.Length >= 3 && name.Length <= 4)
                            {
                                string codeStr = name.Substring(1);

                                if (forceGlyphs)
                                {
                                    code = FontHelpers.ParseHex(codeStr);
                                    break;
                                }
                                // Normally the Cdd{d}/cdd{d} glyphName format will contain regular, i.e. base 10, charCodes
                                // (see issue4550.pdf)...
                                code = FontHelpers.ToNumber(codeStr);

                                // ... however some PDF generators violate that assumption by containing glyph, i.e. base 16,
                                // codes instead. In that case we need to re-parse the *entire* encoding to prevent broken
                                // text-selection (fixes issue9655_reduced.pdf).
                                if (double.IsNaN(code) && IsJsInteger(FontHelpers.ParseHex(codeStr)))
                                {
                                    return SimpleFontToUnicode(properties, true);
                                }
                            }
                            break;
                        case 'u': // 'uniXXXX'/'uXXXX{XX}' glyphs
                            code = Unicode.GetUnicodeForGlyph(name, EmptyGlyphMap);
                            break;
                        default:
                            // Support (some) non-standard ligatures.
                            switch (name)
                            {
                                case "f_h":
                                case "f_t":
                                case "T_h":
                                    toUnicode.Set((uint)charCode, name.Replace("_", ""));
                                    code = double.PositiveInfinity; // Break the loop, using an invalid code.
                                    break;
                            }
                            break;
                    }

                    if (code > 0) break;
                }

                if (code > 0 && code <= 0x10ffff && IsJsInteger(code))
                {
                    // If `baseEncodingName` is one the predefined encodings, and `code` equals `charCode`, using the glyph
                    // defined in the baseEncoding seems to yield a better `toUnicode` mapping (fixes issue 5070).
                    if (baseEncodingName != null && code == charCode)
                    {
                        string[] baseEncoding = Encodings.GetEncoding(baseEncodingName);
                        string baseGlyphName = FontHelpers.EncodingName(baseEncoding, charCode);
                        if (!string.IsNullOrEmpty(baseGlyphName))
                        {
                            object baseUnicode = glyphsUnicodeMap[baseGlyphName];
                            toUnicode.Set((uint)charCode, Unicode.GlyphUnicodeToString(baseUnicode ?? 0));
                            continue;
                        }
                    }
                    toUnicode.Set((uint)charCode, FontHelpers.FromCodePoint((int)code));
                }
            }
            return toUnicode;
        }

        private static readonly Dictionary<string, int> EmptyGlyphMap = new Dictionary<string, int>();

        private static bool IsJsInteger(double d)
        {
            return !double.IsNaN(d) && !double.IsInfinity(d) && d == Math.Floor(d);
        }

        /// <summary>
        /// pdf.js buildToUnicode: builds the char code to Unicode map from section 9.10 of the spec (the /ToUnicode CMap
        /// already read into <see cref="FontProperties.ToUnicode"/> when present).
        /// </summary>
        public IToUnicodeMap BuildToUnicode(FontProperties properties)
        {
            properties.HasIncludedToUnicodeMap = properties.ToUnicode != null && properties.ToUnicode.Size > 0;

            // Section 9.10.2 Mapping Character Codes to Unicode Values
            if (properties.HasIncludedToUnicodeMap)
            {
                // The encoding, when known, gives the characters of the glyph shapes, used to detect the ToUnicode entries
                // mapping to the mirrored ones.
                if (!properties.Composite && (properties.HasEncoding || properties.File == null))
                {
                    properties.EncodingToUnicode = SimpleFontToUnicode(properties);
                }
                // Some fonts contain incomplete ToUnicode data, causing issues with text-extraction. For simple fonts,
                // containing encoding information, use a fallback ToUnicode map to improve this (fixes issue8229.pdf).
                if (!properties.Composite && properties.HasEncoding) properties.FallbackToUnicode = properties.EncodingToUnicode;
                return properties.ToUnicode;
            }

            // According to the spec if the font is a simple font we should only map to unicode if the base encoding is
            // MacRoman, MacExpert, or WinAnsi or the differences array only contains adobe standard or symbol set names,
            // in practice it seems better to always try to create a toUnicode map based of the default encoding.
            if (!properties.Composite /* is simple font */)
            {
                return new ToUnicodeMap(SimpleFontToUnicode(properties));
            }

            // If the font is a composite font that uses one of the predefined CMaps listed in Table 118 (except
            // Identity-H and Identity-V) or whose descendant CIDFont uses the Adobe-GB1, Adobe-CNS1, Adobe-Japan1, or
            // Adobe-Korea1 character collection:
            CidSystemInfo info = properties.CidSystemInfo;
            if ((properties.CMap.BuiltInCMap && !(properties.CMap is IdentityCMap))
                // The font is supposed to have a CIDSystemInfo dictionary, but some PDFs don't include it (fixes issue 17689).
                || (info != null && info.Registry == "Adobe" && (info.Ordering == "GB1" || info.Ordering == "CNS1" || info.Ordering == "Japan1" || info.Ordering == "Korea1")))
            {
                // Then:
                // a) Map the character code to a character identifier (CID) according to the font's CMap.
                // b) Obtain the registry and ordering of the character collection used by the font's CMap (for example,
                // Adobe and Japan1) from its CIDSystemInfo dictionary.
                if (info == null) throw new FormatError("The font has a built-in CMap but no CIDSystemInfo.");
                // c) Construct a second CMap name by concatenating the registry and ordering obtained in step (b) in the
                // format registry-ordering-UCS2 (for example, Adobe-Japan1-UCS2).
                Name ucs2CMapName = Name.Get(info.Registry + "-" + info.Ordering + "-UCS2");
                // d) Obtain the CMap with the name constructed in step (c) (available from the ASN Web site).
                CMap ucs2CMap = CMapFactory.Create(ucs2CMapName, _fetchBuiltInCMap, null);
                var toUnicode = new CharCodeMap();
                var buf = new StringBuilder();
                properties.CMap.ForEach((charcode, cidObj) =>
                {
                    if (!(cidObj is int)) return;
                    int cid = (int)cidObj;
                    if (cid > 0xffff) throw new FormatError("Max size of CID is 65,535");
                    // e) Map the CID obtained in step (a) according to the CMap obtained in step (d), producing a Unicode value.
                    var ucs2 = ucs2CMap.Lookup((uint)cid) as string;
                    if (!string.IsNullOrEmpty(ucs2))
                    {
                        buf.Length = 0;
                        // Support multi-byte entries (fixes issue16176.pdf).
                        for (int i = 0, ii = ucs2.Length; i < ii; i += 2)
                        {
                            int lo = i + 1 < ii ? ucs2[i + 1] : 0;
                            buf.Append((char)(((ucs2[i] << 8) + lo) & 0xffff));
                        }
                        toUnicode.Set(charcode, buf.ToString());
                    }
                });
                return new ToUnicodeMap(toUnicode);
            }

            // The viewer's choice, just use an identity map.
            return new IdentityToUnicodeMap(properties.FirstChar, properties.LastChar);
        }

        /// <summary>pdf.js readToUnicode: reads the /ToUnicode entry (a stream or a predefined CMap name).</summary>
        public IToUnicodeMap ReadToUnicode(object cmapObj)
        {
            if (cmapObj == null) return null;
            var name = cmapObj as Name;
            if (name != null)
            {
                CMap cmap = CMapFactory.Create(name, _fetchBuiltInCMap, null);
                return cmap is IdentityCMap ? (IToUnicodeMap)new IdentityToUnicodeMap(0, 0xffff) : new ToUnicodeMap(cmap.GetMap());
            }
            var stream = cmapObj as BaseStream;
            if (stream != null)
            {
                try
                {
                    CMap cmap = CMapFactory.Create(stream, _fetchBuiltInCMap, null);

                    if (cmap is IdentityCMap) return new IdentityToUnicodeMap(0, 0xffff);
                    var map = new CharCodeMap();
                    // Convert UTF-16BE
                    cmap.ForEach((charCode, tokenObj) =>
                    {
                        // Some cmaps contain *only* CID characters (fixes issue9367.pdf).
                        if (tokenObj is int)
                        {
                            map.Set(charCode, FontHelpers.FromCodePoint((int)tokenObj));
                            return;
                        }
                        var token = (string)tokenObj;
                        // Add back omitted leading zeros on odd length tokens (fixes issue #18099)
                        if (token.Length % 2 != 0) token = "\u0000" + token;
                        var str = new List<int>();
                        for (int k = 0; k < token.Length; k += 2)
                        {
                            int w1 = (token[k] << 8) | token[k + 1];
                            if ((w1 & 0xf800) != 0xd800)
                            {
                                // w1 < 0xD800 || w1 > 0xDFFF
                                str.Add(w1);
                                continue;
                            }
                            k += 2;
                            int w2 = k + 1 < token.Length ? (token[k] << 8) | token[k + 1] : 0;
                            str.Add(((w1 & 0x3ff) << 10) + (w2 & 0x3ff) + 0x10000);
                        }
                        map.Set(charCode, FontHelpers.FromCodePoints(str));
                    });
                    return new ToUnicodeMap(map);
                }
                catch (Exception reason)
                {
                    if (Options.IgnoreErrors)
                    {
                        PdfLog.Warn("readToUnicode - ignoring ToUnicode data: \"" + reason.Message + "\".");
                        return null;
                    }
                    throw;
                }
            }
            return null;
        }

        /// <summary>pdf.js readCidToGidMap: the /CIDToGIDMap stream (two bytes per CID) as a CID to glyph id map.</summary>
        public Dictionary<int, int> ReadCidToGidMap(byte[] glyphsData, IToUnicodeMap toUnicode)
        {
            // Extract the encoding from the CIDToGIDMap. Set encoding 0 to later verify the font has an encoding.
            var map = new Dictionary<int, int>();
            for (int j = 0, jj = glyphsData.Length; j < jj; j++)
            {
                int hi = glyphsData[j++];
                int lo = j < jj ? glyphsData[j] : 0;
                int glyphID = (hi << 8) | lo;
                int code = j >> 1;
                if (glyphID == 0 && !toUnicode.Has(code)) continue;
                map[code] = glyphID;
            }
            return map;
        }

        #endregion

        #region Widths

        private static bool IsSafeInteger(object o, out int value)
        {
            value = 0;
            if (!PdfNumber.IsInteger(o)) return false;
            double d = PdfNumber.ToDouble(o);
            if (Math.Abs(d) > int.MaxValue) return false;
            value = (int)d;
            return true;
        }

        private static bool IsNumberOrNull(object o) { return PdfNumber.IsNumber(o); }

        /// <summary>pdf.js extractWidths: /Widths, /W, /DW, /W2, /DW2 into the properties.</summary>
        /// <param name="isCIDFont">The font is composite (its descendant CIDFont holds the widths).</param>
        /// <param name="baseFontMetrics">The standard font metrics for a font without descriptor.</param>
        public void ExtractWidths(Dict dict, Dict descriptor, FontProperties properties, bool isCIDFont, BaseFontMetrics baseFontMetrics)
        {
            bool composite = properties.Composite;
            int firstChar = properties.FirstChar;
            CMap cMap = properties.CMap;
            bool vertical = properties.Vertical;
            // The encoding fallback can use a CMap for a simple font (issue22694).
            var simpleWidths = isCIDFont ? null : dict.Get("Widths") as List<object>;
            bool hasSimpleWidths = simpleWidths != null;
            var glyphsWidths = new Dictionary<int, double>();
            // Total number of entries the /W and /W2 ranges may create; each range is also limited to the 16-bit CID space.
            long rangeBudget = PdfLimits.MaxFontTableEntries;

            if (hasSimpleWidths)
            {
                for (int index = 0; index < simpleWidths.Count; index++)
                {
                    object width = Fetch(simpleWidths[index]);
                    int charCode = firstChar + index;
                    // When a CMap is used, glyph widths are looked up by CID.
                    object widthCode = cMap != null ? cMap.Lookup((uint)charCode) : charCode;
                    if (PdfNumber.IsNumber(width) && widthCode is int)
                    {
                        glyphsWidths[(int)widthCode] = PdfNumber.ToDouble(width);
                    }
                }
            }

            if (!composite && baseFontMetrics != null)
            {
                properties.DefaultWidth = baseFontMetrics.DefaultWidth;
                properties.Widths = hasSimpleWidths ? glyphsWidths : BuildCharCodeToWidth(baseFontMetrics.Widths, properties);
                return;
            }

            double defaultWidth = 0;
            var glyphsVMetrics = new Dictionary<int, double[]>();
            double[] defaultVMetrics = null;
            if (composite)
            {
                object dw = dict.Get("DW");
                defaultWidth = PdfNumber.IsNumber(dw) ? Math.Ceiling(PdfNumber.ToDouble(dw)) : 1000;

                var widths = hasSimpleWidths ? null : dict.Get("W") as List<object>;
                if (widths != null)
                {
                    for (int i = 0, ii = widths.Count; i < ii; i++)
                    {
                        int start;
                        if (!IsSafeInteger(Fetch(widths[i++]), out start)) break; // Invalid /W data.
                        object code = i < ii ? Fetch(widths[i]) : null;

                        var codeList = code as List<object>;
                        int codeEnd;
                        if (codeList != null)
                        {
                            foreach (object c in codeList)
                            {
                                object width = Fetch(c);
                                if (PdfNumber.IsNumber(width)) glyphsWidths[start] = PdfNumber.ToDouble(width);
                                start++;
                            }
                        }
                        else if (IsSafeInteger(code, out codeEnd))
                        {
                            object width = ++i < ii ? Fetch(widths[i]) : null;
                            if (!PdfNumber.IsNumber(width)) continue;
                            double w = PdfNumber.ToDouble(width);
                            long lo = Math.Max(start, 0), hi = Math.Min(codeEnd, PdfLimits.MaxWidthsRange);
                            if (hi >= lo && (rangeBudget -= hi - lo + 1) < 0)
                            {
                                PdfLog.Warn("ExtractWidths - too many /W entries, ignoring the rest.");
                                break; // Invalid /W data.
                            }
                            for (long j = lo; j <= hi; j++) glyphsWidths[(int)j] = w;
                        }
                        else
                        {
                            break; // Invalid /W data.
                        }
                    }
                }

                if (vertical)
                {
                    object dw2 = dict.GetArray("DW2");
                    double[] vm = DocumentUtils.IsNumberArray(dw2, 2)
                        ? new[] { PdfNumber.ToDouble(((List<object>)dw2)[0]), PdfNumber.ToDouble(((List<object>)dw2)[1]) }
                        : new double[] { DefaultVerticalOriginY, -DefaultVerticalAdvance };
                    defaultVMetrics = new[] { vm[1], defaultWidth * 0.5, vm[0] };
                    var vmetrics = dict.Get("W2") as List<object>;
                    if (vmetrics != null)
                    {
                        for (int i = 0, ii = vmetrics.Count; i < ii; i++)
                        {
                            int start;
                            if (!IsSafeInteger(Fetch(vmetrics[i++]), out start)) break; // Invalid /W2 data.
                            object code = i < ii ? Fetch(vmetrics[i]) : null;

                            var codeList = code as List<object>;
                            int codeEnd;
                            if (codeList != null)
                            {
                                for (int j = 0, jj = codeList.Count; j < jj; j++)
                                {
                                    var vmetric = new List<object> { Fetch(codeList[j++]), j < jj ? Fetch(codeList[j++]) : null, j < jj ? Fetch(codeList[j]) : null };
                                    if (DocumentUtils.IsNumberArray(vmetric, -1) && vmetric.All(PdfNumber.IsNumber))
                                    {
                                        glyphsVMetrics[start] = vmetric.Select(PdfNumber.ToDouble).ToArray();
                                    }
                                    start++;
                                }
                            }
                            else if (IsSafeInteger(code, out codeEnd))
                            {
                                var vmetric = new List<object>
                                {
                                    ++i < ii ? Fetch(vmetrics[i]) : null,
                                    ++i < ii ? Fetch(vmetrics[i]) : null,
                                    ++i < ii ? Fetch(vmetrics[i]) : null,
                                };
                                if (!vmetric.All(PdfNumber.IsNumber)) continue;
                                double[] values = vmetric.Select(PdfNumber.ToDouble).ToArray();
                                long lo = Math.Max(start, 0), hi = Math.Min(codeEnd, PdfLimits.MaxWidthsRange);
                                if (hi >= lo && (rangeBudget -= hi - lo + 1) < 0)
                                {
                                    PdfLog.Warn("ExtractWidths - too many /W2 entries, ignoring the rest.");
                                    break; // Invalid /W2 data.
                                }
                                for (long j = lo; j <= hi; j++) glyphsVMetrics[(int)j] = values;
                            }
                            else
                            {
                                break; // Invalid /W2 data.
                            }
                        }
                    }
                }
            }
            else if (hasSimpleWidths)
            {
                object missingWidth = descriptor.Get("MissingWidth");
                defaultWidth = PdfNumber.IsNumber(missingWidth) ? PdfNumber.ToDouble(missingWidth) : 0;
            }
            else
            {
                var baseFontName = dict.Get("BaseFont") as Name;
                if (baseFontName != null)
                {
                    BaseFontMetrics metrics = GetBaseFontMetrics(baseFontName.Value);

                    glyphsWidths = BuildCharCodeToWidth(metrics.Widths, properties);
                    defaultWidth = metrics.DefaultWidth;
                }
            }

            properties.DefaultWidth = defaultWidth;
            properties.Widths = glyphsWidths;
            properties.DefaultVMetrics = defaultVMetrics;
            properties.Vmetrics = glyphsVMetrics;

            properties.Flags |= FontFlags.FixedPitch;
            // The fallback's half-width glyphs do not affect fixed-pitch detection.
            if (composite && hasSimpleWidths) return;
            double firstWidth = defaultWidth;
            foreach (int glyph in glyphsWidths.Keys.OrderBy(k => k))
            {
                double glyphWidth = glyphsWidths[glyph];
                if (glyphWidth == 0 || double.IsNaN(glyphWidth)) continue;
                if (firstWidth == 0 || double.IsNaN(firstWidth)) firstWidth = glyphWidth;
                if (firstWidth != glyphWidth)
                {
                    properties.Flags &= ~FontFlags.FixedPitch;
                    break;
                }
            }
        }

        /// <summary>The metrics of a standard font (pdf.js getBaseFontMetrics).</summary>
        public sealed class BaseFontMetrics
        {
            public double DefaultWidth { get; internal set; }
            public bool Monospace { get; internal set; }

            /// <summary>Glyph name to width; empty for the monospace fonts.</summary>
            public Dictionary<string, int> Widths { get; internal set; }
        }

        /// <summary>pdf.js isSerifFont: simulates the descriptor Serif flag from the font name.</summary>
        public bool IsSerifFont(string baseFontName)
        {
            // Simulating descriptor flags attribute
            string fontNameWoStyle = baseFontName.Split('-')[0];
            return StandardFonts.GetSerifFonts().Contains(fontNameWoStyle)
                   || Regex.IsMatch(fontNameWoStyle, "serif", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        public BaseFontMetrics GetBaseFontMetrics(string name)
        {
            double defaultWidth = 0;
            var widths = new Dictionary<string, int>();
            bool monospace = false;

            string fontName = FontsUtils.NormalizeFontName(name);
            Dictionary<string, string> stdFontMap = StandardFonts.GetStdFontMap();
            string mapped;
            if (stdFontMap.TryGetValue(fontName, out mapped) && mapped.Length > 0) fontName = mapped;
            Dictionary<string, object> metrics = FontMetrics.GetMetrics();

            object glyphWidths;
            if (!metrics.TryGetValue(fontName, out glyphWidths))
            {
                // Use default fonts for looking up font metrics if the passed font is not a base font.
                glyphWidths = metrics[IsSerifFont(name) ? "Times-Roman" : "Helvetica"];
            }

            if (glyphWidths is int)
            {
                defaultWidth = (int)glyphWidths;
                monospace = true;
            }
            else
            {
                widths = (Dictionary<string, int>)glyphWidths;
            }

            return new BaseFontMetrics { DefaultWidth = defaultWidth, Monospace = monospace, Widths = widths };
        }

        /// <summary>pdf.js buildCharCodeToWidth: the width of every char code of the encoding from the glyph widths.</summary>
        public Dictionary<int, double> BuildCharCodeToWidth(Dictionary<string, int> widthsByGlyphName, FontProperties properties)
        {
            var widths = new Dictionary<int, double>();
            Dictionary<int, string> diffs = properties.Differences;
            string[] encoding = properties.DefaultEncoding;
            for (int charCode = 0; charCode < 256; charCode++)
            {
                int width = 0;
                string name;
                if (diffs != null && diffs.TryGetValue(charCode, out name) && name != null && widthsByGlyphName.TryGetValue(name, out width) && width != 0)
                {
                }
                else
                {
                    width = 0;
                    string encName = FontHelpers.EncodingName(encoding, charCode);
                    if (encName != null) widthsByGlyphName.TryGetValue(encName, out width);
                }
                if (width != 0) widths[charCode] = width;
            }
            return widths;
        }

        #endregion
    }
}
