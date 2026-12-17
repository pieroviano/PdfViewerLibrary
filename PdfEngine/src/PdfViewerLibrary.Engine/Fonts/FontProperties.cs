// Font properties consumed and updated by the CFF and Type 1 font code. Mirrors the members of the pdf.js
// "properties" object that src/core/cff_parser.js, cff_font.js, type1_parser.js, type1_font.js and
// fonts_utils.js read or write (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>CMap view needed to map CIDs back to character codes (pdf.js <c>CMap.charCodeOf</c>).</summary>
    public interface ICharCodeMap
    {
        /// <summary>The character code for <paramref name="cid"/>, or -1.</summary>
        int CharCodeOf(int cid);
    }

    /// <summary>PDF font descriptor flags (pdf.js <c>FontFlags</c>).</summary>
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

    /// <summary>The subset of the pdf.js font "properties" object used by the CFF and Type 1 code.</summary>
    public class FontProperties
    {
        public FontProperties()
        {
            FontMatrix = new double[] { 0.001, 0, 0, 0.001, 0, 0 };
            Widths = new Dictionary<int, double>();
        }

        public string LoadedName { get; set; }

        /// <summary>Type 0 (CID-keyed) font.</summary>
        public bool Composite { get; set; }

        public ICharCodeMap CMap { get; set; }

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

        /// <summary>Type 1 Private dict values: <c>double</c>, or <c>double[]</c> for the array valued entries.</summary>
        public Dictionary<string, object> PrivateData { get; set; }
    }
}
