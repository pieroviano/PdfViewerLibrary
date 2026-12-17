// Ported from pdf.js test/unit/type1_parser_spec.js (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class Type1ParserTests
    {
        private static string ToHex(byte[] bytes)
        {
            var sb = new StringBuilder();
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        private static StringStream CreateCidKeyedFontStream(byte[] binary, int cidCount = 3, int fdBytes = 0, string dataFormat = "Binary",
            int? declaredLength = null, int lenIV = -1, int subrMapOffset = 0, int subrCount = 0, int sdBytes = 0, string trailer = "")
        {
            string data = dataFormat == "Hex" ? ToHex(binary) : CoreUtils.BytesToString(binary);
            int length = declaredLength ?? binary.Length;
            return new StringStream(
                "%!PS-Adobe-3.0 Resource-CIDFont\n" +
                "/CIDMapOffset 0 def\n" +
                "/FDBytes " + fdBytes + " def\n" +
                "/GDBytes 1 def\n" +
                "/CIDCount " + cidCount + " def\n" +
                "/SubrMapOffset " + subrMapOffset + " def\n" +
                "/SDBytes " + sdBytes + " def\n" +
                "/SubrCount " + subrCount + " def\n" +
                "/Private 5 dict dup begin\n" +
                "/lenIV " + lenIV + " def\n" +
                "end def\n" +
                "(" + dataFormat + ") " + length + " StartData " + data + trailer);
        }

        // Inverse of the Type 1 charstring cipher: produces ciphertext that the parser (with matching lenIV) decodes back
        // to `plain`. The leading `lenIV` plaintext bytes are zero padding.
        private static byte[] EncryptCharString(byte[] plain, int lenIV)
        {
            const int c1 = 52845, c2 = 22719;
            int r = 4330;
            var output = new byte[plain.Length + lenIV];
            for (int i = 0; i < output.Length; i++)
            {
                int src = i < lenIV ? 0 : plain[i - lenIV];
                int cipher = (src ^ (r >> 8)) & 0xff;
                output[i] = (byte)cipher;
                r = ((cipher + r) * c1 + c2) & 0xffff;
            }
            return output;
        }

        private static StringStream CreateFontProgramStream(int[][] subrs, int[][] charstrings)
        {
            var program = new StringBuilder("/lenIV -1 def\n/Subrs " + subrs.Length + " array\n");
            for (int i = 0; i < subrs.Length; i++)
            {
                program.Append("dup " + i + " " + subrs[i].Length + " RD " + Str(subrs[i]) + " NP\n");
            }
            program.Append("end\n/CharStrings " + charstrings.Length + " dict dup begin\n");
            for (int i = 0; i < charstrings.Length; i++)
            {
                program.Append("/g" + i + " " + charstrings[i].Length + " RD " + Str(charstrings[i]) + " ND\n");
            }
            return new StringStream(program + "end");
        }

        private static string Str(int[] bytes)
        {
            var chars = new char[bytes.Length];
            for (int i = 0; i < bytes.Length; i++) chars[i] = (char)bytes[i];
            return new string(chars);
        }

        private static List<byte[]> ConvertCharstrings(int[][] subrs, int[][] charstrings)
        {
            StringStream stream = CreateFontProgramStream(subrs, charstrings);
            var parser = new Type1Parser(stream, false, true);
            return parser.ExtractFontProgram(new FontProperties()).Charstrings.Select(c => c.Charstring).ToList();
        }

        private static int[] Repeat(int[] ops, int count)
        {
            var result = new List<int>();
            for (int i = 0; i < count; i++) result.AddRange(ops);
            return result.ToArray();
        }

        private static int[] Cat(params int[][] parts)
        {
            return parts.SelectMany(p => p).ToArray();
        }

        // 0 50 hsbw
        private static readonly int[] Hsbw = { 139, 189, 13 };

        private static Type1Parser Parser(string text)
        {
            return new Type1Parser(new StringStream(text), false, true);
        }

        [Fact]
        public void SplitsTokens()
        {
            Type1Parser parser = Parser("/BlueValues[-17 0]noaccess def");
            Assert.Equal("/", parser.GetToken());
            Assert.Equal("BlueValues", parser.GetToken());
            Assert.Equal("[", parser.GetToken());
            Assert.Equal("-17", parser.GetToken());
            Assert.Equal("0", parser.GetToken());
            Assert.Equal("]", parser.GetToken());
            Assert.Equal("noaccess", parser.GetToken());
            Assert.Equal("def", parser.GetToken());
            Assert.Null(parser.GetToken());
        }

        [Fact]
        public void HandlesGluedTokens()
        {
            Type1Parser parser = Parser("dup/CharStrings");
            Assert.Equal("dup", parser.GetToken());
            Assert.Equal("/", parser.GetToken());
            Assert.Equal("CharStrings", parser.GetToken());
        }

        [Fact]
        public void IgnoresWhitespace()
        {
            Type1Parser parser = Parser("\nab   c\t");
            Assert.Equal("ab", parser.GetToken());
            Assert.Equal("c", parser.GetToken());
        }

        [Fact]
        public void ParsesNumbers()
        {
            Assert.Equal(123, Parser("123").ReadNumber());
            Assert.Equal(-0.5, Parser("-.5").ReadNumber());
            Assert.Equal(12, Parser("12abc").ReadInt());
            Assert.Equal(0, Parser("").ReadNumber());
        }

        [Fact]
        public void ParsesBooleans()
        {
            Type1Parser parser = Parser("true false");
            Assert.Equal(1, parser.ReadBoolean());
            Assert.Equal(0, parser.ReadBoolean());
        }

        [Fact]
        public void ParsesNumberArrays()
        {
            Assert.Equal(new double[] { 1, 2 }, Parser("[1 2]").ReadNumberArray());
            // Variation on spacing.
            Assert.Equal(new double[] { 1, 2 }, Parser("[ 1 2 ]").ReadNumberArray());
            // Arrays can be delimited by braces.
            Assert.Equal(new double[] { 3, 4.5 }, Parser("{3 4.5}").ReadNumberArray());
        }

        [Fact]
        public void SkipsComments()
        {
            Type1Parser parser = Parser("%!PS-AdobeFont-1.0: CMSY10 003.002\n%%Title: CMSY10\n%Version: 003.002\nFontDirectory");
            Assert.Equal("FontDirectory", parser.GetToken());
        }

        [Fact]
        public void ParsesFontProgram()
        {
            Type1Parser parser = Parser(
                "/ExpansionFactor  99\n" +
                "/Subrs 1 array\n" +
                "dup 0 1 RD x noaccess put\n" +
                "end\n" +
                "/CharStrings 46 dict dup begin\n" +
                "/.notdef 1 RD x ND\n" +
                "end");
            Type1FontProgram program = parser.ExtractFontProgram(new FontProperties());
            Assert.Equal(1, program.Charstrings.Count);
            Assert.Equal(".notdef", program.Charstrings[0].GlyphName);
            Assert.Equal(99.0, program.PrivateData["ExpansionFactor"]);
            Assert.Equal(4.0, program.PrivateData["lenIV"]);
        }

        [Fact]
        public void ParsesPrivateDictValuesAndPutsNotdefFirst()
        {
            // lenIV -1: charstrings are plain: "0 500 hsbw endchar" and "0 250 hsbw endchar".
            Type1Parser parser = Parser(
                "/lenIV -1 def /StdHW [50] def /StemSnapH [40 50] def /BlueScale 0.04 def /ForceBold true def /ExpansionFactor 0 def\n" +
                "/CharStrings 2 dict dup begin\n" +
                "/A 5 RD " + Str(new[] { 0x8b, 0xf7, 0x8e, 0x0d, 0x0e }) + " ND\n" +
                "/.notdef 5 RD " + Str(new[] { 0x8b, 0xf8, 0x88, 0x0d, 0x0e }) + " ND\n" +
                "end");
            Type1FontProgram program = parser.ExtractFontProgram(new FontProperties());
            Assert.Equal(new[] { ".notdef", "A" }, program.Charstrings.Select(c => c.GlyphName).ToArray());
            Assert.Equal(500, program.Charstrings[0].Width);
            Assert.Equal(250, program.Charstrings[1].Width);
            Assert.Equal(50.0, program.PrivateData["StdHW"]);
            Assert.Equal(new double[] { 40, 50 }, (double[])program.PrivateData["StemSnapH"]);
            Assert.Equal(0.04, program.PrivateData["BlueScale"]);
            Assert.Equal(1.0, program.PrivateData["ForceBold"]);
            Assert.Equal(0.06, program.PrivateData["ExpansionFactor"]);
            // 0 500 hsbw becomes "500 0 hmoveto" in Type 2 (16-bit integers) followed by endchar.
            Assert.Equal(new byte[] { 28, 0x01, 0xf4, 28, 0, 0, 22, 14 }, program.Charstrings[0].Charstring);
        }

        [Fact]
        public void DecryptsAnEexecEncryptedBlock()
        {
            // Encrypt "/lenIV 4 def" with the eexec cipher (key 55665), preceded by 4 random bytes.
            byte[] plain = Encoding.ASCII.GetBytes("XXXX/StdHW [77] def");
            const int c1 = 52845, c2 = 22719;
            int r = 55665;
            var cipher = new byte[plain.Length];
            for (int i = 0; i < plain.Length; i++)
            {
                int c = (plain[i] ^ (r >> 8)) & 0xff;
                cipher[i] = (byte)c;
                r = ((c + r) * c1 + c2) & 0xffff;
            }
            // Binary form.
            var binaryParser = new Type1Parser(new PdfViewerLibrary.Engine.Core.Stream(cipher), true, true);
            Assert.Equal(77.0, binaryParser.ExtractFontProgram(new FontProperties()).PrivateData["StdHW"]);
            // The same bytes written as hexadecimal digits are decrypted as well.
            var hexParser = new Type1Parser(new StringStream("\n" + ToHex(cipher)), true, true);
            Assert.Equal(77.0, hexParser.ExtractFontProgram(new FontProperties()).PrivateData["StdHW"]);
        }

        [Fact]
        public void DecryptFollowsTheTypeOneCipher()
        {
            byte[] cipher = EncryptCharString(new byte[] { 1, 2, 3 }, 4);
            Assert.Equal(new byte[] { 1, 2, 3 }, Type1Parser.Decrypt(cipher, 4330, 4));
            Assert.Equal(new byte[0], Type1Parser.Decrypt(cipher, 4330, 7));
        }

        [Fact]
        public void RejectsChartstringsWithTooDeeplyNestedSubrs()
        {
            var subrs = new List<int[]>();
            for (int i = 0; i < 16; i++) subrs.Add(new[] { /* i + 1 */ 140 + i, /* callsubr */ 10, /* return */ 11 });
            subrs.Add(new[] { 11 });
            List<byte[]> result = ConvertCharstrings(subrs.ToArray(), new[]
            {
                Cat(Hsbw, new[] { /* 1 */ 140, 10, 14 }),
                Cat(Hsbw, new[] { /* 0 */ 139, 10, 14 }),
            });
            Assert.NotEqual(new byte[] { 14 }, result[0]);
            Assert.Equal(new byte[] { 14 }, result[1]);
        }

        [Fact]
        public void RejectsChartstringsExecutingTooManyOperatorsAndOperands()
        {
            List<byte[]> result = ConvertCharstrings(
                new[]
                {
                    Cat(Repeat(new[] { /* 1 */ 140, /* callsubr */ 10 }, 256), new[] { 11 }),
                    Cat(Repeat(new[] { /* 0 0 */ 139, 139, /* hstem */ 1 }, 1024), new[] { 11 }),
                },
                new[]
                {
                    Cat(Hsbw, Repeat(new[] { /* 0 */ 139, 10 }, 512), new[] { 14 }),
                    Cat(Hsbw, new[] { 139, 10, 14 }),
                });
            Assert.Equal(new byte[] { 14 }, result[0]);
            Assert.NotEqual(new byte[] { 14 }, result[1]);
        }

        [Fact]
        public void RejectsChartstringsOverflowingTheOperandStack()
        {
            List<byte[]> result = ConvertCharstrings(
                new int[0][],
                new[]
                {
                    Cat(Hsbw, Repeat(new[] { 139 }, 49), new[] { /* rlineto */ 5, 14 }),
                    Cat(Hsbw, Repeat(new[] { 139 }, 48), new[] { 5, 14 }),
                });
            Assert.Equal(new byte[] { 14 }, result[0]);
            Assert.NotEqual(new byte[] { 14 }, result[1]);
        }

        [Fact]
        public void RejectsChartstringsExceedingTheMaximumLength()
        {
            // Here, hsbw/rlineto emit 7 bytes and hlineto emits 4.
            List<byte[]> result = ConvertCharstrings(
                new int[0][],
                new[]
                {
                    Cat(Hsbw, Repeat(new[] { 139, 139, /* rlineto */ 5 }, 9360), Repeat(new[] { 139, /* hlineto */ 6 }, 2), new[] { 14 }),
                    Cat(Hsbw, Repeat(new[] { 139, 139, 5 }, 9361), new[] { 14 }),
                });
            Assert.Equal(new byte[] { 14 }, result[0]);
            Assert.Equal(65535, result[1].Length);
        }

        [Fact]
        public void ConvertsTheTypeOneCommandsToTypeTwo()
        {
            // 10 20 hsbw, 5 7 rmoveto, 3 4 rlineto, 1 2 3 4 5 6 rrcurveto, closepath, endchar.
            int[] cs = Cat(
                new[] { 149, 159, 13 }, // 10 20 hsbw
                new[] { 144, 146, 21 }, // 5 7 rmoveto
                new[] { 142, 143, 5 }, // 3 4 rlineto
                new[] { 140, 141, 142, 143, 144, 145, 8 }, // rrcurveto
                new[] { 9, 14 });
            List<byte[]> result = ConvertCharstrings(new int[0][], new[] { cs });
            byte[] expected =
            {
                28, 0, 20, 28, 0, 10, 22, // width 20, lsb 10 hmoveto
                28, 0, 5, 28, 0, 7, 21, // rmoveto
                28, 0, 3, 28, 0, 4, 5, // rlineto
                28, 0, 1, 28, 0, 2, 28, 0, 3, 28, 0, 4, 28, 0, 5, 28, 0, 6, 8, // rrcurveto
                14,
            };
            Assert.Equal(expected, result[0]);
        }

        [Fact]
        public void InlinesSubroutinesAndConvertsDivAndFlexOperators()
        {
            // 7 2 div -> 3.5 (fixed point 16.16) used by hlineto.
            int[] cs = Cat(Hsbw, new[] { 146, 141, 12, 12 /* div */ }, new[] { 6, 14 });
            // The subroutine itself is "1 hlineto return"; callsubr 0 inlines it.
            int[] withSubr = { 140, 6, 11 };
            List<byte[]> result = ConvertCharstrings(new[] { withSubr }, new[] { cs, Cat(Hsbw, new[] { 139, 10, 14 }) });
            // 3.5 * 65536 = 229376 = 0x00038000
            Assert.Equal(new byte[] { 255, 0x00, 0x03, 0x80, 0x00, 6, 14 }, result[0].Skip(7).ToArray());
            // callsubr inlines the subroutine: "1 hlineto" appears in the output, then endchar.
            Assert.Equal(new byte[] { 28, 0, 1, 6, 14 }, result[1].Skip(7).ToArray());
        }

        [Fact]
        public void KeepsTheSeacCharacterArgumentsWhenSeacAnalysisIsEnabled()
        {
            // 0 500 hsbw, 0 (asb) 10 20 65 194 seac
            int[] cs = Cat(new[] { 139, 0xf8, 0x88, 13 }, new[] { 139, 149, 159, 204, 247, 86, 12, 6 });
            StringStream stream = CreateFontProgramStream(new int[0][], new[] { cs });
            FontProperties enabledProps = new FontProperties();
            Type1Glyph glyph = new Type1Parser(stream, false, true).ExtractFontProgram(enabledProps).Charstrings[0];
            Assert.Equal(new double[] { 10, 20, 65, 194 }, glyph.Seac);
            // endchar without arguments
            Assert.Equal(14, glyph.Charstring[glyph.Charstring.Length - 1]);

            stream = CreateFontProgramStream(new int[0][], new[] { cs });
            glyph = new Type1Parser(stream, false, false).ExtractFontProgram(new FontProperties()).Charstrings[0];
            Assert.Null(glyph.Seac);
        }

        [Fact]
        public void ParsesACidKeyedType1FontProgram()
        {
            // 0 500 hsbw endchar
            byte[] notdefCharString = { 0x8b, 0xf8, 0x88, 0x0d, 0x0e };
            // 0 250 hsbw endchar
            byte[] cid2CharString = { 0x8b, 0xf7, 0x8e, 0x0d, 0x0e };
            // CIDMap: CID 0 has data, CID 1 is empty, CID 2 has data.
            byte[] binary = new byte[] { 4, 9, 9, 14 }.Concat(notdefCharString).Concat(cid2CharString).ToArray();
            var parser = new Type1Parser(CreateCidKeyedFontStream(binary), false, true);
            Type1FontProgram program = parser.ExtractCidKeyedFontProgram(new FontProperties());

            Assert.Equal(0, program.Subrs.Count);
            Assert.Equal(new[] { ".notdef", "cid1", "cid2" }, program.Charstrings.Select(c => c.GlyphName).ToArray());
            Assert.Equal(500, program.Charstrings[0].Width);
            Assert.Equal(500, program.Charstrings[1].Width);
            Assert.Equal(program.Charstrings[0].Charstring, program.Charstrings[1].Charstring);
            Assert.Equal(250, program.Charstrings[2].Width);
        }

        [Fact]
        public void ParsesAHexEncodedCidKeyedType1DataSection()
        {
            byte[] binary = { 4, 9, 9, 14, 0x8b, 0xf8, 0x88, 0x0d, 0x0e, 0x8b, 0xf7, 0x8e, 0x0d, 0x0e };
            var parser = new Type1Parser(CreateCidKeyedFontStream(binary, dataFormat: "Hex"), false, true);
            Type1FontProgram program = parser.ExtractCidKeyedFontProgram(new FontProperties());

            Assert.Equal(250, program.Charstrings[2].Width);
        }

        [Fact]
        public void RejectsCidKeyedType1FontsWithMultipleFdIndices()
        {
            // CIDMap: CID 0 selects FD index 1, which is unsupported.
            byte[] binary = { 1, 4, 0, 9, 0x8b, 0xf8, 0x88, 0x0d, 0x0e };
            var parser = new Type1Parser(CreateCidKeyedFontStream(binary, cidCount: 1, fdBytes: 1), false, true);

            Assert.Null(parser.ExtractCidKeyedFontProgram(new FontProperties()));
        }

        [Fact]
        public void UsesSubrsWhenParsingACidKeyedType1Font()
        {
            // 0 333 hsbw return -- callable subroutine.
            byte[] subr0 = { 0x8b, 0xf7, 0xe1, 0x0d, 0x0b };
            // 0 500 hsbw endchar.
            byte[] cid0 = { 0x8b, 0xf8, 0x88, 0x0d, 0x0e };
            // 0 callsubr endchar -- delegates the width to subr 0.
            byte[] cid1 = { 0x8b, 0x0a, 0x0e };
            // Layout: CIDMap(3) || SubrMap(2) || subr0 || cid0 || cid1.
            int subrStart = 5;
            int cid0Start = subrStart + subr0.Length;
            int cid1Start = cid0Start + cid0.Length;
            byte[] binary = new byte[] { (byte)cid0Start, (byte)cid1Start, (byte)(cid1Start + cid1.Length), (byte)subrStart, (byte)cid0Start }
                .Concat(subr0).Concat(cid0).Concat(cid1).ToArray();
            var parser = new Type1Parser(CreateCidKeyedFontStream(binary, cidCount: 2, subrMapOffset: 3, subrCount: 1, sdBytes: 1), false, true);
            Type1FontProgram program = parser.ExtractCidKeyedFontProgram(new FontProperties());

            Assert.Equal(1, program.Subrs.Count);
            Assert.Equal(500, program.Charstrings[0].Width);
            Assert.Equal(333, program.Charstrings[1].Width);
        }

        [Fact]
        public void DecryptsCharstringsWhenLenIVIsPositive()
        {
            byte[] cid0Plain = { 0x8b, 0xf8, 0x88, 0x0d, 0x0e }; // 0 500 hsbw endchar
            byte[] cid0Cipher = EncryptCharString(cid0Plain, 4);
            // CIDMap: 2 entries (CIDCount + 1).
            byte[] binary = new byte[] { 2, (byte)(2 + cid0Cipher.Length) }.Concat(cid0Cipher).ToArray();
            var parser = new Type1Parser(CreateCidKeyedFontStream(binary, cidCount: 1, lenIV: 4), false, true);
            Type1FontProgram program = parser.ExtractCidKeyedFontProgram(new FontProperties());

            Assert.Equal(500, program.Charstrings[0].Width);
        }

        [Fact]
        public void DecodesHexCidKeyedDataWithWhitespaceBetweenDigits()
        {
            byte[] binary = { 4, 9, 9, 14, 0x8b, 0xf8, 0x88, 0x0d, 0x0e };
            string hex = ToHex(binary);
            var spaced = new StringBuilder();
            for (int i = 0; i < hex.Length; i += 2) spaced.Append(i == 0 ? "" : " ").Append(hex, i, 2);
            var stream = new StringStream(
                "%!PS-Adobe-3.0 Resource-CIDFont\n" +
                "/CIDMapOffset 0 def\n" +
                "/FDBytes 0 def\n" +
                "/GDBytes 1 def\n" +
                "/CIDCount 1 def\n" +
                "/Private 5 dict dup begin /lenIV -1 def end def\n" +
                "(Hex) " + binary.Length + " StartData " + spaced);
            var parser = new Type1Parser(stream, false, true);
            Type1FontProgram program = parser.ExtractCidKeyedFontProgram(new FontProperties());

            Assert.Equal(500, program.Charstrings[0].Width);
        }

        [Fact]
        public void RejectsTruncatedCidKeyedBinaryData()
        {
            // CIDMap declares 3 CIDs (4 entries x 1 byte = 4 bytes) but only 2 bytes of binary follow, so the CIDMap read
            // goes past the end.
            var parser = new Type1Parser(CreateCidKeyedFontStream(new byte[] { 0, 0 }, cidCount: 3), false, true);

            Assert.Null(parser.ExtractCidKeyedFontProgram(new FontProperties()));
        }

        [Fact]
        public void RejectsMalformedStartDataTokenSequences()
        {
            string[] cases =
            {
                // Missing the "(Binary)" / "(Hex)" parenthesised tag.
                "Binary 4 StartData \0\0\0\0",
                // Non-numeric length.
                "(Binary) abc StartData \0\0\0\0",
                // Unsupported data type.
                "(Ascii) 4 StartData \0\0\0\0",
                // Zero length.
                "(Binary) 0 StartData",
            };
            foreach (string tail in cases)
            {
                var stream = new StringStream(
                    "%!PS-Adobe-3.0 Resource-CIDFont\n" +
                    "/CIDMapOffset 0 def /FDBytes 0 def /GDBytes 1 def\n" +
                    "/CIDCount 1 def\n" +
                    "/Private 5 dict dup begin /lenIV -1 def end def\n" +
                    tail);
                var parser = new Type1Parser(stream, false, true);
                Assert.Null(parser.ExtractCidKeyedFontProgram(new FontProperties()));
            }
        }

        [Fact]
        public void RejectsOversizedHexStartDataLengths()
        {
            // Declares 1 GiB of hex data; must be rejected before any allocation.
            var stream = new StringStream(
                "%!PS-Adobe-3.0 Resource-CIDFont\n" +
                "/CIDMapOffset 0 def /FDBytes 0 def /GDBytes 1 def\n" +
                "/CIDCount 1 def\n" +
                "/Private 5 dict dup begin /lenIV -1 def end def\n" +
                "(Hex) 1073741824 StartData 00");
            var parser = new Type1Parser(stream, false, true);

            Assert.Null(parser.ExtractCidKeyedFontProgram(new FontProperties()));
        }

        [Fact]
        public void ParsesFontHeaderFontMatrix()
        {
            var props = new FontProperties();
            Parser("/FontMatrix [0.001 0 0 0.001 0 0 ]readonly def\n").ExtractFontHeader(props);
            Assert.Equal(new[] { 0.001, 0, 0, 0.001, 0, 0 }, props.FontMatrix);
        }

        [Fact]
        public void ParsesFontHeaderEncoding()
        {
            var props = new FontProperties();
            Parser(
                "/Encoding 256 array\n" +
                "0 1 255 {1 index exch /.notdef put} for\n" +
                "dup 33 /arrowright put\n" +
                "readonly def\n").ExtractFontHeader(props);
            Assert.Equal("arrowright", props.BuiltInEncoding[33]);
            Assert.Equal(34, props.BuiltInEncoding.Length);
            Assert.Null(props.BuiltInEncoding[0]);
        }

        [Fact]
        public void ParsesFontHeaderStandardEncodingNameAndBBox()
        {
            var props = new FontProperties();
            Parser("/FontBBox {-168 -218 1000 898} readonly def /Encoding StandardEncoding def").ExtractFontHeader(props);
            Assert.Same(FontsUtils.GetEncoding("StandardEncoding"), props.BuiltInEncoding);
            Assert.Equal("A", props.BuiltInEncoding[65]);
            Assert.Equal(898, props.Ascent);
            Assert.Equal(-218, props.Descent);
            Assert.True(props.AscentScaled);
        }

        [Fact]
        public void FillsMissingWidthsFromTheFontProgram()
        {
            // The built-in encoding maps code 65 to "A"; its width is missing from the PDF /Widths.
            var props = new FontProperties { BuiltInEncoding = new string[66], FirstChar = 60, LastChar = 70 };
            props.BuiltInEncoding[65] = "A";
            props.Widths[66] = 1;
            Type1Parser parser = Parser(
                "/lenIV -1 def /CharStrings 1 dict dup begin /A 5 RD " + Str(new[] { 0x8b, 0xf7, 0x8e, 0x0d, 0x0e }) + " ND end");
            parser.ExtractFontProgram(props);
            Assert.Equal(250, props.Widths[65]);
            Assert.Equal(1, props.Widths[66]);
        }
    }

}
