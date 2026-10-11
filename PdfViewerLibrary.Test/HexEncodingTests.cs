using System;
using System.Text;
using PdfViewerLibrary;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests for <see cref="HexEncoding" />. GetBytes/ToString are the paths PrintingUtils uses.
    /// </summary>
    public class HexEncodingTests
    {
        [Theory]
        [InlineData('0')]
        [InlineData('9')]
        [InlineData('a')]
        [InlineData('f')]
        [InlineData('A')]
        [InlineData('F')]
        public void IsHexDigit_AcceptsHexDigits(char c)
        {
            Assert.True(HexEncoding.IsHexDigit(c));
        }

        [Theory]
        [InlineData('g')]
        [InlineData('G')]
        [InlineData('z')]
        [InlineData(' ')]
        [InlineData('-')]
        [InlineData('/')] // immediately below '0'
        [InlineData(':')] // immediately above '9'
        [InlineData('@')] // immediately below 'A'
        public void IsHexDigit_RejectsNonHexDigits(char c)
        {
            Assert.False(HexEncoding.IsHexDigit(c));
        }

        [Fact]
        public void InHexFormat_TrueForPureHexRegardlessOfCase()
        {
            Assert.True(HexEncoding.InHexFormat("DEADBEEF"));
            Assert.True(HexEncoding.InHexFormat("deadbeef"));
            Assert.True(HexEncoding.InHexFormat("0123456789aBcDeF"));
        }

        [Fact]
        public void InHexFormat_FalseWhenAnyCharacterIsNotHex()
        {
            Assert.False(HexEncoding.InHexFormat("DEADBEEG"));
            Assert.False(HexEncoding.InHexFormat("00 11"));
            Assert.False(HexEncoding.InHexFormat("0x00"));
        }

        [Theory]
        [InlineData("", 0)]
        [InlineData("00", 1)]
        [InlineData("0A1B", 2)]
        [InlineData("000", 1)]          // odd digit count: the trailing digit is discarded
        [InlineData("00-11-22", 3)]     // separators are ignored, not counted
        [InlineData("ZZZZ", 0)]         // nothing hex at all
        public void GetByteCount_CountsWholeBytesOnly(string input, int expected)
        {
            Assert.Equal(expected, HexEncoding.GetByteCount(input));
        }

        [Fact]
        public void GetBytes_ConvertsEachPairLeftToRight()
        {
            int discarded;
            var bytes = HexEncoding.GetBytes("0A1BFF", out discarded);

            Assert.Equal(new byte[] { 0x0A, 0x1B, 0xFF }, bytes);
            Assert.Equal(0, discarded);
        }

        [Fact]
        public void GetBytes_IsCaseInsensitive()
        {
            int discarded;
            Assert.Equal(
                HexEncoding.GetBytes("deadbeef", out discarded),
                HexEncoding.GetBytes("DEADBEEF", out discarded));
        }

        [Fact]
        public void GetBytes_CountsNonHexCharactersAsDiscarded()
        {
            int discarded;
            var bytes = HexEncoding.GetBytes("00-11-22", out discarded);

            Assert.Equal(new byte[] { 0x00, 0x11, 0x22 }, bytes);
            Assert.Equal(2, discarded);
        }

        [Fact]
        public void GetBytes_DiscardsTheTrailingDigitOfAnOddLengthString()
        {
            int discarded;
            var bytes = HexEncoding.GetBytes("ABC", out discarded);

            Assert.Equal(new byte[] { 0xAB }, bytes);
            Assert.Equal(1, discarded);
        }

        [Fact]
        public void GetBytes_ReturnsEmptyForEmptyInput()
        {
            int discarded;
            var bytes = HexEncoding.GetBytes("", out discarded);

            Assert.Empty(bytes);
            Assert.Equal(0, discarded);
        }

        [Theory]
        [InlineData("")]
        [InlineData("00")]
        [InlineData("0A1BFF")]
        [InlineData("ABC")]
        [InlineData("00-11-22")]
        [InlineData("ZZZZ")]
        public void GetBytes_LengthAlwaysAgreesWithGetByteCount(string input)
        {
            int discarded;
            Assert.Equal(HexEncoding.GetByteCount(input), HexEncoding.GetBytes(input, out discarded).Length);
        }

        [Fact]
        public void ToString_FormatsEveryByteAsTwoUppercaseDigits()
        {
            Assert.Equal("000FFF", HexEncoding.ToString(new byte[] { 0x00, 0x0F, 0xFF }));
            Assert.Equal("", HexEncoding.ToString(new byte[0]));
        }

        [Fact]
        public void ToString_ThenGetBytes_RoundTripsEveryByteValue()
        {
            var all = new byte[256];
            for (var i = 0; i < all.Length; i++)
            {
                all[i] = (byte)i;
            }

            int discarded;
            Assert.Equal(all, HexEncoding.GetBytes(HexEncoding.ToString(all), out discarded));
            Assert.Equal(0, discarded);
        }
    }
}
