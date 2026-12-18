// Small JavaScript-semantics helpers used by the font model (pdf.js fonts.js and evaluator.js)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Fonts
{
    internal static class FontHelpers
    {
        /// <summary>JS <c>String.fromCodePoint</c> for a single value (lone surrogates are allowed, like in JS).</summary>
        public static string FromCodePoint(int cp)
        {
            if (cp < 0 || cp > 0x10ffff) throw new ArgumentOutOfRangeException("cp", "Invalid code point " + cp);
            if (cp < 0x10000) return ((char)cp).ToString();
            return char.ConvertFromUtf32(cp);
        }

        /// <summary>JS <c>String.fromCodePoint(...values)</c>.</summary>
        public static string FromCodePoints(IList<int> values)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < values.Count; i++) sb.Append(FromCodePoint(values[i]));
            return sb.ToString();
        }

        /// <summary>JS <c>String.fromCharCode(code)</c> (the code is taken modulo 0x10000).</summary>
        public static string FromCharCode(int code)
        {
            return ((char)(code & 0xffff)).ToString();
        }

        /// <summary>JS <c>str.codePointAt(index)</c>.</summary>
        public static int CodePointAt(string str, int index)
        {
            char c = str[index];
            if (char.IsHighSurrogate(c) && index + 1 < str.Length && char.IsLowSurrogate(str[index + 1]))
            {
                return char.ConvertToUtf32(c, str[index + 1]);
            }
            return c;
        }

        /// <summary>The entry of an encoding for a char code, or null when the code is outside the array.</summary>
        public static string EncodingName(string[] encoding, int charCode)
        {
            return encoding != null && charCode >= 0 && charCode < encoding.Length ? encoding[charCode] : null;
        }

        /// <summary>JS <c>differences.get(code) || encoding[code]</c> (an empty string counts as missing).</summary>
        public static string DifferenceOrEncoding(Dictionary<int, string> differences, string[] encoding, int charCode)
        {
            string name;
            if (differences != null && differences.TryGetValue(charCode, out name) && !string.IsNullOrEmpty(name)) return name;
            return EncodingName(encoding, charCode);
        }

        /// <summary>
        /// pdf.js getUnicodeForGlyph for the text map, whose values are code points (int) or strings; -1 (int) when
        /// the glyph is unknown.
        /// </summary>
        public static object GetUnicodeForGlyph(string name, GlyphsUnicodeTextMap map)
        {
            if (name != null)
            {
                object v = map[name];
                if (v != null) return v;
            }
            return Unicode.GetUnicodeForGlyph(name, EmptyGlyphMap);
        }

        private static readonly Dictionary<string, int> EmptyGlyphMap = new Dictionary<string, int>();

        /// <summary>The Unicode of a glyph name, ignoring its suffix (e.g. "a.sc"); -1 (int) when unknown.</summary>
        public static object GetUnicodeForGlyphBaseName(string glyphName, GlyphsUnicodeTextMap map)
        {
            string baseName = glyphName == null ? null : glyphName.Split('.')[0];
            return GetUnicodeForGlyph(baseName, map);
        }

        public static bool IsMinusOne(object o)
        {
            return o is int && (int)o == -1;
        }

        public static bool IsZero(object o)
        {
            return o is int && (int)o == 0;
        }

        /// <summary>JS <c>parseInt(s, 16)</c>; NaN when there is no hex prefix.</summary>
        public static double ParseHex(string s)
        {
            if (s == null) return double.NaN;
            int i = 0;
            while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\ufeff')) i++;
            bool negative = false;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
            {
                negative = s[i] == '-';
                i++;
            }
            if (i + 1 < s.Length && s[i] == '0' && (s[i + 1] == 'x' || s[i + 1] == 'X')) i += 2;
            int digits = 0;
            double acc = 0;
            for (; i < s.Length; i++)
            {
                char c = s[i];
                int d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
                if (d < 0) break;
                acc = acc * 16 + d;
                digits++;
            }
            if (digits == 0) return double.NaN;
            return negative ? -acc : acc;
        }

        private static readonly Regex DecimalNumber = new Regex(@"^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$", RegexOptions.CultureInvariant);

        /// <summary>JS <c>Number(str)</c> (the unary plus) for short strings; NaN when the string is not a number.</summary>
        public static double ToNumber(string s)
        {
            if (s == null) return double.NaN;
            s = s.Trim(' ', '\t', '\r', '\n', '\f', '\v', '\u00a0', '\ufeff');
            if (s.Length == 0) return 0;
            if (DecimalNumber.IsMatch(s))
            {
                double d;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
            }
            if (s.Length > 2 && s[0] == '0')
            {
                int radix = s[1] == 'x' || s[1] == 'X' ? 16 : s[1] == 'o' || s[1] == 'O' ? 8 : s[1] == 'b' || s[1] == 'B' ? 2 : 0;
                if (radix != 0)
                {
                    double acc = 0;
                    for (int i = 2; i < s.Length; i++)
                    {
                        char c = s[i];
                        int d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1;
                        if (d < 0 || d >= radix) return double.NaN;
                        acc = acc * radix + d;
                    }
                    return acc;
                }
            }
            if (s == "Infinity" || s == "+Infinity") return double.PositiveInfinity;
            if (s == "-Infinity") return double.NegativeInfinity;
            return double.NaN;
        }

        private static readonly Regex LineBreaks = new Regex("[\n\v\f\r\u0085\u2028\u2029]+", RegexOptions.CultureInvariant);

        /// <summary>Splits on line terminators and rejoins with a space, dropping empty parts.</summary>
        public static string CollapseLineBreaks(string unicode)
        {
            string[] parts = LineBreaks.Split(unicode);
            var kept = new List<string>();
            foreach (string p in parts) if (p.Length > 0) kept.Add(p);
            return string.Join(" ", kept.ToArray());
        }
    }
}
