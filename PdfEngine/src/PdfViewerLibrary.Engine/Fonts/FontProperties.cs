// Font properties consumed and updated by the CFF and Type 1 font code. Mirrors the members of the pdf.js
// "properties" object that src/core/cff_parser.js, cff_font.js, type1_parser.js, type1_font.js and
// fonts_utils.js read or write (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>The subset of the pdf.js font "properties" object used by the CFF and Type 1 code.</summary>
    public class FontProperties : IType1MappingProperties
    {
        public FontProperties()
        {
            FontMatrix = new double[] { 0.001, 0, 0, 0.001, 0, 0 };
            Widths = new Dictionary<int, double>();
        }

        public string LoadedName { get; set; }

        /// <summary>Type 0 (CID-keyed) font.</summary>
        public bool Composite { get; set; }

        public CMap CMap { get; set; }

        /// <summary>The /CIDToGIDMap (CID to GID), when one is present and not the identity.</summary>
        public Dictionary<int, int> CidToGidMap { get; set; }

        /// <summary>FontDescriptor /FontBBox (null when absent).</summary>
        public double[] Bbox { get; set; }

        public double[] FontMatrix { get; set; }

        public double Ascent { get; set; }
        public double Descent { get; set; }
        public bool AscentScaled { get; set; }

        /// <summary>Code to width; an absent key is "undefined" in pdf.js.</summary>
        public Dictionary<int, double> Widths { get; set; }

        public int FirstChar { get; set; }
        public int LastChar { get; set; }

        /// <summary>/Length1 and /Length2 of an embedded Type 1 font file.</summary>
        public int Length1 { get; set; }
        public int Length2 { get; set; }

        /// <summary>The font program's own encoding, indexed by character code (null entries are holes).</summary>
        public string[] BuiltInEncoding { get; set; }

        public string BaseEncodingName { get; set; }
        public int Flags { get; set; }

        /// <summary>/Differences: character code to glyph name, in insertion order.</summary>
        public Dictionary<int, string> Differences { get; set; }

        IEnumerable<KeyValuePair<int, string>> IType1MappingProperties.Differences { get { return Differences; } }

        /// <summary>Type 1 Private dict values: <c>double</c>, or <c>double[]</c> for the array valued entries.</summary>
        public Dictionary<string, object> PrivateData { get; set; }

        // Members below are the rest of the pdf.js font "properties" object, set by FontLoader (PartialEvaluator
        // translateFont/extractDataStructures/extractWidths) and read by Font.

        public string Name { get; set; }

        /// <summary>The /Subtype of the font (or its descendant): Type1, TrueType, Type3, CIDFontType0, ...</summary>
        public string Type { get; set; }

        /// <summary>The /Subtype of the font file stream (Type1C, CIDFontType0C, OpenType).</summary>
        public string Subtype { get; set; }

        /// <summary>The embedded font program stream; null when absent.</summary>
        public BaseStream File { get; set; }

        /// <summary>FontFile, FontFile2 or FontFile3.</summary>
        public string FontFileN { get; set; }

        public bool IsType3Font { get; set; }
        public bool IsSimulatedFlags { get; set; }
        public bool Vertical { get; set; }
        public string CidEncoding { get; set; }
        public CidSystemInfo CidSystemInfo { get; set; }
        public double XHeight { get; set; }
        public double CapHeight { get; set; }
        public double ItalicAngle { get; set; }
        public bool FixedPitch { get; set; }

        public double DefaultWidth { get; set; }

        /// <summary>CID (or char code) to [w1y, vx, vy].</summary>
        public Dictionary<int, double[]> Vmetrics { get; set; }

        /// <summary>[w1y, vx, vy]; null for horizontal fonts.</summary>
        public double[] DefaultVMetrics { get; set; }

        /// <summary>The encoding used when the font dictionary names no usable base encoding; "" is unassigned.</summary>
        public string[] DefaultEncoding { get; set; }

        public bool HasEncoding { get; set; }
        public bool HasIncludedToUnicodeMap { get; set; }
        public IToUnicodeMap ToUnicode { get; set; }

        /// <summary>The characters of the glyph shapes of the encoding (simple fonts), used for the ToUnicode fallback.</summary>
        public CharCodeMap EncodingToUnicode { get; set; }

        public CharCodeMap FallbackToUnicode { get; set; }

        /// <summary>Glyph names of a TrueType post table, indexed by glyph id; null when none/invalid.</summary>
        public string[] GlyphNames { get; set; }

        public Dictionary<int, SeacEntry> SeacMap { get; set; }

        /// <summary>The font dictionary (the descendant CIDFont for a composite font).</summary>
        public Dict Dict { get; set; }
    }

    /// <summary>The /CIDSystemInfo of a CIDFont.</summary>
    public sealed class CidSystemInfo
    {
        public string Registry { get; set; }
        public string Ordering { get; set; }
        public object Supplement { get; set; }
    }

    /// <summary>pdf.js seacMap entry: a seac glyph drawn as a base glyph plus an accent glyph at an offset.</summary>
    public sealed class SeacEntry
    {
        public int BaseFontCharCode { get; set; }
        public int AccentFontCharCode { get; set; }

        /// <summary>[x, y] in text space units.</summary>
        public double[] AccentOffset { get; set; }
    }
}
