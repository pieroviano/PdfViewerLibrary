using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    public class AsciiFiltersTests
    {
        private static string A85(string encoded)
        {
            return FilterTestUtil.Str(new Ascii85Stream(new StringStream(encoded), 0).GetBytes());
        }

        private static string Hex(string encoded)
        {
            return FilterTestUtil.Str(new AsciiHexStream(new StringStream(encoded), 0).GetBytes());
        }

        private static string RunLength(params int[] bytes)
        {
            var b = new byte[bytes.Length];
            for (int i = 0; i < b.Length; i++) b[i] = (byte)bytes[i];
            return FilterTestUtil.Str(new RunLengthStream(new Stream(b), 0).GetBytes());
        }

        private static string EncodeA85(byte[] data, bool useZ = true)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < data.Length; i += 4)
            {
                int n = Math.Min(4, data.Length - i);
                long v = 0;
                for (int k = 0; k < 4; k++) v = (v << 8) | (k < n ? data[i + k] : (byte)0);
                if (n == 4 && v == 0 && useZ)
                {
                    sb.Append('z');
                    continue;
                }
                var chars = new char[5];
                for (int k = 4; k >= 0; k--)
                {
                    chars[k] = (char)(v % 85 + 33);
                    v /= 85;
                }
                sb.Append(chars, 0, n + 1);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ ASCII85

        [Fact]
        public void A85_KnownGroup()
        {
            Assert.Equal("Man ", A85("9jqo^~>"));
        }

        [Fact]
        public void A85_ZExpandsToFourZeroBytes()
        {
            Assert.Equal("\0\0\0\0Man \0\0\0\0", A85("z9jqo^z~>"));
        }

        [Fact]
        public void A85_WhitespaceIsIgnoredEverywhere()
        {
            Assert.Equal("Man Man ", A85("  9j\nqo\r^ 9\tj q\r\no ^ \n~>"));
        }

        [Fact]
        public void A85_PartialFinalGroup()
        {
            Assert.Equal("Ma", A85("9jn~>"));
            Assert.Equal("M", A85("9j~>"));
            Assert.Equal("Man", A85("9jqo~>"));
        }

        [Fact]
        public void A85_EndsAtEndOfDataWithoutTerminator()
        {
            Assert.Equal("Man ", A85("9jqo^"));
            Assert.Equal("Man Ma", A85("9jqo^9jn"));
        }

        [Fact]
        public void A85_Empty()
        {
            Assert.Equal(string.Empty, A85("~>"));
            Assert.Equal(string.Empty, A85(""));
            Assert.Equal(string.Empty, A85("  \n "));
        }

        [Fact]
        public void A85_DataAfterTerminatorIsIgnored()
        {
            Assert.Equal("Man ", A85("9jqo^~>9jqo^"));
        }

        [Fact]
        public void A85_LoneTildeInTheMiddleOfAGroupEndsTheData()
        {
            Assert.Equal("Ma", A85("9jn~xyz"));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(1000)]
        [InlineData(4097)]
        public void A85_RoundTrip(int length)
        {
            byte[] data = FilterTestUtil.Random(length, length);
            Assert.Equal(FilterTestUtil.Str(data), A85(EncodeA85(data) + "~>"));
        }

        [Fact]
        public void A85_RoundTrip_WithZeroRunsAndLineBreaks()
        {
            var data = new byte[41];
            data[0] = 1;
            data[37] = 200;
            string encoded = EncodeA85(data);
            Assert.Contains("z", encoded);
            var wrapped = new StringBuilder();
            for (int i = 0; i < encoded.Length; i += 7) wrapped.Append(encoded, i, Math.Min(7, encoded.Length - i)).Append("\r\n");
            Assert.Equal(FilterTestUtil.Str(data), A85(wrapped + "~>"));
        }

        [Fact]
        public void A85_BoundaryAtBufferGrowth()
        {
            // 600 groups cross the 512-byte initial buffer.
            byte[] data = FilterTestUtil.Random(2400, 3);
            var s = new Ascii85Stream(new StringStream(EncodeA85(data, useZ: false) + "~>"), 0);
            Assert.Equal(data, s.GetBytes());
        }

        // ------------------------------------------------------------------ ASCIIHex

        [Fact]
        public void Hex_Basic()
        {
            Assert.Equal("Hello", Hex("48656C6c6F>"));
        }

        [Fact]
        public void Hex_WhitespaceAndGarbageAreIgnored()
        {
            Assert.Equal("Hello", Hex("48 65\n6C\t6c\r6F zz>"));
        }

        [Fact]
        public void Hex_OddNumberOfDigitsPadsWithZero()
        {
            Assert.Equal("\x70", Hex("7>"));
            Assert.Equal("A\x40", Hex("414>"));
            // Without ">" a dangling digit is dropped (pdf.js only flushes it when the terminator was seen).
            Assert.Equal("A", Hex("4 1 4"));
        }

        [Fact]
        public void Hex_StopsAtGreaterThan()
        {
            Assert.Equal("AB", Hex("4142>4344"));
        }

        [Fact]
        public void Hex_EmptyAndTerminatorOnly()
        {
            Assert.Equal(string.Empty, Hex(""));
            Assert.Equal(string.Empty, Hex(">"));
            Assert.Equal(string.Empty, Hex("  \n"));
        }

        [Fact]
        public void Hex_AllDigitsCaseInsensitive()
        {
            Assert.Equal("\x01\x23\x45\x67\x89\xab\xcd\xef\xAB\xCD\xEF", Hex("0123456789abcdefABCDEF"));
        }

        [Theory]
        [InlineData(7999)]
        [InlineData(8000)]
        [InlineData(8001)]
        [InlineData(20001)]
        public void Hex_AcrossUpstreamBlocks(int digits)
        {
            // The input is read 8000 bytes at a time: a pair can be split between two blocks.
            byte[] data = FilterTestUtil.Random((digits + 1) / 2, digits);
            var sb = new StringBuilder();
            foreach (byte b in data) sb.Append(b.ToString("x2"));
            string hex = sb.ToString(0, digits);
            string expected = FilterTestUtil.Str(data);
            if (digits % 2 == 1) expected = expected.Substring(0, expected.Length - 1) + (char)(data[data.Length - 1] & 0xf0);
            Assert.Equal(expected, Hex(hex + ">"));
        }

        // ------------------------------------------------------------------ RunLength

        [Fact]
        public void RunLength_LiteralRun()
        {
            Assert.Equal("abc", RunLength(2, 'a', 'b', 'c', 128));
        }

        [Fact]
        public void RunLength_RepeatRun()
        {
            Assert.Equal("xxx", RunLength(254, 'x', 128));
            Assert.Equal(new string('y', 128), RunLength(129, 'y', 128));
            Assert.Equal("yy", RunLength(255, 'y').Substring(0, 2));
        }

        [Fact]
        public void RunLength_MixedRuns()
        {
            Assert.Equal("abcxxxd", RunLength(2, 'a', 'b', 'c', 254, 'x', 0, 'd', 128));
        }

        [Fact]
        public void RunLength_SingleByteLiteral()
        {
            Assert.Equal("q", RunLength(0, 'q', 128));
        }

        [Fact]
        public void RunLength_MaxLiteralRun()
        {
            var input = new List<int> { 127 };
            for (int i = 0; i < 128; i++) input.Add(i);
            input.Add(128);
            string decoded = RunLength(input.ToArray());
            Assert.Equal(128, decoded.Length);
            Assert.Equal((char)127, decoded[127]);
        }

        [Fact]
        public void RunLength_EodStopsDecodingEvenWithTrailingData()
        {
            Assert.Equal("a", RunLength(0, 'a', 128, 0, 'b'));
        }

        [Fact]
        public void RunLength_EndsWithoutEodMarker()
        {
            Assert.Equal("ab", RunLength(0, 'a', 0, 'b'));
        }

        [Fact]
        public void RunLength_IncompleteHeaderEndsTheStream()
        {
            Assert.Equal("a", RunLength(0, 'a', 5));
            Assert.Equal(string.Empty, RunLength());
        }

        [Fact]
        public void RunLength_TruncatedLiteralRunKeepsTheDeclaredLength()
        {
            // pdf.js advances by n even when fewer bytes are left, leaving zeros.
            Assert.Equal("ab\0\0", RunLength(3, 'a', 'b').Substring(0, 4));
        }

        [Fact]
        public void RunLength_LargeRepeatedData()
        {
            var input = new List<int>();
            for (int i = 0; i < 1000; i++)
            {
                input.Add(129);
                input.Add(i & 0xff);
            }
            input.Add(128);
            string decoded = RunLength(input.ToArray());
            Assert.Equal(128000, decoded.Length);
            Assert.Equal((char)(999 & 0xff), decoded[128 * 999 + 5]);
        }
    }
}
