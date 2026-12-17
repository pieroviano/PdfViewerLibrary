// Tests for the QM arithmetic decoder (port of pdf.js src/core/arithmetic_decoder.js). The reference sequence is the
// test sequence of ITU-T T.88 (JBIG2) Annex H.2, which uses one context.
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    public class ArithmeticDecoderTests
    {
        // T.88 H.2: encoded data (ends with the 0xFF 0xAC marker) and the 256 decoded bits.
        private static readonly byte[] Encoded =
        {
            0x84, 0xC7, 0x3B, 0xFC, 0xE1, 0xA1, 0x43, 0x04, 0x02, 0x20, 0x00, 0x00, 0x41, 0x0D, 0xBB, 0x86,
            0xF4, 0x31, 0x7F, 0xFF, 0x88, 0xFF, 0x37, 0x47, 0x1A, 0xDB, 0x6A, 0xDF, 0xFF, 0xAC,
        };

        private static readonly byte[] Decoded =
        {
            0x00, 0x02, 0x00, 0x51, 0x00, 0x00, 0x00, 0xC0, 0x03, 0x52, 0x87, 0x2A, 0xAA, 0xAA, 0xAA, 0xAA,
            0x82, 0xC0, 0x20, 0x00, 0xFC, 0xD7, 0x9E, 0xF6, 0xBF, 0x7F, 0xED, 0x90, 0x4F, 0x46, 0xA3, 0xBF,
        };

        private static byte[] DecodeBits(byte[] data, int start, int end, int bitCount, byte[] contexts, int pos)
        {
            var decoder = new ArithmeticDecoder(data, start, end);
            var bytes = new byte[(bitCount + 7) / 8];
            for (int i = 0; i < bitCount; i++)
            {
                if (decoder.ReadBit(contexts, pos) != 0) bytes[i >> 3] |= (byte)(0x80 >> (i & 7));
            }
            return bytes;
        }

        [Fact]
        public void DecodesTheT88AnnexHTestSequence()
        {
            byte[] result = DecodeBits(Encoded, 0, Encoded.Length, 256, new byte[1], 0);
            Assert.Equal(Decoded, result);
        }

        [Fact]
        public void DecodesTheSequenceFromAnOffsetInsideALargerArray()
        {
            var padded = new byte[Encoded.Length + 10];
            System.Array.Copy(Encoded, 0, padded, 4, Encoded.Length);
            byte[] result = DecodeBits(padded, 4, 4 + Encoded.Length, 256, new byte[1], 0);
            Assert.Equal(Decoded, result);
        }

        [Fact]
        public void UsesTheContextOnlyAtTheGivenPosition()
        {
            var contexts = new byte[8];
            DecodeBits(Encoded, 0, Encoded.Length, 256, contexts, 5);
            for (int i = 0; i < contexts.Length; i++)
            {
                if (i == 5) Assert.NotEqual(0, contexts[i]);
                else Assert.Equal(0, contexts[i]);
            }
        }

        [Fact]
        public void ContextStateIsPackedAsIndexAndMps()
        {
            var contexts = new byte[1];
            var decoder = new ArithmeticDecoder(Encoded, 0, Encoded.Length);
            // The first decision of the sequence is 0 and moves the context out of state 0.
            Assert.Equal(0, decoder.ReadBit(contexts, 0));
            Assert.True((contexts[0] >> 1) >= 0 && (contexts[0] >> 1) <= 46);
            Assert.Equal(0, contexts[0] & 1);
        }

        [Fact]
        public void DecodingTheSameDataTwiceIsDeterministic()
        {
            byte[] a = DecodeBits(Encoded, 0, Encoded.Length, 100, new byte[1], 0);
            byte[] b = DecodeBits(Encoded, 0, Encoded.Length, 100, new byte[1], 0);
            Assert.Equal(a, b);
        }

        [Fact]
        public void ReadingPastTheEndOfDataDoesNotThrow()
        {
            var decoder = new ArithmeticDecoder(new byte[] { 0x12 }, 0, 1);
            var contexts = new byte[4];
            for (int i = 0; i < 5000; i++) decoder.ReadBit(contexts, i & 3);
        }

        [Fact]
        public void EmptyInputDoesNotThrow()
        {
            var decoder = new ArithmeticDecoder(new byte[0], 0, 0);
            var contexts = new byte[1];
            for (int i = 0; i < 100; i++) decoder.ReadBit(contexts, 0);
        }

        [Fact]
        public void ContextPositionOutsideTheTableReadsAsInitialStateAndIsNotStored()
        {
            // Int8Array semantics in pdf.js: out-of-range reads are state 0 / MPS 0 and writes are dropped.
            var contexts = new byte[2];
            var decoder = new ArithmeticDecoder(Encoded, 0, Encoded.Length);
            int bit = decoder.ReadBit(contexts, 100);
            var reference = new ArithmeticDecoder(Encoded, 0, Encoded.Length);
            Assert.Equal(reference.ReadBit(new byte[1], 0), bit);
            Assert.Equal(new byte[2], contexts);
            decoder.ReadBit(contexts, -1);
            Assert.Equal(new byte[2], contexts);
        }
    }
}
