// Ported from pdf.js src/core/fonts_utils.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Tables (MacStandardGlyphOrdering, vertical forms) are generated into FontsUtils.Generated.cs.
// compileType3Glyph returns pdf.js' [OPS.rawFillPath, [path], bbox] as a Type3GlyphPath; the DOMMatrix
// (scale(1/width, -1/height) then translate(0, -height)) is replaced by its closed form.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Font descriptor /Flags bits.</summary>
    public static class FontFlags
    {
        public const int FixedPitch = 1;
        public const int Serif = 2;
        public const int Symbolic = 4;
        public const int Script = 8;
        public const int Nonsymbolic = 32;
        public const int Italic = 64;
        public const int AllCap = 65536;
        public const int SmallCap = 131072;
        public const int ForceBold = 262144;
    }

    /// <summary>The parts of the font properties that <see cref="FontsUtils.Type1FontGlyphMapping"/> reads.</summary>
    public interface IType1MappingProperties
    {
        string BaseEncodingName { get; }

        int Flags { get; }

        /// <summary>Char code to glyph name differences, in order; may be null.</summary>
        IEnumerable<KeyValuePair<int, string>> Differences { get; }
    }

    /// <summary>A compiled Type3 glyph: a filled path (pdf.js OPS.rawFillPath) and its bounding box.</summary>
    public sealed class Type3GlyphPath
    {
        /// <summary>pdf.js OPS.rawFillPath.</summary>
        public const int RawFillPath = 94;

        /// <summary>DrawOPS.moveTo = 0, lineTo = 1 followed by two coordinates each.</summary>
        public float[] Path;

        /// <summary>[0, 0, width, height].</summary>
        public float[] BBox;
    }

    public static partial class FontsUtils
    {
        // Accented characters have issues on Windows and Linux. When this flag is enabled glyphs that use seac and
        // seac style endchar operators are truncated and we instead just store the glyph id's of the base glyph and
        // its accent to be drawn individually.
        public const bool SeacAnalysisEnabled = true;

        private const int DrawMoveTo = 0;
        private const int DrawLineTo = 1;

        private static readonly Lazy<string[]> _macStandardGlyphOrdering =
            new Lazy<string[]>(() => FontData.SplitNames(MacStandardGlyphOrderingData));

        private static readonly Lazy<Dictionary<int, int>> _verticalPresentationForm =
            new Lazy<Dictionary<int, int>>(() => FontData.ParseIntInt(VerticalPresentationFormData));

        private static readonly Lazy<HashSet<int>> _verticalRotatedChars =
            new Lazy<HashSet<int>>(() => new HashSet<int>(VerticalRotatedCharsData));

        /// <summary>Glyph names of the Macintosh standard glyph ordering (post table format 1), by glyph id.</summary>
        public static string[] MacStandardGlyphOrdering { get { return _macStandardGlyphOrdering.Value; } }

        /// <summary>Code point to its vertical presentation form.</summary>
        public static Dictionary<int, int> GetVerticalPresentationForm() { return _verticalPresentationForm.Value; }

        /// <summary>Rotation fallbacks for characters without encoded vertical forms.</summary>
        public static HashSet<int> VerticalRotatedChars { get { return _verticalRotatedChars.Value; } }

        /// <summary>
        /// Some bad PDF generators, e.g. Scribus PDF, include glyph names in a 'uniXXXX' format; attempts to
        /// recover proper ones.
        /// </summary>
        public static string RecoverGlyphName(string name, Dictionary<string, int> glyphsUnicodeMap)
        {
            if (name != null && glyphsUnicodeMap.ContainsKey(name))
            {
                return name;
            }
            // The glyph name is non-standard, trying to recover.
            int unicode = Unicode.GetUnicodeForGlyph(name, glyphsUnicodeMap);
            if (unicode != -1)
            {
                foreach (var kv in glyphsUnicodeMap)
                {
                    if (kv.Value == unicode) return kv.Key;
                }
            }
            PdfLog.Information("Unable to recover a standard glyph name for: " + name);
            return name;
        }

        private static Dictionary<int, int> BuildMapping(string[] baseEncoding, IList<string> glyphNames)
        {
            var map = new Dictionary<int, int>();
            for (int charCode = 0; charCode < baseEncoding.Length; charCode++)
            {
                int glyphId = glyphNames.IndexOf(baseEncoding[charCode]);
                map[charCode] = glyphId >= 0 ? glyphId : /* notdef = */ 0;
            }
            return map;
        }

        /// <summary>
        /// Shared logic for building a char code to glyph id mapping for Type1 and simple CFF fonts
        /// (section 9.6.6.2 of the spec).
        /// </summary>
        /// <param name="properties">Font properties.</param>
        /// <param name="builtInEncoding">The encoding contained within the actual font data (char code to glyph id).</param>
        /// <param name="glyphNames">Glyph names where the index is the glyph ID.</param>
        public static Dictionary<int, int> Type1FontGlyphMapping(IType1MappingProperties properties,
            IDictionary<int, int> builtInEncoding, IList<string> glyphNames)
        {
            Dictionary<int, int> charCodeToGlyphId;
            Dictionary<string, int> glyphsUnicodeMap = null;

            if (!string.IsNullOrEmpty(properties.BaseEncodingName))
            {
                // If a valid base encoding name was used, the mapping is initialized with that.
                charCodeToGlyphId = BuildMapping(Encodings.GetEncoding(properties.BaseEncodingName), glyphNames);
            }
            else if ((properties.Flags & FontFlags.Symbolic) != 0)
            {
                // For a symbolic font the encoding should be the fonts built-in encoding.
                charCodeToGlyphId = new Dictionary<int, int>();
                if (builtInEncoding != null)
                {
                    foreach (var kv in builtInEncoding) charCodeToGlyphId[kv.Key] = kv.Value;
                }
            }
            else
            {
                // For non-symbolic fonts that don't have a base encoding the standard encoding should be used.
                charCodeToGlyphId = BuildMapping(Encodings.StandardEncoding, glyphNames);
            }

            // Lastly, merge in the differences.
            if (properties.Differences != null)
            {
                foreach (var diff in properties.Differences)
                {
                    int glyphId = glyphNames.IndexOf(diff.Value);

                    if (glyphId == -1)
                    {
                        if (glyphsUnicodeMap == null) glyphsUnicodeMap = GlyphList.GetGlyphsUnicode();

                        string standardGlyphName = RecoverGlyphName(diff.Value, glyphsUnicodeMap);
                        if (standardGlyphName != diff.Value)
                        {
                            glyphId = glyphNames.IndexOf(standardGlyphName);
                        }
                    }
                    charCodeToGlyphId[diff.Key] = glyphId >= 0 ? glyphId : /* notdef = */ 0;
                }
            }
            return charCodeToGlyphId;
        }

        /// <summary>Replaces "," and "_" by "-" and removes whitespace.</summary>
        public static string NormalizeFontName(string name)
        {
            var sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (c == ',' || c == '_') sb.Append('-');
                else if (!FontData.IsJsWhiteSpace(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        // To disable Type3 compilation, set the value to -1.
        private const int MaxSizeToCompile = 1000;

        private static readonly byte[] PointTypes = { 0, 2, 4, 0, 1, 0, 5, 4, 8, 10, 0, 8, 0, 2, 1, 0 };

        /// <summary>
        /// Compiles a Type3 glyph mask (bit-packed, one bit per pixel, rows padded to bytes; 1 = painted) to the
        /// outlines of the painted area, in the unit square. Returns null when the glyph is too big or complex.
        /// </summary>
        public static Type3GlyphPath CompileType3Glyph(byte[] img, int width, int height)
        {
            if (width > MaxSizeToCompile || height > MaxSizeToCompile || width <= 0 || height <= 0)
            {
                return null;
            }

            const int PointToProcessLimit = 1000;

            int width1 = width + 1;
            var points = new byte[width1 * (height + 1)];
            int i, j, j0;

            // decodes bit-packed mask data
            int lineSize = (width + 7) & ~7;
            var data = new byte[lineSize * height];
            int pos = 0;
            foreach (byte elem in img)
            {
                int mask = 128;
                while (mask > 0)
                {
                    if (pos < data.Length) data[pos] = (elem & mask) != 0 ? (byte)0 : (byte)255;
                    pos++;
                    mask >>= 1;
                }
            }

            // finding interesting points: every point is located between mask pixels, so there will be points of
            // the (width + 1)x(height + 1) grid. Every point will have flags assigned based on neighboring mask pixels:
            //   4 | 8
            //   --P--
            //   2 | 1
            // We are interested only in points with the flags:
            //   - outside corners: 1, 2, 4, 8;
            //   - inside corners: 7, 11, 13, 14;
            //   - and, intersections: 5, 10.
            int count = 0;
            pos = 0;
            if (data[pos] != 0)
            {
                points[0] = 1;
                ++count;
            }
            for (j = 1; j < width; j++)
            {
                if (data[pos] != data[pos + 1])
                {
                    points[j] = data[pos] != 0 ? (byte)2 : (byte)1;
                    ++count;
                }
                pos++;
            }
            if (data[pos] != 0)
            {
                points[j] = 2;
                ++count;
            }
            for (i = 1; i < height; i++)
            {
                pos = i * lineSize;
                j0 = i * width1;
                if (data[pos - lineSize] != data[pos])
                {
                    points[j0] = data[pos] != 0 ? (byte)1 : (byte)8;
                    ++count;
                }
                // 'sum' is the position of the current pixel configuration in the 'TYPES' array (in order 8-1-2-4,
                // so we can use '>>2' to shift the column).
                int sum = (data[pos] != 0 ? 4 : 0) + (data[pos - lineSize] != 0 ? 8 : 0);
                for (j = 1; j < width; j++)
                {
                    sum = (sum >> 2) + (data[pos + 1] != 0 ? 4 : 0) + (data[pos - lineSize + 1] != 0 ? 8 : 0);
                    if (PointTypes[sum] != 0)
                    {
                        points[j0 + j] = PointTypes[sum];
                        ++count;
                    }
                    pos++;
                }
                if (data[pos - lineSize] != data[pos])
                {
                    points[j0 + j] = data[pos] != 0 ? (byte)2 : (byte)4;
                    ++count;
                }

                if (count > PointToProcessLimit)
                {
                    return null;
                }
            }

            pos = lineSize * (height - 1);
            j0 = i * width1;
            if (data[pos] != 0)
            {
                points[j0] = 8;
                ++count;
            }
            for (j = 1; j < width; j++)
            {
                if (data[pos] != data[pos + 1])
                {
                    points[j0 + j] = data[pos] != 0 ? (byte)4 : (byte)8;
                    ++count;
                }
                pos++;
            }
            if (data[pos] != 0)
            {
                points[j0 + j] = 4;
                ++count;
            }
            if (count > PointToProcessLimit)
            {
                return null;
            }

            // building outlines
            var steps = new[] { 0, width1, -1, 0, -width1, 0, 0, 0, 1 };
            var pathBuf = new List<float>();

            // the path shall be painted in [0..1]x[0..1] space: DOMMatrix().scaleSelf(1 / width, -1 / height)
            // .translateSelf(0, -height) is a = 1 / width, d = -1 / height, f = 1, b = c = e = 0.
            double a = 1.0 / width, b = 0, c = 0, d = -1.0 / height, e = 0, f = 1;

            for (i = 0; count != 0 && i <= height; i++)
            {
                int p = i * width1;
                int end = p + width;
                while (p < end && points[p] == 0)
                {
                    p++;
                }
                if (p == end)
                {
                    continue;
                }
                int x = p % width1;
                int y = i;
                pathBuf.Add(DrawMoveTo);
                pathBuf.Add((float)(a * x + c * y + e));
                pathBuf.Add((float)(b * x + d * y + f));

                int p0 = p;
                int type = points[p];
                do
                {
                    int step = steps[type];
                    do
                    {
                        p += step;
                    } while (points[p] == 0);

                    int pp = points[p];
                    if (pp != 5 && pp != 10)
                    {
                        // set new direction
                        type = pp;
                        // delete mark
                        points[p] = 0;
                    }
                    else
                    {
                        // type is 5 or 10, ie, a crossing
                        // set new direction
                        type = pp & ((0x33 * type) >> 4);
                        // set new type for "future hit"
                        points[p] = (byte)(points[p] & ((type >> 2) | (type << 2)));
                    }
                    x = p % width1;
                    y = p / width1;
                    pathBuf.Add(DrawLineTo);
                    pathBuf.Add((float)(a * x + c * y + e));
                    pathBuf.Add((float)(b * x + d * y + f));

                    if (points[p] == 0)
                    {
                        --count;
                    }
                } while (p0 != p);
                --i;
            }

            return new Type3GlyphPath
            {
                Path = pathBuf.ToArray(),
                BBox = new float[] { 0, 0, width, height },
            };
        }
    }
}
