using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    public class LzwStreamTests
    {
        private static byte[] Decode(byte[] encoded, int earlyChange = 1)
        {
            return new LzwStream(new Stream(encoded), 0, earlyChange).GetBytes();
        }

        /// <summary>
        /// Straightforward LZW encoder (clear code first, EOD last). The code width follows the decoder's table
        /// size, which is one entry behind the encoder's.
        /// </summary>
        internal static byte[] Encode(byte[] data, int earlyChange, bool eod = true, int resetAt = 4093)
        {
            var bits = new List<byte>();
            int acc = 0, n = 0;
            Action<int, int> emit = (code, width) =>
            {
                acc = (acc << width) | code;
                n += width;
                while (n >= 8)
                {
                    bits.Add((byte)((acc >> (n - 8)) & 0xff));
                    n -= 8;
                }
                acc &= (1 << n) - 1;
            };

            int width9 = 9;
            var table = new Dictionary<string, int>();
            int encNext = 258;
            int emitted = 0;
            Action<int> emitCode = code =>
            {
                emit(code, width9);
                emitted++;
                int decoderNext = 257 + emitted;
                int x = decoderNext + earlyChange;
                if ((x & (x - 1)) == 0 && x >= 512) width9 = Math.Min((int)Math.Round(Math.Log(x, 2)) + 1, 12);
            };

            emit(256, width9);
            string w = string.Empty;
            foreach (byte b in data)
            {
                string wc = w + (char)b;
                if (wc.Length == 1 || table.ContainsKey(wc))
                {
                    w = wc;
                    continue;
                }
                emitCode(w.Length == 1 ? w[0] : table[w]);
                table[wc] = encNext++;
                w = string.Empty + (char)b;
                if (encNext >= resetAt)
                {
                    emit(256, width9);
                    width9 = 9;
                    table.Clear();
                    encNext = 258;
                    emitted = 0;
                }
            }
            if (w.Length > 0) emitCode(w.Length == 1 ? w[0] : table[w]);
            if (eod) emit(257, width9);
            if (n > 0) bits.Add((byte)((acc << (8 - n)) & 0xff));
            return bits.ToArray();
        }

        [Fact]
        public void PdfSpecExample()
        {
            // ISO 32000 7.4.4.2: "-----A---B".
            byte[] encoded = { 0x80, 0x0b, 0x60, 0x50, 0x22, 0x0c, 0x0c, 0x85, 0x01 };
            Assert.Equal("-----A---B", FilterTestUtil.Str(Decode(encoded)));
        }

        [Fact]
        public void EmptyData_ClearThenEod()
        {
            // 256, 257 in 9 bits each.
            Assert.Empty(Decode(new byte[] { 0x80, 0x40, 0x40 }));
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(1, 0)]
        [InlineData(10, 0)]
        [InlineData(10, 1)]
        [InlineData(600, 1)]
        [InlineData(600, 0)]
        [InlineData(5000, 1)]
        [InlineData(5000, 0)]
        [InlineData(100000, 1)]
        [InlineData(100000, 0)]
        public void RoundTrip_TextData_WithBothEarlyChangeValues(int length, int earlyChange)
        {
            byte[] data = FilterTestUtil.Text(length, length);
            Assert.Equal(FilterTestUtil.Str(data), FilterTestUtil.Str(Decode(Encode(data, earlyChange), earlyChange)));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void RoundTrip_RandomDataCrossesAllCodeWidthsAndTableResets(int earlyChange)
        {
            byte[] data = FilterTestUtil.Random(60000, 11 + earlyChange);
            Assert.Equal(FilterTestUtil.Str(data), FilterTestUtil.Str(Decode(Encode(data, earlyChange), earlyChange)));
        }

        [Fact]
        public void RoundTrip_RunsOfOneByteUseTheKwKwKCase()
        {
            var data = new byte[3000];
            for (int i = 0; i < data.Length; i++) data[i] = 7;
            Assert.Equal(FilterTestUtil.Str(data), FilterTestUtil.Str(Decode(Encode(data, 1), 1)));
        }

        [Fact]
        public void EarlyChange_MismatchCorruptsTheData()
        {
            byte[] data = FilterTestUtil.Text(5000, 3);
            byte[] encoded = Encode(data, 1);
            Assert.NotEqual(FilterTestUtil.Str(data), FilterTestUtil.Str(Decode(encoded, 0)));
        }

        [Fact]
        public void MissingEod_PdfJsKeepsDecodingNullCodesAsZeroBytes()
        {
            // Quirk kept from pdf.js: past the end of the data, readBits() returns null, which compares below 256
            // and is stored as 0, so the rest of the 512-code block is filled with zero bytes.
            byte[] data = FilterTestUtil.Text(300, 2);
            byte[] decoded = Decode(Encode(data, 1, eod: false));
            Assert.True(decoded.Length > data.Length);
            Assert.Equal(FilterTestUtil.Str(data), FilterTestUtil.Str(decoded).Substring(0, data.Length));
            for (int i = data.Length + 1; i < decoded.Length; i++) Assert.Equal(0, decoded[i]);
        }

        [Fact]
        public void BytesAfterEod_AreIgnored()
        {
            byte[] enc = Encode(Bytes("abcabcabc"), 1);
            var withTrailer = new byte[enc.Length + 5];
            Array.Copy(enc, withTrailer, enc.Length);
            for (int i = enc.Length; i < withTrailer.Length; i++) withTrailer[i] = 0xff;
            Assert.Equal("abcabcabc", FilterTestUtil.Str(Decode(withTrailer)));
        }

        [Fact]
        public void ClearCodeMidStream_ResetsTheTable()
        {
            // 256, 'a', 'b', 256, 'c', 'd', 257 -- all 9 bits.
            var w = new List<int> { 256, 'a', 'b', 256, 'c', 'd', 257 };
            Assert.Equal("abcd", FilterTestUtil.Str(Decode(PackNine(w))));
        }

        [Fact]
        public void InvalidCodes_DoNotThrow()
        {
            // A code far beyond the dictionary right after the clear code.
            Assert.Single(Decode(PackNine(new List<int> { 256, 300, 257 })));
        }

        private static byte[] Bytes(string s)
        {
            return FilterTestUtil.Bytes(s);
        }

        private static byte[] PackNine(List<int> codes)
        {
            var bytes = new List<byte>();
            int acc = 0, n = 0;
            foreach (int c in codes)
            {
                acc = (acc << 9) | c;
                n += 9;
                while (n >= 8)
                {
                    bytes.Add((byte)((acc >> (n - 8)) & 0xff));
                    n -= 8;
                }
                acc &= (1 << n) - 1;
            }
            if (n > 0) bytes.Add((byte)((acc << (8 - n)) & 0xff));
            return bytes.ToArray();
        }

        [Fact]
        public void Source_AndDict()
        {
            var dict = new Dict();
            var raw = new Stream(Encode(Bytes("xyz"), 1), 0, -1, dict);
            var s = new LzwStream(raw, 0, 1);
            Assert.Same(raw, s.Source);
            Assert.Same(dict, s.Dict);
            Assert.Equal("xyz", s.GetString());
        }
    }
}
