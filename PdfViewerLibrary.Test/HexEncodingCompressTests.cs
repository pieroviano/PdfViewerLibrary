using System;
using System.Text;
using PdfViewerLibrary;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests for <see cref="HexEncoding.CompressHex" />.
    /// Correctness is asserted by round-tripping through a reference decoder built from the
    /// same count tables the class itself declares (Zebra ACS: G-Y = 1-19, g-z = 20-400).
    /// </summary>
    public class HexEncodingCompressTests
    {
        /// <summary>
        /// Expands a Zebra-ACS compressed string back to its original characters.
        /// </summary>
        private static string Decompress(string compressed)
        {
            var sb = new StringBuilder();
            var count = 0;
            foreach (var c in compressed)
            {
                if (c >= 'g' && c <= 'z')
                {
                    count += (c - 'g' + 1) * 20;
                }
                else if (c >= 'G' && c <= 'Y')
                {
                    count += c - 'G' + 1;
                }
                else
                {
                    sb.Append(new string(c, count == 0 ? 1 : count));
                    count = 0;
                }
            }

            return sb.ToString();
        }

        [Theory]
        [InlineData("A")]
        [InlineData("AB")]
        [InlineData("AAA")]
        [InlineData("AAABBB")]
        [InlineData("ABABAB")]
        [InlineData("0A1BFF")]
        [InlineData("DEADBEEF")]
        public void CompressHex_RoundTripsThroughTheReferenceDecoder(string input)
        {
            Assert.Equal(input, Decompress(HexEncoding.CompressHex(input)));
        }

        [Theory]
        [InlineData(19)]
        [InlineData(20)]
        [InlineData(21)]
        [InlineData(25)]
        [InlineData(400)]
        [InlineData(419)]
        [InlineData(450)]  // exercises the long-run splitting path
        [InlineData(1000)]
        public void CompressHex_RoundTripsLongRuns(int runLength)
        {
            var input = new string('A', runLength);

            Assert.Equal(input, Decompress(HexEncoding.CompressHex(input)));
        }

        [Fact]
        public void CompressHex_KeepsTheFinalRun()
        {
            // the run at the end of the input must be emitted, not dropped
            Assert.Equal("BBB", Decompress(HexEncoding.CompressHex("AAABBB")).Substring(3));
        }

        [Fact]
        public void CompressHex_ReturnsEmptyForEmptyInput()
        {
            Assert.Equal("", HexEncoding.CompressHex(""));
        }

        [Fact]
        public void CompressHex_IsShorterThanTheInputForALongRun()
        {
            // the whole point of the method: a long run must actually compress
            var input = new string('A', 100);

            Assert.True(HexEncoding.CompressHex(input).Length < input.Length);
        }
    }
}
