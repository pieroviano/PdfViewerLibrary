// Ported from pdf.js src/core/core_utils.js (getLookupTableFactory) and the generated-table helpers (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// pdf.js builds its font tables lazily with getLookupTableFactory(); here every table is a Lazy<T>
// built on first use from the compact data in the *.Generated.cs files (see tools/FontDataGen).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfViewerLibrary.Engine.Fonts
{
    internal static class FontData
    {
        public static string[] SplitNames(string packed)
        {
            return packed.Split(',');
        }

        // "name:value,name:value": value in decimal, or in hex when <paramref name="hex"/> is set.
        public static Dictionary<string, int> ParseNameInt(string packed, bool hex)
        {
            var map = new Dictionary<string, int>(1 << 12);
            if (packed.Length == 0) return map;
            var style = hex ? NumberStyles.AllowHexSpecifier : NumberStyles.Integer;
            foreach (var item in packed.Split(','))
            {
                int colon = item.LastIndexOf(':');
                map[item.Substring(0, colon)] = int.Parse(item.Substring(colon + 1), style, CultureInfo.InvariantCulture);
            }
            return map;
        }

        public static Dictionary<int, int> ParseIntInt(string packed)
        {
            var map = new Dictionary<int, int>();
            if (packed.Length == 0) return map;
            foreach (var item in packed.Split(','))
            {
                int colon = item.IndexOf(':');
                map[int.Parse(item.Substring(0, colon), CultureInfo.InvariantCulture)] =
                    int.Parse(item.Substring(colon + 1), CultureInfo.InvariantCulture);
            }
            return map;
        }

        // JavaScript's \s: WhiteSpace and LineTerminator of ECMAScript.
        public static bool IsJsWhiteSpace(char c)
        {
            switch (c)
            {
                case '\t': case '\n': case '\v': case '\f': case '\r': case ' ':
                case '\u00a0': case '\u1680': case '\u2028': case '\u2029': case '\u202f':
                case '\u205f': case '\u3000': case '\ufeff':
                    return true;
            }
            return c >= '\u2000' && c <= '\u200a';
        }
    }
}
