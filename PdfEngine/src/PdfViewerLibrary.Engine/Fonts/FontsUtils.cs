// Ported from pdf.js src/core/fonts_utils.js (SEAC_ANALYSIS_ENABLED, type1FontGlyphMapping, buildMapping,
// recoverGlyphName hook) and src/core/encodings.js (getEncoding)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    public static class FontsUtils
    {
        /// <summary>
        /// When true, glyphs using seac (and seac style endchar) are truncated and the base and accent glyph ids
        /// are stored instead, to be drawn individually.
        /// </summary>
        public const bool SeacAnalysisEnabled = true;

        /// <summary>
        /// Hook for pdf.js <c>recoverGlyphName</c> (glyph names such as "uniXXXX" mapped back to a standard glyph
        /// list name); needs the Adobe glyph list, which is outside this component. Receives the glyph name and
        /// returns the recovered name, or the same name when it cannot be recovered. Null means no recovery.
        /// </summary>
        public static Func<string, string> GlyphNameRecovery { get; set; }

        /// <summary>pdf.js <c>getEncoding</c>: a predefined base encoding by name, or null.</summary>
        public static string[] GetEncoding(string encodingName)
        {
            switch (encodingName)
            {
                case "WinAnsiEncoding": return CffTables.WinAnsiEncoding;
                case "StandardEncoding": return CffTables.StandardEncoding;
                case "MacRomanEncoding": return CffTables.MacRomanEncoding;
                case "SymbolSetEncoding": return CffTables.SymbolSetEncoding;
                case "ZapfDingbatsEncoding": return CffTables.ZapfDingbatsEncoding;
                case "ExpertEncoding": return CffTables.ExpertEncoding;
                case "MacExpertEncoding": return CffTables.MacExpertEncoding;
                default: return null;
            }
        }

        private static Dictionary<int, int> BuildMapping(string[] baseEncoding, IList<string> glyphNames)
        {
            var map = new Dictionary<int, int>();
            int length = baseEncoding.Length;
            for (int charCode = 0; charCode < length; charCode++)
            {
                int glyphId = glyphNames.IndexOf(baseEncoding[charCode]);
                map[charCode] = glyphId >= 0 ? glyphId : 0;
            }
            return map;
        }

        /// <summary>
        /// Shared logic for building a char code to glyph id mapping for Type 1 and simple CFF fonts
        /// (section 9.6.6.2 of the PDF specification).
        /// </summary>
        /// <param name="builtInEncoding">The encoding contained in the font data (char code to glyph id), may be null.</param>
        /// <param name="glyphNames">Glyph names indexed by glyph id.</param>
        public static Dictionary<int, int> Type1FontGlyphMapping(FontProperties properties, Dictionary<int, int> builtInEncoding, IList<string> glyphNames)
        {
            Dictionary<int, int> charCodeToGlyphId = null;
            string[] baseEncoding = properties.BaseEncodingName != null ? GetEncoding(properties.BaseEncodingName) : null;

            if (baseEncoding != null)
            {
                // If a valid base encoding name was used, the mapping is initialized with that.
                charCodeToGlyphId = BuildMapping(baseEncoding, glyphNames);
            }
            else if ((properties.Flags & FontFlags.Symbolic) != 0)
            {
                // For a symbolic font the encoding should be the font's built-in encoding.
                charCodeToGlyphId = new Dictionary<int, int>();
                if (builtInEncoding != null)
                {
                    var codes = new List<int>(builtInEncoding.Keys);
                    codes.Sort();
                    foreach (int charCode in codes) charCodeToGlyphId[charCode] = builtInEncoding[charCode];
                }
            }
            else
            {
                // For non-symbolic fonts that don't have a base encoding the standard encoding should be used.
                charCodeToGlyphId = BuildMapping(CffTables.StandardEncoding, glyphNames);
            }

            // Lastly, merge in the differences.
            if (properties.Differences != null)
            {
                foreach (KeyValuePair<int, string> diff in properties.Differences)
                {
                    int glyphId = glyphNames.IndexOf(diff.Value);
                    if (glyphId == -1 && GlyphNameRecovery != null && diff.Value != null)
                    {
                        string standardGlyphName = GlyphNameRecovery(diff.Value);
                        if (standardGlyphName != diff.Value) glyphId = glyphNames.IndexOf(standardGlyphName);
                    }
                    charCodeToGlyphId[diff.Key] = glyphId >= 0 ? glyphId : 0;
                }
            }
            return charCodeToGlyphId;
        }
    }
}
