// Ported from pdf.js src/core/standard_fonts.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Name maps and glyph maps of the standard fonts. The data is generated (StandardFonts.Generated.cs);
// getGlyphMapForMacOrderedFonts is computed from the glyph list like in pdf.js. Returned tables are shared:
// do not modify them.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
    public static partial class StandardFonts
    {
        private static Dictionary<string, string> ToMap(string[] pairs)
        {
            var map = new Dictionary<string, string>(pairs.Length / 2);
            for (int i = 0; i < pairs.Length; i += 2) map[pairs[i]] = pairs[i + 1];
            return map;
        }

        private static readonly Lazy<Dictionary<string, string>> _stdFontMap =
            new Lazy<Dictionary<string, string>>(() => ToMap(StdFontMapData));

        private static readonly Lazy<Dictionary<string, string>> _nonStdFontMap =
            new Lazy<Dictionary<string, string>>(() => ToMap(NonStdFontMapData));

        private static readonly Lazy<HashSet<string>> _serifFonts =
            new Lazy<HashSet<string>>(() => new HashSet<string>(SerifFontsData));

        private static readonly Lazy<HashSet<string>> _symbolsFonts =
            new Lazy<HashSet<string>>(() => new HashSet<string>(SymbolsFontsData));

        private static readonly Lazy<Dictionary<int, int>> _glyphMapForStandardFonts =
            new Lazy<Dictionary<int, int>>(() => FontData.ParseIntInt(GlyphMapForStandardFontsData));

        private static readonly Lazy<Dictionary<int, int>> _supplementalTrebuchetMS =
            new Lazy<Dictionary<int, int>>(() => FontData.ParseIntInt(SupplementalGlyphMapForTrebuchetMSData));

        private static readonly Lazy<Dictionary<int, int>> _supplementalArialBlack =
            new Lazy<Dictionary<int, int>>(() => FontData.ParseIntInt(SupplementalGlyphMapForArialBlackData));

        private static readonly Lazy<Dictionary<int, int>> _supplementalCalibri =
            new Lazy<Dictionary<int, int>>(() => FontData.ParseIntInt(SupplementalGlyphMapForCalibriData));

        private static readonly Lazy<Dictionary<int, int>> _glyphMapForMacOrderedFonts = new Lazy<Dictionary<int, int>>(() =>
        {
            var glyphsUnicode = GlyphList.GetGlyphsUnicode();
            var ordering = FontsUtils.MacStandardGlyphOrdering;
            var t = new Dictionary<int, int>();
            t[2] = 10;
            for (int gid = 3; gid < ordering.Length; gid++)
            {
                int unicode;
                if (glyphsUnicode.TryGetValue(ordering[gid], out unicode)) t[gid] = unicode;
            }
            return t;
        });

        /// <summary>The standard 14 fonts and their aliases, to the standard font name.</summary>
        public static Dictionary<string, string> GetStdFontMap() { return _stdFontMap.Value; }

        /// <summary>Non-standard fonts that might be included as standard fonts without glyph data.</summary>
        public static Dictionary<string, string> GetNonStdFontMap() { return _nonStdFontMap.Value; }

        public static HashSet<string> GetSerifFonts() { return _serifFonts.Value; }

        public static HashSet<string> GetSymbolsFonts() { return _symbolsFonts.Value; }

        /// <summary>Glyph ids to Unicode for fonts following the Macintosh ordering (post table format 1).</summary>
        public static Dictionary<int, int> GetGlyphMapForMacOrderedFonts() { return _glyphMapForMacOrderedFonts.Value; }

        /// <summary>CID to Unicode for well-known standard fonts written by Ghostscript without a CIDToGIDMap.</summary>
        public static Dictionary<int, int> GetGlyphMapForStandardFonts() { return _glyphMapForStandardFonts.Value; }

        public static Dictionary<int, int> GetSupplementalGlyphMapForTrebuchetMS() { return _supplementalTrebuchetMS.Value; }

        public static Dictionary<int, int> GetSupplementalGlyphMapForArialBlack() { return _supplementalArialBlack.Value; }

        public static Dictionary<int, int> GetSupplementalGlyphMapForCalibri() { return _supplementalCalibri.Value; }

        /// <summary>The standard font name for a font name, or null when it is not a standard font alias.</summary>
        public static string GetStandardFontName(string name)
        {
            string fontName = FontsUtils.NormalizeFontName(name);
            string standard;
            return GetStdFontMap().TryGetValue(fontName, out standard) ? standard : null;
        }

        public static bool IsKnownFontName(string name)
        {
            string fontName = FontsUtils.NormalizeFontName(name);
            return GetStdFontMap().ContainsKey(fontName) ||
                   GetNonStdFontMap().ContainsKey(fontName) ||
                   GetSerifFonts().Contains(fontName) ||
                   GetSymbolsFonts().Contains(fontName);
        }
    }
}
