// Ported from pdf.js src/core/type1_font.js (Type1Font) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>
    /// A Type 1 font program (FontFile; also CIDFontType 0 in CID-keyed Type 1 format) converted to a CFF with Type 2
    /// charstrings: the converted glyphs are in <see cref="Charstrings"/> and the compiled CFF bytes in <see cref="Data"/>.
    /// </summary>
    public class Type1Font
    {
        private static readonly Regex CidFontTypeRe = new Regex(@"/CIDFontType\s+0\b", RegexOptions.CultureInvariant);

        private int _rawFileLength;

        /// <summary><see cref="Wrap"/> always compiles the CFF data.</summary>
        public bool IsCompiled = true;

        /// <summary>The glyphs (without .notdef, which is glyph 0 of the compiled font), in glyph id order minus one.</summary>
        public List<Type1Glyph> Charstrings;

        /// <summary>The compiled CFF data.</summary>
        public byte[] Data;

        /// <summary>Glyph id (offset by one for .notdef) to (adx, ady, bchar, achar) for glyphs built with seac.</summary>
        public Dictionary<int, double[]> Seacs;

        private struct Block
        {
            public bool Found;
            public int Length;
        }

        private static Block FindBlock(byte[] streamBytes, byte[] signature, int startIndex)
        {
            int streamBytesLength = streamBytes.Length;
            int signatureLength = signature.Length;
            int scanLength = streamBytesLength - signatureLength;

            int i = startIndex;
            bool found = false;
            while (i < scanLength)
            {
                int j = 0;
                while (j < signatureLength && i + j >= 0 && streamBytes[i + j] == signature[j]) j++;
                if (j >= signatureLength)
                {
                    // `signature` found, skip over whitespace.
                    i += j;
                    while (i < streamBytesLength && CoreUtils.IsWhiteSpace(streamBytes[i])) i++;
                    found = true;
                    break;
                }
                i++;
            }
            return new Block { Found = found, Length = i };
        }

        private sealed class BlockResult
        {
            public BaseStream Stream;
            public int Length;
        }

        private static BlockResult GetHeaderBlock(BaseStream stream, int suggestedLength)
        {
            byte[] eexecSignature = { 0x65, 0x65, 0x78, 0x65, 0x63 };

            int streamStartPos = stream.Pos; // Save the initial stream position.
            byte[] headerBytes = null;
            int headerBytesLength = -1;
            try
            {
                headerBytes = stream.GetBytes(suggestedLength);
                headerBytesLength = headerBytes.Length;
            }
            catch (Exception)
            {
                // Ignore errors if the `suggestedLength` is huge enough that an array cannot hold the result of
                // `getBytes`, and fallback to simply checking the entire stream (fixes issue3928.pdf).
            }

            if (headerBytesLength == suggestedLength)
            {
                // Most of the time `suggestedLength` is correct, so to speed things up we initially only check the last few
                // bytes to see if the header was found. Otherwise we (potentially) check the entire stream to prevent
                // errors in `Type1Parser` (fixes issue5686.pdf).
                Block block = FindBlock(headerBytes, eexecSignature, suggestedLength - 2 * eexecSignature.Length);

                if (block.Found && block.Length == suggestedLength)
                {
                    return new BlockResult { Stream = new Core.Stream(headerBytes), Length = suggestedLength };
                }
            }
            PdfLog.Warn("Invalid \"Length1\" property in Type1 font -- trying to recover.");
            stream.Pos = streamStartPos; // Reset the stream position.

            const int scanBlockLength = 2048;
            int actualLength = 0;
            while (true)
            {
                byte[] scanBytes = stream.PeekBytes(scanBlockLength);
                Block block = FindBlock(scanBytes, eexecSignature, 0);

                if (block.Length == 0) break;
                stream.Pos += block.Length; // Update the stream position.

                if (block.Found)
                {
                    actualLength = stream.Pos - streamStartPos;
                    break;
                }
            }
            stream.Pos = streamStartPos; // Reset the stream position.

            if (actualLength != 0)
            {
                return new BlockResult { Stream = new Core.Stream(stream.GetBytes(actualLength)), Length = actualLength };
            }
            PdfLog.Warn("Unable to recover \"Length1\" property in Type1 font -- using as is.");
            return new BlockResult { Stream = new Core.Stream(stream.GetBytes(suggestedLength)), Length = suggestedLength };
        }

        private static BlockResult GetEexecBlock(BaseStream stream, int suggestedLength)
        {
            // We should ideally parse the eexec block to ensure that `suggestedLength` is correct, so we don't truncate the
            // block data if it's too small. However, this would also require checking if the fixed-content portion exists
            // (using the 'Length3' property), and ensuring that it's valid.
            //
            // Given that `suggestedLength` almost always is correct, all the validation would require a great deal of
            // unnecessary parsing for most fonts. To save time, we always fetch the entire stream instead, which also avoid
            // issues if `suggestedLength` is huge (see comment in `getHeaderBlock`).
            //
            // NOTE: This means that the function can include the fixed-content portion in the returned eexec block. In
            // practice this does *not* seem to matter, since `Type1Parser.ExtractFontProgram` will skip over any non-commands.
            byte[] eexecBytes = stream.GetBytes();
            if (eexecBytes.Length == 0) throw new FormatError("getEexecBlock - no font program found.");
            return new BlockResult { Stream = new Core.Stream(eexecBytes), Length = eexecBytes.Length };
        }

        /// <summary>
        /// Detects the CID-keyed Type 1 format (Adobe TechNote 5014, CIDFontType 0). The caller must additionally check
        /// <see cref="FontProperties.Composite"/>, since only composite fonts are wrapped as CIDFontType0 in PDF.
        /// </summary>
        private static bool IsCidKeyedType1File(BaseStream file)
        {
            byte[] sample = file.PeekBytes(2048);
            if (sample.Length < 2 || sample[0] != 0x25 || sample[1] != 0x21) return false;
            string text = CoreUtils.BytesToString(sample);
            return text.Contains("Resource-CIDFont") || CidFontTypeRe.IsMatch(text);
        }

        /// <param name="name">The font name used as the CFF name.</param>
        /// <param name="file">The font file stream (PFA, PFB or raw segments), read from its current position.</param>
        public Type1Font(string name, BaseStream file, FontProperties properties)
        {
            Type1FontProgram data = null;
            if (properties.Composite && IsCidKeyedType1File(file)) data = ParseCidKeyedType1(file, properties);
            if (data == null) data = ParseType1(file, properties);
            properties.PrivateData = data.PrivateData;

            List<Type1Glyph> charstrings = data.Charstrings;
            List<byte[]> type2Charstrings = GetType2Charstrings(charstrings);
            List<byte[]> subrs = GetType2Subrs(data.Subrs);

            Charstrings = charstrings;
            Data = Wrap(name, type2Charstrings, Charstrings, subrs, properties);
            Seacs = GetSeacs(data.Charstrings);
        }

        private Type1FontProgram ParseType1(BaseStream file, FontProperties properties)
        {
            // Some bad generators embed pfb file as is, we have to strip 6-byte header. Also, length1 and length2 might be
            // off by 6 bytes as well. http://www.math.ubc.ca/~cass/piscript/type1.pdf
            const int pfbHeaderSize = 6;
            int headerBlockLength = properties.Length1;
            int eexecBlockLength = properties.Length2;
            byte[] pfbHeader = file.PeekBytes(pfbHeaderSize);
            bool pfbHeaderPresent = pfbHeader.Length >= 2 && pfbHeader[0] == 0x80 && pfbHeader[1] == 0x01;
            if (pfbHeaderPresent)
            {
                file.Skip(pfbHeaderSize);
                headerBlockLength = PfbLength(pfbHeader);
            }

            BlockResult headerBlock = GetHeaderBlock(file, headerBlockLength);
            var headerBlockParser = new Type1Parser(headerBlock.Stream, false, FontsUtils.SeacAnalysisEnabled);
            headerBlockParser.ExtractFontHeader(properties);

            if (pfbHeaderPresent)
            {
                pfbHeader = file.GetBytes(pfbHeaderSize);
                eexecBlockLength = PfbLength(pfbHeader);
            }

            BlockResult eexecBlock = GetEexecBlock(file, eexecBlockLength);
            var eexecBlockParser = new Type1Parser(eexecBlock.Stream, true, FontsUtils.SeacAnalysisEnabled);
            Type1FontProgram data = eexecBlockParser.ExtractFontProgram(properties);
            _rawFileLength = headerBlock.Length + eexecBlock.Length;
            return data;
        }

        /// <summary>The little-endian segment length of a PFB segment header (a signed 32-bit value, as in pdf.js).</summary>
        private static int PfbLength(byte[] pfbHeader)
        {
            int b2 = pfbHeader.Length > 2 ? pfbHeader[2] : 0;
            int b3 = pfbHeader.Length > 3 ? pfbHeader[3] : 0;
            int b4 = pfbHeader.Length > 4 ? pfbHeader[4] : 0;
            int b5 = pfbHeader.Length > 5 ? pfbHeader[5] : 0;
            return (b5 << 24) | (b4 << 16) | (b3 << 8) | b2;
        }

        private Type1FontProgram ParseCidKeyedType1(BaseStream file, FontProperties properties)
        {
            int fileStart = file.Pos;
            int length = file.End - fileStart;
            var parser = new Type1Parser(file, false, FontsUtils.SeacAnalysisEnabled);
            Type1FontProgram data = parser.ExtractCidKeyedFontProgram(properties);
            if (data == null)
            {
                // Reset the stream so the regular Type 1 path can re-try.
                file.Pos = fileStart;
                PdfLog.Warn("Type1Font: unable to parse CID-keyed Type 1 font.");
                return null;
            }
            _rawFileLength = length;
            return data;
        }

        /// <summary>The number of glyphs including .notdef.</summary>
        public int NumGlyphs { get { return Charstrings.Count + 1; } }

        /// <summary>The glyph names indexed by glyph id (glyph 0 is .notdef).</summary>
        public List<string> GetCharset()
        {
            var charset = new List<string> { ".notdef" };
            foreach (Type1Glyph glyph in Charstrings) charset.Add(glyph.GlyphName);
            return charset;
        }

        /// <summary>Character code to glyph id.</summary>
        public Dictionary<int, int> GetGlyphMapping(FontProperties properties)
        {
            List<Type1Glyph> charstrings = Charstrings;

            if (properties.Composite)
            {
                var charCodeToGlyphId = new Dictionary<int, int>();
                // Map CIDs directly to GIDs.
                for (int glyphId = 0, charstringsLen = charstrings.Count; glyphId < charstringsLen; glyphId++)
                {
                    int charCode = (int)properties.CMap.CharCodeOf(glyphId);
                    // Add 1 because glyph 0 is duplicated.
                    charCodeToGlyphId[charCode] = glyphId + 1;
                }
                return charCodeToGlyphId;
            }

            List<string> glyphNames = GetCharset();
            Dictionary<int, int> builtInEncoding = null;
            string[] encoding = properties.BuiltInEncoding;
            if (encoding != null)
            {
                builtInEncoding = new Dictionary<int, int>();
                for (int charCode = 0; charCode < encoding.Length; charCode++)
                {
                    if (encoding[charCode] == null) continue;
                    int glyphId = glyphNames.IndexOf(encoding[charCode]);
                    if (glyphId >= 0) builtInEncoding[charCode] = glyphId;
                }
            }

            return FontsUtils.Type1FontGlyphMapping(properties, builtInEncoding, glyphNames);
        }

        public bool HasGlyphId(int id)
        {
            if (id < 0 || id >= NumGlyphs) return false;
            // notdef is always defined.
            if (id == 0) return true;
            Type1Glyph glyph = Charstrings[id - 1];
            return glyph.Charstring.Length > 0;
        }

        private static Dictionary<int, double[]> GetSeacs(List<Type1Glyph> charstrings)
        {
            var seacs = new Dictionary<int, double[]>();
            for (int i = 0, ii = charstrings.Count; i < ii; i++)
            {
                double[] seac = charstrings[i].Seac;
                // Offset by 1 for .notdef
                if (seac != null) seacs[i + 1] = seac;
            }
            return seacs;
        }

        private static List<byte[]> GetType2Charstrings(List<Type1Glyph> type1Charstrings)
        {
            var type2Charstrings = new List<byte[]>();
            foreach (Type1Glyph type1Charstring in type1Charstrings) type2Charstrings.Add(type1Charstring.Charstring);
            return type2Charstrings;
        }

        private static List<byte[]> GetType2Subrs(List<byte[]> type1Subrs)
        {
            int bias;
            int count = type1Subrs.Count;
            if (count < 1133) bias = 107;
            else if (count < 33769) bias = 1131;
            else bias = 32768;

            // Add a bunch of empty subrs to deal with the Type2 bias
            var type2Subrs = new List<byte[]>(bias + count);
            int i;
            for (i = 0; i < bias; i++) type2Subrs.Add(new byte[] { 0x0b });

            // A hole in the Type 1 Subrs (never defined) becomes a subroutine that just returns.
            for (i = 0; i < count; i++) type2Subrs.Add(type1Subrs[i] ?? new byte[] { 0x0b });

            return type2Subrs;
        }

        private byte[] Wrap(string name, List<byte[]> glyphs, List<Type1Glyph> charstrings, List<byte[]> subrs, FontProperties properties)
        {
            var cff = new CFF(_rawFileLength);
            cff.Header = new CFFHeader(1, 0, 4, 4);

            cff.Names = new List<string> { name };

            var topDict = new CFFTopDict();
            // CFF strings IDs 0...390 are predefined names, so refering to entries in our own String INDEX starts at SID 391.
            topDict.SetByName("version", 391.0);
            topDict.SetByName("Notice", 392.0);
            topDict.SetByName("FullName", 393.0);
            topDict.SetByName("FamilyName", 394.0);
            topDict.SetByName("Weight", 395.0);
            topDict.SetByName("Encoding", null); // placeholder
            topDict.SetByName("FontMatrix", properties.FontMatrix);
            // A missing FontBBox cannot be encoded (pdf.js fails to compile such a font); leave the entry out instead.
            if (properties.Bbox != null) topDict.SetByName("FontBBox", properties.Bbox);
            topDict.SetByName("charset", null); // placeholder
            topDict.SetByName("CharStrings", null); // placeholder
            topDict.SetByName("Private", null); // placeholder
            cff.TopDict = topDict;

            var strings = new CFFStrings();
            strings.Add("Version 0.11"); // Version
            strings.Add("See original notice"); // Notice
            strings.Add(name); // FullName
            strings.Add(name); // FamilyName
            strings.Add("Medium"); // Weight
            cff.Strings = strings;

            cff.GlobalSubrIndex = new CFFIndex();

            int count = glyphs.Count;
            var charsetArray = new List<object> { ".notdef" };
            for (int i = 0; i < count; i++)
            {
                string glyphName = charstrings[i].GlyphName;
                int index = Array.IndexOf(CffTables.CFFStandardStrings, glyphName);
                if (index == -1) strings.Add(glyphName);
                charsetArray.Add(glyphName);
            }
            cff.Charset = new CFFCharset(false, 0, charsetArray);

            var charStringsIndex = new CFFIndex();
            charStringsIndex.Add(new byte[] { 0x8b, 0x0e }); // .notdef
            for (int i = 0; i < count; i++) charStringsIndex.Add(glyphs[i]);
            cff.CharStrings = charStringsIndex;

            var privateDict = new CFFPrivateDict();
            privateDict.SetByName("Subrs", null); // placeholder
            string[] fields =
            {
                "BlueValues",
                "OtherBlues",
                "FamilyBlues",
                "FamilyOtherBlues",
                "StemSnapH",
                "StemSnapV",
                "BlueShift",
                "BlueFuzz",
                "BlueScale",
                "LanguageGroup",
                "ExpansionFactor",
                "ForceBold",
                "StdHW",
                "StdVW",
            };
            foreach (string field in fields)
            {
                object value;
                if (properties.PrivateData == null || !properties.PrivateData.TryGetValue(field, out value)) continue;
                var array = value as double[];
                if (array != null)
                {
                    // All of the private dictionary array data in CFF must be stored as "delta-encoded" numbers.
                    for (int j = array.Length - 1; j > 0; j--) array[j] -= array[j - 1]; // ... difference from previous value
                }
                privateDict.SetByName(field, value);
            }
            cff.TopDict.PrivateDict = privateDict;

            var subrIndex = new CFFIndex();
            foreach (byte[] subr in subrs) subrIndex.Add(subr);
            privateDict.SubrsIndex = subrIndex;

            var compiler = new CFFCompiler(cff);
            return compiler.Compile();
        }
    }
}
