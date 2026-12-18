// Ported from pdf.js src/core/unicode.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: reverseIfRtl and getNormalizedUnicodes do not exist in this pdf.js revision.
// getCharUnicodeCategory uses the .NET Unicode tables (Mn = NonSpacingMark, Cf = Format) one UTF-16 unit
// at a time on .NET Framework (net40/net45), whose CharUnicodeInfo has no surrogate-pair support, so
// supplementary characters count as "other" there.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Result of <see cref="Unicode.GetCharUnicodeCategory"/>.</summary>
    public sealed class CharUnicodeCategory
    {
        public bool IsWhitespace { get; internal set; }
        public bool IsZeroWidthDiacritic { get; internal set; }
        public bool IsInvisibleFormatMark { get; internal set; }
    }

    public static partial class Unicode
    {
        private static readonly Lazy<Dictionary<string, int>> _standardGlyphsUnicode =
            new Lazy<Dictionary<string, int>>(() => FontData.ParseNameInt(StandardGlyphsUnicodeData, true));

        // Font-specific glyph names of the TeX fonts. Matched by PostScript name without the subset prefix.
        private sealed class FontSpecific
        {
            public Regex Pattern;
            public KeyValuePair<string, int>[] Names; // null: the ZapfDingbats list
        }

        private static readonly Lazy<FontSpecific[]> _fontSpecific = new Lazy<FontSpecific[]>(() => new[]
        {
            // The math symbol fonts draw the diamond and heart suits outlined.
            new FontSpecific
            {
                Pattern = new Regex(@"^(?:CMB?SY[0-9]+|LMMathSymbols[0-9]+-(?:Regular|Bold)|[pt]xb?sy)\z",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                Names = new[] { Kv("diamond", 0x2662), Kv("heart", 0x2661) },
            },
            new FontSpecific // \lozenge.
            {
                Pattern = new Regex(@"^(?:MSAM[0-9]+|[pt]xb?sya)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                Names = new[] { Kv("diamond", 0x2662) },
            },
            new FontSpecific
            {
                Pattern = new Regex(@"^MSBM[0-9]+\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                Names = new[]
                {
                    Kv("kappa", 0x03f0), // \varkappa.
                    Kv("gimel", 0x2137), // \gimel, instead of the Hebrew letter.
                },
            },
            // The ZapfDingbats glyph names (e.g. a1).
            new FontSpecific
            {
                Pattern = new Regex("Dingbats", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                Names = null,
            },
        });

        private static readonly Regex SubsetPrefix = new Regex("^[A-Z]{6}\\+", RegexOptions.CultureInvariant);

        private static readonly object CacheLock = new object();
        private static GlyphsUnicodeTextMap _glyphsUnicodeForText;
        private static readonly Dictionary<int, GlyphsUnicodeTextMap> FontSpecificForText = new Dictionary<int, GlyphsUnicodeTextMap>();
        private static readonly Dictionary<string, CharUnicodeCategory> CategoryCache = new Dictionary<string, CharUnicodeCategory>();

        private static KeyValuePair<string, int> Kv(string name, int value)
        {
            return new KeyValuePair<string, int>(name, value);
        }

        /// <summary>
        /// The glyph name to Unicode map to use when building a ToUnicode map, i.e. for the extracted text. It maps
        /// Private Use Area glyphs to standard code points and includes strings for glyphs that require several
        /// code points. Use <see cref="GlyphList.GetGlyphsUnicode"/> for font cmap lookups.
        /// </summary>
        /// <param name="fontName">The font name, including any subset prefix.</param>
        public static GlyphsUnicodeTextMap GetGlyphsUnicodeForText(string fontName = null)
        {
            lock (CacheLock)
            {
                if (_glyphsUnicodeForText == null)
                {
                    var map = new GlyphsUnicodeTextMap(GlyphList.GetGlyphsUnicode());
                    GlyphList.AddAMSGlyphsUnicode(map);
                    GlyphList.AddGlyphsUnicodeSequences(map);
                    foreach (var kv in _standardGlyphsUnicode.Value)
                    {
                        map.Set(kv.Key, kv.Value);
                    }
                    _glyphsUnicodeForText = map;
                }
                if (!string.IsNullOrEmpty(fontName))
                {
                    string name = SubsetPrefix.Replace(fontName, "", 1);
                    var specifics = _fontSpecific.Value;
                    for (int i = 0; i < specifics.Length; i++)
                    {
                        if (!specifics[i].Pattern.IsMatch(name)) continue;
                        GlyphsUnicodeTextMap cached;
                        if (!FontSpecificForText.TryGetValue(i, out cached))
                        {
                            cached = new GlyphsUnicodeTextMap(_glyphsUnicodeForText);
                            if (specifics[i].Names != null)
                            {
                                foreach (var kv in specifics[i].Names) cached.Set(kv.Key, kv.Value);
                            }
                            else
                            {
                                foreach (var kv in GlyphList.GetDingbatsGlyphsUnicode()) cached.Set(kv.Key, kv.Value);
                            }
                            FontSpecificForText[i] = cached;
                        }
                        return cached;
                    }
                }
                return _glyphsUnicodeForText;
            }
        }

        /// <summary>The string for a value of <see cref="GetGlyphsUnicodeForText"/> (<c>String.fromCodePoint</c>).</summary>
        public static string GlyphUnicodeToString(object unicode)
        {
            var s = unicode as string;
            if (s != null) return s;
            int cp = (int)unicode;
            if (cp < 0 || cp > 0x10ffff) throw new ArgumentOutOfRangeException("unicode", "Invalid code point " + cp);
            if (cp >= 0xd800 && cp <= 0xdfff) return ((char)cp).ToString();
            return char.ConvertFromUtf32(cp);
        }

        private static readonly Lazy<Dictionary<int, int>> _specialPuaSymbols = new Lazy<Dictionary<int, int>>(() =>
        {
            var glyphsUnicode = GlyphList.GetGlyphsUnicode();
            var t = new Dictionary<int, int>();
            foreach (var kv in _standardGlyphsUnicode.Value)
            {
                int key;
                if (glyphsUnicode.TryGetValue(kv.Key, out key)) t[key] = kv.Value;
            }
            return t;
        });

        public static int MapSpecialUnicodeValues(int code)
        {
            if (code >= 0xfff0 && code <= 0xffff)
            {
                // Specials unicode block.
                return 0;
            }
            if (code >= 0xf600 && code <= 0xf8ff)
            {
                int mapped;
                return _specialPuaSymbols.Value.TryGetValue(code, out mapped) ? mapped : code;
            }
            if (code == /* softhyphen = */ 0x00ad)
            {
                return 0x002d; // hyphen
            }
            return code;
        }

        /// <summary>The Unicode value of a glyph name, recovering uniXXXX/uXXXX{XX} names; -1 when unknown.</summary>
        public static int GetUnicodeForGlyph(string name, Dictionary<string, int> glyphsUnicodeMap)
        {
            int unicode;
            if (name != null && glyphsUnicodeMap.TryGetValue(name, out unicode))
            {
                return unicode;
            }
            if (string.IsNullOrEmpty(name))
            {
                return -1;
            }
            // Try to recover valid Unicode values from 'uniXXXX'/'uXXXX{XX}' glyphs.
            if (name[0] == 'u')
            {
                int nameLen = name.Length;
                string hexStr;

                if (nameLen == 7 && name[1] == 'n' && name[2] == 'i')
                {
                    // 'uniXXXX'
                    hexStr = name.Substring(3);
                }
                else if (nameLen >= 5 && nameLen <= 7)
                {
                    // 'uXXXX{XX}'
                    hexStr = name.Substring(1);
                }
                else
                {
                    return -1;
                }
                // Check for upper-case hexadecimal characters, to avoid false positives.
                if (IsUpperCase(hexStr) && TryParseHexPrefix(hexStr, out unicode))
                {
                    // Surrogates and values beyond U+10FFFF aren't valid characters.
                    if (unicode >= 0 && unicode <= 0x10ffff && (unicode < 0xd800 || unicode > 0xdfff))
                    {
                        return unicode;
                    }
                }
            }
            return -1;
        }

        // str === str.toUpperCase(). Lower-case letters without a simple upper-case mapping (e.g. U+00DF) expand
        // in JavaScript, so they make the string differ.
        private static bool IsUpperCase(string s)
        {
            if (s != s.ToUpperInvariant()) return false;
            foreach (char c in s)
            {
                if (c > '\u007f' && char.IsLower(c) && char.ToUpperInvariant(c) == c) return false;
            }
            return true;
        }

        // parseInt(str, 16): the longest valid hex prefix; fails (NaN) when there is none.
        private static bool TryParseHexPrefix(string s, out int value)
        {
            value = 0;
            int n = 0;
            long acc = 0;
            for (; n < s.Length; n++)
            {
                char c = s[n];
                int d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
                if (d < 0) break;
                acc = acc * 16 + d;
            }
            if (n == 0) return false;
            value = (int)acc;
            return true;
        }

        /// <summary>The OS/2 ulUnicodeRange bit position containing the value, or -1.</summary>
        public static int GetUnicodeRangeFor(int value, int lastPosition = -1)
        {
            // TODO (pdf.js): create a map range => position, sort the ranges and cache it.
            if (lastPosition != -1)
            {
                var range = UnicodeRangesData[lastPosition];
                for (int i = 0; i < range.Length; i += 2)
                {
                    if (value >= range[i] && value <= range[i + 1]) return lastPosition;
                }
            }
            for (int i = 0; i < UnicodeRangesData.Length; i++)
            {
                var range = UnicodeRangesData[i];
                for (int j = 0; j < range.Length; j += 2)
                {
                    if (value >= range[j] && value <= range[j + 1]) return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Classifies a string that is entirely whitespace (<c>\s</c>), non-spacing marks (Mn) or format marks (Cf)
        /// (pdf.js: <c>/^(?:(\s+)|(\p{Mn}+)|(\p{Cf}+))$/u</c>); all flags are false for any other string.
        /// </summary>
        public static CharUnicodeCategory GetCharUnicodeCategory(string ch)
        {
            lock (CacheLock)
            {
                CharUnicodeCategory cached;
                if (CategoryCache.TryGetValue(ch, out cached)) return cached;
                var category = new CharUnicodeCategory();
                if (ch.Length > 0)
                {
                    category.IsWhitespace = AllMatch(ch, 0);
                    category.IsZeroWidthDiacritic = !category.IsWhitespace && AllMatch(ch, 1);
                    category.IsInvisibleFormatMark = !category.IsWhitespace && !category.IsZeroWidthDiacritic && AllMatch(ch, 2);
                }
                CategoryCache[ch] = category;
                return category;
            }
        }

        // kind 0: \s, 1: \p{Mn}, 2: \p{Cf}
        private static bool AllMatch(string s, int kind)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (kind == 0)
                {
                    if (!FontData.IsJsWhiteSpace(c)) return false;
                    continue;
                }
                UnicodeCategory cat;
                if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
#if NET40 || NET45
                    return false;
#else
                    cat = CharUnicodeInfo.GetUnicodeCategory(s, i);
                    i++;
#endif
                }
                else
                {
                    cat = CharUnicodeInfo.GetUnicodeCategory(c);
                }
                if (cat != (kind == 1 ? UnicodeCategory.NonSpacingMark : UnicodeCategory.Format)) return false;
            }
            return true;
        }

        public static void ClearUnicodeCaches()
        {
            lock (CacheLock)
            {
                CategoryCache.Clear();
            }
        }
    }
}
