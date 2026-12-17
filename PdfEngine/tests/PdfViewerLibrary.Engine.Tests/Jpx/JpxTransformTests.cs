// Unit tests of the wavelet transforms and of the arithmetic decoder ported from pdf.js v3.11.174
// (src/core/jpx.js, src/core/arithmetic_decoder.js; commit ce871674, Apache-2.0, Copyright Mozilla Foundation).
using System;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Jpx
{
    public class JpxTransformTests
    {
        private const int Padding = 4;

        private static float[] Padded(params float[] values)
        {
            var buffer = new float[values.Length + 2 * Padding];
            Array.Copy(values, 0, buffer, Padding, values.Length);
            return buffer;
        }

        private static float[] Unpadded(float[] buffer, int length)
        {
            var result = new float[length];
            Array.Copy(buffer, Padding, result, 0, length);
            return result;
        }

        [Fact]
        public void ReversibleFilterInvertsTheForward53Transform()
        {
            // Forward 5/3 of [10, 20, 30, 40] with symmetric extension gives the interleaved [10, 0, 33, 10]:
            // H0 = 20 - (10+30)/2 = 0, H1 = 40 - (30+30)/2 = 10, L0 = 10 + (0+0+2)/4 = 10, L1 = 30 + (0+10+2)/4 = 33.
            float[] x = Padded(10, 0, 33, 10);
            JpxTransform.Extend(x, Padding, 4);
            new JpxReversibleTransform().Filter(x, Padding, 4);
            Assert.Equal(new float[] { 10, 20, 30, 40 }, Unpadded(x, 4));
        }

        [Fact]
        public void ReversibleFilterHandlesNegativeValuesWithFloorShifts()
        {
            // Forward 5/3 of [-5, 7, -3, 2]: H0 = 7 - floor((-5-3)/2) = 11, H1 = 2 - floor((-3-3)/2) = 5,
            // L0 = -5 + floor((11+11+2)/4) = 1, L1 = -3 + floor((11+5+2)/4) = 1.
            float[] x = Padded(1, 11, 1, 5);
            JpxTransform.Extend(x, Padding, 4);
            new JpxReversibleTransform().Filter(x, Padding, 4);
            Assert.Equal(new float[] { -5, 7, -3, 2 }, Unpadded(x, 4));
        }

        [Fact]
        public void IrreversibleFilterKeepsAConstantSignal()
        {
            // A constant has only low-pass content: the analysis low-pass has unit DC gain.
            float[] x = Padded(100, 0, 100, 0, 100, 0, 100, 0);
            JpxTransform.Extend(x, Padding, 8);
            new JpxIrreversibleTransform().Filter(x, Padding, 8);
            float[] result = Unpadded(x, 8);
            for (int i = 0; i < result.Length; i++)
            {
                Assert.InRange(result[i], 99.99f, 100.01f);
            }
        }

        [Fact]
        public void ExtendMirrorsTheBorders()
        {
            float[] x = Padded(1, 2, 3, 4, 5);
            JpxTransform.Extend(x, Padding, 5);
            // left: 2 3 4 5 | right: 4 3 2 1 (whole-sample symmetric extension)
            Assert.Equal(new float[] { 5, 4, 3, 2, 1, 2, 3, 4, 5, 4, 3, 2, 1 }, x);
        }

        [Fact]
        public void IterateReconstructsAConstantImage()
        {
            // LL = 8 and no detail: a constant 2x2 image of 8.
            var ll = new JpxSubbandLevel { Width = 1, Height = 1, Items = new float[] { 8 } };
            var detail = new JpxSubbandLevel { Width = 2, Height = 2, Items = new float[4] };
            JpxSubbandLevel result = new JpxReversibleTransform().Calculate(new[] { ll, detail }, 0, 0);
            Assert.Equal(2, result.Width);
            Assert.Equal(2, result.Height);
            Assert.Equal(new float[] { 8, 8, 8, 8 }, result.Items);
        }

        [Fact]
        public void IterateInterleavesTheDetailBands()
        {
            // 2x1: LL = 10, HL = 6 (odd column). Row filter on [10, 6]: x0 -= (6+6+2)>>2 = 3 -> 7; x1 += (7+7)>>1 -> 13.
            var ll = new JpxSubbandLevel { Width = 1, Height = 1, Items = new float[] { 10 } };
            var detail = new JpxSubbandLevel { Width = 2, Height = 1, Items = new float[] { 0, 6 } };
            JpxSubbandLevel result = new JpxReversibleTransform().Calculate(new[] { ll, detail }, 0, 0);
            Assert.Equal(new float[] { 7, 13 }, result.Items);
        }

        [Fact]
        public void SingleSampleDimensionsAreHalvedWhenTheOriginIsOdd()
        {
            var ll = new JpxSubbandLevel { Width = 1, Height = 1, Items = new float[] { 8 } };
            var detail = new JpxSubbandLevel { Width = 1, Height = 1, Items = new float[1] };
            Assert.Equal(new float[] { 8 }, new JpxReversibleTransform().Calculate(new[] { ll, detail }, 0, 0).Items);

            ll = new JpxSubbandLevel { Width = 1, Height = 1, Items = new float[] { 8 } };
            detail = new JpxSubbandLevel { Width = 1, Height = 1, Items = new float[1] };
            Assert.Equal(new float[] { 2 }, new JpxReversibleTransform().Calculate(new[] { ll, detail }, 1, 1).Items);
        }

        [Fact]
        public void SingleLevelIsReturnedUnchanged()
        {
            var ll = new JpxSubbandLevel { Width = 2, Height = 1, Items = new float[] { 1, 2 } };
            JpxSubbandLevel result = new JpxIrreversibleTransform().Calculate(new[] { ll }, 0, 0);
            Assert.Same(ll, result);
        }

        [Theory]
        [InlineData(3.7, 3)]
        [InlineData(-3.7, -3)]
        [InlineData(double.NaN, 0)]
        [InlineData(4294967296.0 + 5, 5)]
        [InlineData(2147483648.0, int.MinValue)]
        public void ToInt32FollowsEcmaScript(double value, int expected)
        {
            Assert.Equal(expected, JpxTransform.ToInt32(value));
        }

        [Fact]
        public void ArithmeticDecoderDecodesTheItuT88TestSequence()
        {
            // ITU-T T.88 Annex H.2 test sequence (the QM coder is shared by JBIG2 and JPEG 2000).
            byte[] encoded =
            {
                0x84, 0xC7, 0x3B, 0xFC, 0xE1, 0xA1, 0x43, 0x04, 0x02, 0x20, 0x00, 0x00, 0x41, 0x0D, 0xBB, 0x86,
                0xF4, 0x31, 0x7F, 0xFF, 0x88, 0xFF, 0x37, 0x47, 0x1A, 0xDB, 0x6A, 0xDF, 0xFF, 0xAC,
            };
            byte[] expected =
            {
                0x00, 0x02, 0x00, 0x51, 0x00, 0x00, 0x00, 0xC0, 0x03, 0x52, 0x87, 0x2A, 0xAA, 0xAA, 0xAA, 0xAA,
                0x82, 0xC0, 0x20, 0x00, 0xFC, 0xD7, 0x9E, 0xF6, 0xBF, 0x7F, 0xED, 0x90, 0x4F, 0x46, 0xA3, 0xBF,
            };
            var decoder = new ArithmeticDecoder(encoded, 0, encoded.Length);
            var contexts = new byte[1];
            var actual = new byte[expected.Length];
            for (int i = 0; i < actual.Length; i++)
            {
                int value = 0;
                for (int bit = 0; bit < 8; bit++)
                {
                    value = (value << 1) | decoder.ReadBit(contexts, 0);
                }
                actual[i] = (byte)value;
            }
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void ArithmeticDecoderToleratesAnEmptyBuffer()
        {
            var decoder = new ArithmeticDecoder(new byte[0], 0, 0);
            var contexts = new byte[1];
            for (int i = 0; i < 64; i++)
            {
                int bit = decoder.ReadBit(contexts, 0);
                Assert.True(bit == 0 || bit == 1);
            }
        }
    }
}
