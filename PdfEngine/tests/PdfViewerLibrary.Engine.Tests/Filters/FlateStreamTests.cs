// Test cases ported from pdf.js test/unit/stream_spec.js (FlateStream) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation. The remaining cases are new.
using System;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    public class FlateStreamTests
    {
        // Stored, fixed Huffman, and dynamic Huffman blocks (from stream_spec.js).
        private static readonly byte[] SpecInput =
        {
            120, 156, 0, 17, 0, 238, 255, 113, 32, 49, 32, 48, 32, 48, 32, 49, 32, 48,
            32, 48, 32, 99, 109, 10, 114, 10, 81, 208, 119, 51, 84, 48, 52, 82, 8, 73,
            83, 48, 52, 0, 161, 144, 20, 5, 141, 180, 204, 138, 212, 20, 77, 133, 144,
            44, 5, 215, 16, 46, 39, 34, 212, 0, 0, 0, 0, 255, 255, 93, 204, 49, 10,
            128, 48, 12, 5, 208, 221, 83, 252, 81, 39, 147, 182, 36, 117, 45, 232, 46,
            228, 8, 42, 40, 226, 253, 71, 171, 34, 133, 238, 143, 151, 12, 253, 196,
            136, 176, 13, 76, 80, 34, 216, 130, 246, 220, 175, 21, 212, 193, 14, 140,
            214, 164, 15, 13, 47, 82, 72, 212, 130, 184, 66, 57, 201, 202, 5, 136,
            134, 162, 92, 173, 248, 81, 158, 33, 194, 69, 249, 95, 205, 205, 13, 90,
            211, 56, 58,
        };

        private static readonly string SpecExpected =
            "q 1 0 0 1 0 0 cm\n" +
            Repeat("BT /F1 12 Tf 10 10 Td (fixed) Tj ET\n", 2) +
            "BT /F1 8 Tf 10 700 Td (line 0) Tj ET\n" +
            "BT /F1 9 Tf 17 687 Td (line 1) Tj ET\n" +
            "BT /F1 10 Tf 24 674 Td (line 2) Tj ET\n" +
            "BT /F1 11 Tf 31 661 Td (line 3) Tj ET\n" +
            "Q\n";

        private static string Repeat(string s, int n)
        {
            var sb = new System.Text.StringBuilder(); for (int i = 0; i < n; i++) sb.Append(s); return sb.ToString();
        }

        private static byte[] Prefix(byte[] data, int length)
        {
            var copy = new byte[length];
            Array.Copy(data, copy, length);
            return copy;
        }

        private static string Decode(byte[] zlib)
        {
            return new FlateStream(new Stream(zlib), 0).GetString();
        }

        [Theory]
        [InlineData(13, 6)]
        [InlineData(45, 40)]
        [InlineData(80, 89)]
        [InlineData(140, 193)]
        public void Spec_TruncatedStreamDecodesUpToTheCut(int length, int decodedLength)
        {
            Assert.Equal(SpecExpected.Substring(0, decodedLength), Decode(Prefix(SpecInput, length)));
        }

        [Fact]
        public void Spec_CompleteStreamDecodesFully()
        {
            Assert.Equal(SpecExpected, Decode(SpecInput));
        }

        [Fact]
        public void FixedBlock_KnownZlibOfHello()
        {
            // zlib.compress(b"hello"), fixed Huffman block.
            byte[] z = { 0x78, 0x9c, 0xcb, 0x48, 0xcd, 0xc9, 0xc9, 0x07, 0x00, 0x06, 0x2c, 0x02, 0x15 };
            Assert.Equal("hello", Decode(z));
        }

        [Fact]
        public void StoredBlock_IsCopied()
        {
            byte[] z = { 0x78, 0x01, 0x01, 0x05, 0x00, 0xfa, 0xff, (byte)'h', (byte)'e', (byte)'l', (byte)'l', (byte)'o' };
            Assert.Equal("hello", Decode(z));
        }

        [Fact]
        public void StoredBlocks_AcrossBlocks_AndEmptyFinalBlock()
        {
            // Non-final stored "ab", then final empty stored block.
            byte[] z =
            {
                0x78, 0x01,
                0x00, 0x02, 0x00, 0xfd, 0xff, (byte)'a', (byte)'b',
                0x01, 0x00, 0x00, 0xff, 0xff,
            };
            Assert.Equal("ab", Decode(z));
        }

        [Fact]
        public void StoredBlock_BadLengthComplement_EndsStreamWithoutThrowing()
        {
            byte[] z = { 0x78, 0x01, 0x01, 0x05, 0x00, 0x00, 0x00, (byte)'h', (byte)'e', (byte)'l', (byte)'l', (byte)'o' };
            Assert.Equal(string.Empty, Decode(z));
        }

        [Fact]
        public void StoredBlock_BadEmptyBlockIsIgnored()
        {
            // pdf.js issue 1277: len 0 with check 0 is accepted.
            byte[] z = { 0x78, 0x01, 0x01, 0x00, 0x00, 0x00, 0x00 };
            var s = new FlateStream(new Stream(z), 0);
            Assert.Empty(s.GetBytes());
            Assert.True(s.IsEmpty);
        }

        [Fact]
        public void StoredBlock_ShorterThanDeclared_ReturnsWhatIsThere()
        {
            byte[] z = { 0x78, 0x01, 0x01, 0x05, 0x00, 0xfa, 0xff, (byte)'h', (byte)'i' };
            Assert.Equal("hi", Decode(z));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(255)]
        [InlineData(1000)]
        [InlineData(70000)]
        public void RoundTrip_AgainstDeflateStream(int length)
        {
            byte[] data = FilterTestUtil.Text(length, length + 3);
            byte[] z = FilterTestUtil.Zlib(data);
            if (length >= 1000)
            {
                // Make sure a dynamic Huffman block is exercised (BTYPE = 2).
                Assert.Equal(2, (z[2] >> 1) & 3);
            }
            Assert.Equal(FilterTestUtil.Str(data), Decode(z));
        }

        [Fact]
        public void RoundTrip_IncompressibleData()
        {
            byte[] data = FilterTestUtil.Random(100000, 5);
            Assert.Equal(FilterTestUtil.Str(data), Decode(FilterTestUtil.Zlib(data)));
        }

        [Fact]
        public void RoundTrip_NoCompressionLevelUsesStoredBlocks()
        {
            byte[] data = FilterTestUtil.Random(70000, 9);
            byte[] z = FilterTestUtil.Zlib(data, CompressionLevel.NoCompression);
            Assert.Equal(FilterTestUtil.Str(data), Decode(z));
        }

        [Fact]
        public void RoundTrip_LongRunsExerciseOverlappingCopies()
        {
            var data = new byte[50000];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(i / 5000);
            Assert.Equal(FilterTestUtil.Str(data), Decode(FilterTestUtil.Zlib(data)));
        }

        [Fact]
        public void RoundTrip_ManySmallReadsMatchBulkRead()
        {
            byte[] data = FilterTestUtil.Text(20000, 4);
            var s = new FlateStream(new Stream(FilterTestUtil.Zlib(data)), 0);
            var got = new List<byte>();
            int b;
            while ((b = s.GetByte()) != -1) got.Add((byte)b);
            Assert.Equal(data, got.ToArray());
        }

        [Fact]
        public void Truncated_DecodesAPrefixWithoutThrowing()
        {
            byte[] data = FilterTestUtil.Text(30000, 8);
            byte[] z = FilterTestUtil.Zlib(data);
            foreach (int cut in new[] { 3, 10, z.Length / 4, z.Length / 2, z.Length - 20 })
            {
                string decoded = Decode(Prefix(z, cut));
                string full = FilterTestUtil.Str(data);
                Assert.True(decoded.Length < full.Length, "cut " + cut);
                Assert.Equal(full.Substring(0, decoded.Length), decoded);
            }
        }

        [Fact]
        public void Truncated_AfterHeaderDecodesNothing()
        {
            Assert.Equal(string.Empty, Decode(new byte[] { 0x78, 0x9c }));
        }

        [Theory]
        [InlineData(new byte[] { }, "Invalid header")]
        [InlineData(new byte[] { 0x78 }, "Invalid header")]
        [InlineData(new byte[] { 0x79, 0x9c }, "Unknown compression method")]
        [InlineData(new byte[] { 0x78, 0x9d }, "Bad FCHECK")]
        [InlineData(new byte[] { 0x78, 0xbb }, "FDICT")]
        public void BadHeader_Throws(byte[] header, string message)
        {
            var ex = Assert.Throws<FormatError>(() => new FlateStream(new Stream(header), 0));
            Assert.Contains(message, ex.Message);
        }

        [Fact]
        public void ReservedBlockType_EndsTheStream()
        {
            // BFINAL = 0, BTYPE = 11.
            Assert.Equal(string.Empty, Decode(new byte[] { 0x78, 0x9c, 0x06, 0x00, 0x00 }));
        }

        [Fact]
        public void CorruptDynamicTable_KeepsDataDecodedBeforeIt()
        {
            // A stored block followed by a dynamic block whose tables are garbage.
            var w = new DeflateBitWriter();
            w.Bits(0, 1);
            w.Bits(0, 2);
            var head = new List<byte> { 0x78, 0x9c };
            head.AddRange(w.ToArray()); // 1 byte, remaining bits zero padding
            head.AddRange(new byte[] { 0x03, 0x00, 0xfc, 0xff, (byte)'a', (byte)'b', (byte)'c' });
            head.AddRange(new byte[] { 0x05, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff }); // BTYPE 2, garbage
            Assert.Equal("abc", Decode(head.ToArray()));
        }

        private static byte[] FixedBlock(Action<DeflateBitWriter> body)
        {
            var w = new DeflateBitWriter();
            w.Bits(1, 1); // BFINAL
            w.Bits(1, 2); // fixed Huffman
            body(w);
            w.FixedLiteral(256);
            return FilterTestUtil.WithZlibHeader(w.ToArray());
        }

        [Fact]
        public void FixedBlock_OverlappingMatchRepeatsTheByte()
        {
            // 'a', then length 3 (code 257) at distance 1 (code 0) -> "aaaa".
            byte[] z = FixedBlock(w =>
            {
                w.FixedLiteral('a');
                w.FixedLiteral(257);
                w.Code(0, 5);
            });
            Assert.Equal("aaaa", Decode(z));
        }

        [Fact]
        public void FixedBlock_MatchReachingBeforeTheStartReadsZeros()
        {
            // 'a', then length 3 at distance 5 (code 4 + 1 extra bit = 0): pdf.js reads outside the data.
            byte[] z = FixedBlock(w =>
            {
                w.FixedLiteral('a');
                w.FixedLiteral(257);
                w.Code(4, 5);
                w.Bits(0, 1);
            });
            Assert.Equal("a\0\0\0", Decode(z));
        }

        [Fact]
        public void FixedBlock_InvalidDistanceCodeEndsTheStream()
        {
            // Distance code 30 is not part of the fixed table: "Bad encoding", data so far is kept.
            byte[] z = FixedBlock(w =>
            {
                w.FixedLiteral('a');
                w.FixedLiteral('b');
                w.FixedLiteral(257);
                w.Code(30, 5);
            });
            Assert.Equal("ab", Decode(z));
        }

        [Fact]
        public void Source_AndDict_AreTheWrappedStreams()
        {
            var dict = new Dict();
            var raw = new Stream(FilterTestUtil.Zlib(new byte[] { 1, 2, 3 }), 0, -1, dict);
            var s = new FlateStream(raw, 3);
            Assert.Same(raw, s.Source);
            Assert.Same(dict, s.Dict);
            Assert.Equal(new byte[] { 1, 2, 3 }, s.GetBytes());
        }

        // ------------------------------------------------------------------ real files

        private static readonly Regex StreamDict = new Regex(
            @"/Filter\s*/FlateDecode(?![^<>]*?/DecodeParms)[^<>]*?/Length\s+(\d+)(?!\s+\d+\s+R)[^<>]*?>>\s*stream\r?\n|" +
            @"/Length\s+(\d+)(?!\s+\d+\s+R)[^<>]*?/Filter\s*/FlateDecode(?![^<>]*?/DecodeParms)[^<>]*?>>\s*stream\r?\n",
            RegexOptions.CultureInvariant);

        [Theory]
        [InlineData("tracemonkey.pdf")]
        [InlineData("basicapi.pdf")]
        [InlineData("TAMReview.pdf")]
        public void Corpus_FlateStreamsMatchTheBclInflater(string file)
        {
            byte[] pdf = FilterTestUtil.ReadCorpusFile(file);
            string text = FilterTestUtil.Str(pdf);
            int checkedStreams = 0;
            foreach (Match m in StreamDict.Matches(text))
            {
                string len = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                int length = int.Parse(len);
                int start = m.Index + m.Length;
                if (length < 3 || start + length > pdf.Length) continue;

                var comp = new byte[length - 2];
                Array.Copy(pdf, start + 2, comp, 0, comp.Length);
                byte[] expected;
                try
                {
                    expected = FilterTestUtil.Inflate(comp);
                }
                catch (System.IO.InvalidDataException)
                {
                    continue; // damaged for the BCL too: nothing to compare with
                }

                byte[] actual = new FlateStream(new Stream(pdf, start, length), length).GetBytes();
                Assert.True(expected.Length == actual.Length && FilterTestUtil.Str(expected) == FilterTestUtil.Str(actual),
                    file + " stream at " + start);
                checkedStreams++;
            }
            Assert.True(checkedStreams > 5, "only " + checkedStreams + " streams were compared in " + file);
        }
    }
}
