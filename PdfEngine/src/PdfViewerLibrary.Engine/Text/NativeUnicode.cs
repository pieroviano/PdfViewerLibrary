// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: the rules were derived empirically from the recorded
// output of the engine being replaced (corpus reference outputs); no third-party source was used. See corpus/TEXT-LAYOUT.md.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>
    /// Maps the Unicode text pdf.js derives for a glyph to the text the reference output reports. The reference engine is
    /// stricter than pdf.js: it has no fallback for fonts without a usable text mapping and drops those glyphs (they
    /// still advance), and it names a few Symbol pieces with the Adobe private use code points.
    /// </summary>
    public static class NativeUnicode
    {
        private static HashSet<string> _knownNames;

        /// <summary>The mapping function for <see cref="TextContentOptions.GlyphUnicode"/>.</summary>
        public static string Map(TranslatedFont translated, Glyph glyph)
        {
            string unicode = glyph.Unicode;
            if (translated == null || unicode == null) return unicode;
            Font font = translated.Font as Font;
            if (font == null) return unicode;

            if (font.IsType3Font)
            {
                // Evidence: Differences names square/triangle/rect/fontinside give no text; /gNN names do.
                string name = glyph.OperatorListId as string;
                if (name == null || IsKnownGlyphName(name)) return unicode;
                return string.Empty;
            }

            if (font.Composite)
            {
                Dict dict = translated.Dict;
                Name st = dict != null ? dict.Get("Subtype") as Name : null;
                string subtype = st != null ? st.Value : null;
                // No /ToUnicode: neither Identity-H CID fonts nor the CJK collections give text (embedded or not).
                if (subtype == "Type0" && dict.GetRaw("ToUnicode") == null) return string.Empty;
                return unicode;
            }

            // Symbol pieces: the reference reports the Adobe private use code points of the glyph names.
            if (unicode.Length == 1)
            {
                int pua = SymbolPieceToPrivateUse(unicode[0]);
                if (pua != 0) return ((char)pua).ToString();
            }
            return unicode;
        }

        private static bool IsKnownGlyphName(string name)
        {
            if (name.Length > 1 && name[0] == 'g')
            {
                bool digits = true;
                for (int i = 1; i < name.Length; i++) if (name[i] < '0' || name[i] > '9') { digits = false; break; }
                if (digits) return true;
            }
            HashSet<string> known = _knownNames;
            if (known == null)
            {
                known = new HashSet<string>(StringComparer.Ordinal);
                foreach (string enc in new[] { "StandardEncoding", "WinAnsiEncoding", "MacRomanEncoding", "SymbolSetEncoding", "ZapfDingbatsEncoding", "ExpertEncoding", "MacExpertEncoding" })
                {
                    string[] names = Encodings.GetEncoding(enc);
                    if (names != null) foreach (string n in names) if (!string.IsNullOrEmpty(n)) known.Add(n);
                }
                _knownNames = known;
            }
            return known.Contains(name);
        }

        // Adobe Symbol private use area (F8E5..F8FE) for the bracket and radical pieces of Unicode 239B..23AE.
        // Confirmed by the corpus: U+23A8 -> U+F8F2 and U+23A9 -> U+F8F3 (issue2833); the others follow the same list.
        private static int SymbolPieceToPrivateUse(char c)
        {
            switch (c)
            {
                case '\u239B': return 0xF8EB; case '\u239C': return 0xF8EC; case '\u239D': return 0xF8ED;
                case '\u239E': return 0xF8F6; case '\u239F': return 0xF8F7; case '\u23A0': return 0xF8F8;
                case '\u23A1': return 0xF8EE; case '\u23A2': return 0xF8EF; case '\u23A3': return 0xF8F0;
                case '\u23A4': return 0xF8F9; case '\u23A5': return 0xF8FA; case '\u23A6': return 0xF8FB;
                case '\u23A7': return 0xF8F1; case '\u23A8': return 0xF8F2; case '\u23A9': return 0xF8F3;
                case '\u23AA': return 0xF8F4; case '\u23AB': return 0xF8FC; case '\u23AC': return 0xF8FD;
                case '\u23AD': return 0xF8FE; case '\u23AE': return 0xF8F5;
                default: return 0;
            }
        }
    }
}
