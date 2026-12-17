// Test case "should decode simple predictor data" ported from pdf.js test/unit/stream_spec.js (commit 79cabe36),
// Apache-2.0. Copyright Mozilla Foundation. The remaining cases are new.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    public class PredictorStreamTests
    {
        private static Dict Params(int predictor, int colors = 1, int bpc = 8, int columns = 1)
        {
            return FilterTestUtil.MakeDict("Predictor", predictor, "Colors", colors, "BitsPerComponent", bpc, "Columns", columns);
        }

        private static byte[] Run(byte[] input, Dict p)
        {
            var src = new Stream(input, 0, input.Length, p);
            return PredictorStream.Create(src, input.Length, p).GetBytes();
        }

        [Fact]
        public void Spec_SimplePredictorData()
        {
            Dict dict = Params(12, 1, 8, 2);
            var input = new Stream(new byte[] { 2, 100, 3, 2, 1, 255, 2, 1, 255 }, 0, 9, dict);
            BaseStream predictor = PredictorStream.Create(input, 9, dict);
            Assert.Equal(new byte[] { 100, 3, 101, 2, 102, 1 }, predictor.GetBytes(6));
        }

        [Fact]
        public void NoPrediction_ReturnsTheSameStream()
        {
            var src = new StringStream("abc");
            Assert.Same(src, PredictorStream.Create(src, 3, null));
            Assert.Same(src, PredictorStream.Create(src, 3, new Dict()));
            Assert.Same(src, PredictorStream.Create(src, 3, FilterTestUtil.MakeDict("Predictor", 1)));
            Assert.Same(src, PredictorStream.Create(src, 3, FilterTestUtil.MakeDict("Predictor", 0)));
        }

        [Theory]
        [InlineData(3)]
        [InlineData(9)]
        [InlineData(16)]
        [InlineData(100)]
        public void UnsupportedPredictor_Throws(int predictor)
        {
            var ex = Assert.Throws<FormatError>(() => PredictorStream.Create(new StringStream("abc"), 3, Params(predictor)));
            Assert.Contains("Unsupported predictor", ex.Message);
        }

        [Fact]
        public void InvalidGeometry_Throws()
        {
            Assert.Throws<FormatError>(() => PredictorStream.Create(new StringStream("abc"), 3, Params(12, 1, 8, -4)));
            Assert.Throws<FormatError>(() => PredictorStream.Create(new StringStream("abc"), 3, Params(12, 1, 8, int.MaxValue)));
        }

        [Fact]
        public void Defaults_AreOneColorEightBitsOneColumn()
        {
            // Predictor 11 (Sub) with all geometry defaulted: rows of one byte.
            byte[] decoded = Run(new byte[] { 1, 5, 1, 6 }, FilterTestUtil.MakeDict("Predictor", 11));
            Assert.Equal(new byte[] { 5, 6 }, decoded);
        }

        [Fact]
        public void BpcAbbreviationIsAccepted()
        {
            Dict d = FilterTestUtil.MakeDict("Predictor", 2, "BPC", 16, "Columns", 2);
            byte[] decoded = Run(new byte[] { 0x01, 0x00, 0x00, 0xff }, d);
            Assert.Equal(new byte[] { 0x01, 0x00, 0x01, 0xff }, decoded);
        }

        // ------------------------------------------------------------------ PNG

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            return pb <= pc ? b : c;
        }

        /// <summary>PNG-filters rows, row r using filter types[r % types.Length].</summary>
        private static byte[] PngEncode(byte[] raw, int rowBytes, int pixBytes, int[] types)
        {
            int rows = raw.Length / rowBytes;
            var output = new List<byte>();
            for (int r = 0; r < rows; r++)
            {
                int type = types[r % types.Length];
                output.Add((byte)type);
                for (int i = 0; i < rowBytes; i++)
                {
                    int x = raw[r * rowBytes + i];
                    int a = i >= pixBytes ? raw[r * rowBytes + i - pixBytes] : 0;
                    int b = r > 0 ? raw[(r - 1) * rowBytes + i] : 0;
                    int c = r > 0 && i >= pixBytes ? raw[(r - 1) * rowBytes + i - pixBytes] : 0;
                    int pred;
                    switch (type)
                    {
                        case 0: pred = 0; break;
                        case 1: pred = a; break;
                        case 2: pred = b; break;
                        case 3: pred = (a + b) >> 1; break;
                        default: pred = Paeth(a, b, c); break;
                    }
                    output.Add((byte)(x - pred));
                }
            }
            return output.ToArray();
        }

        [Theory]
        [InlineData(1, 8, 5, 0)]
        [InlineData(1, 8, 5, 1)]
        [InlineData(1, 8, 5, 2)]
        [InlineData(1, 8, 5, 3)]
        [InlineData(1, 8, 5, 4)]
        [InlineData(3, 8, 7, 4)]
        [InlineData(3, 8, 7, 3)]
        [InlineData(4, 8, 6, 1)]
        [InlineData(3, 16, 4, 4)]
        [InlineData(1, 16, 9, 3)]
        [InlineData(1, 1, 37, 4)]
        [InlineData(3, 4, 5, 1)]
        [InlineData(1, 2, 13, 2)]
        public void Png_EachFilterType_RoundTrips(int colors, int bpc, int columns, int type)
        {
            int pixBytes = (colors * bpc + 7) >> 3;
            int rowBytes = (columns * colors * bpc + 7) >> 3;
            byte[] raw = FilterTestUtil.Random(rowBytes * 6, colors * 100 + bpc + type);
            byte[] encoded = PngEncode(raw, rowBytes, pixBytes, new[] { type });
            Assert.Equal(raw, Run(encoded, Params(10 + type, colors, bpc, columns)));
        }

        [Theory]
        [InlineData(10)]
        [InlineData(11)]
        [InlineData(12)]
        [InlineData(13)]
        [InlineData(14)]
        [InlineData(15)]
        public void Png_RowTypeComesFromTheDataNotTheParameter(int predictor)
        {
            int columns = 11, colors = 3;
            int rowBytes = columns * colors, pixBytes = colors;
            byte[] raw = FilterTestUtil.Random(rowBytes * 12, 77);
            byte[] encoded = PngEncode(raw, rowBytes, pixBytes, new[] { 0, 1, 2, 3, 4, 4, 3, 2, 1, 0, 2, 4 });
            Assert.Equal(raw, Run(encoded, Params(predictor, colors, 8, columns)));
        }

        [Fact]
        public void Png_KnownValuesForEveryFilterType()
        {
            // Two columns of one byte each (a pixel is one byte); rows built by hand.
            byte[] input =
            {
                0, 10, 20,   // None    -> 10 20
                1, 5, 5,     // Sub     -> 5 10
                2, 1, 1,     // Up      -> 6 11
                3, 2, 2,     // Average -> 3+2=5, ((5+11)>>1)+2=10
                4, 3, 3,     // Paeth   -> 5+3=8, up (10) is nearest to the estimate 8+10-5=13 -> 13
            };
            byte[] decoded = Run(input, Params(15, 1, 8, 2));
            Assert.Equal(new byte[] { 10, 20, 5, 10, 6, 11, 5, 10, 8, 13 }, decoded);
        }

        [Fact]
        public void Png_ShortLastRowIsZeroPadded()
        {
            // Second row has only 2 of 4 bytes (pdf.js emits zeros for the missing ones).
            byte[] decoded = Run(new byte[] { 0, 1, 2, 3, 4, 2, 9, 9 }, Params(12, 1, 8, 4));
            Assert.Equal(new byte[] { 1, 2, 3, 4, 10, 11, 0, 0 }, decoded);
        }

        [Fact]
        public void Png_InvalidRowFilterThrows()
        {
            var ex = Assert.Throws<FormatError>(() => Run(new byte[] { 5, 1, 2 }, Params(12, 1, 8, 2)));
            Assert.Contains("Unsupported predictor: 5", ex.Message);
        }

        [Fact]
        public void Png_EmptyInputGivesEmptyOutput()
        {
            Assert.Empty(Run(new byte[0], Params(12, 1, 8, 2)));
            // A filter byte without any data does not yield a row either.
            Assert.Empty(Run(new byte[] { 2 }, Params(12, 1, 8, 2)));
        }

        // ------------------------------------------------------------------ TIFF

        private static int[] Unpack(byte[] row, int offset, int bits, int count)
        {
            var samples = new int[count];
            for (int s = 0; s < count; s++)
            {
                int v = 0;
                for (int b = 0; b < bits; b++)
                {
                    int bit = s * bits + b;
                    v = (v << 1) | ((row[offset + (bit >> 3)] >> (7 - (bit & 7))) & 1);
                }
                samples[s] = v;
            }
            return samples;
        }

        private static byte[] Pack(int[] samples, int bits, int rowBytes)
        {
            var row = new byte[rowBytes];
            for (int s = 0; s < samples.Length; s++)
            {
                for (int b = 0; b < bits; b++)
                {
                    int bit = s * bits + b;
                    if (((samples[s] >> (bits - 1 - b)) & 1) != 0) row[bit >> 3] |= (byte)(1 << (7 - (bit & 7)));
                }
            }
            return row;
        }

        // Horizontal differencing of each component, modulo 2^bits, row by row.
        private static byte[] TiffEncode(int[][] rowsOfSamples, int colors, int bits, int rowBytes)
        {
            var output = new List<byte>();
            int mask = (1 << bits) - 1;
            foreach (int[] samples in rowsOfSamples)
            {
                var diff = new int[samples.Length];
                for (int s = 0; s < samples.Length; s++)
                {
                    int prev = s >= colors ? samples[s - colors] : 0;
                    diff[s] = (samples[s] - prev) & mask;
                }
                output.AddRange(Pack(diff, bits, rowBytes));
            }
            return output.ToArray();
        }

        [Theory]
        [InlineData(1, 8, 9)]
        [InlineData(3, 8, 6)]
        [InlineData(4, 8, 3)]
        [InlineData(1, 16, 7)]
        [InlineData(3, 16, 4)]
        [InlineData(1, 1, 16)]
        [InlineData(1, 1, 21)]
        [InlineData(3, 1, 5)]
        [InlineData(1, 2, 13)]
        [InlineData(3, 4, 5)]
        [InlineData(2, 4, 7)]
        [InlineData(1, 4, 9)]
        public void Tiff_RoundTrips(int colors, int bits, int columns)
        {
            int rowBytes = (columns * colors * bits + 7) >> 3;
            int rows = 5;
            var rnd = new Random(colors * 31 + bits * 7 + columns);
            var samples = new int[rows][];
            for (int r = 0; r < rows; r++)
            {
                samples[r] = new int[columns * colors];
                for (int s = 0; s < samples[r].Length; s++) samples[r][s] = rnd.Next(1 << bits);
            }
            byte[] encoded = TiffEncode(samples, colors, bits, rowBytes);
            byte[] decoded = Run(encoded, Params(2, colors, bits, columns));

            Assert.Equal(rowBytes * rows, decoded.Length);
            for (int r = 0; r < rows; r++)
            {
                // Padding bits at the end of a row are not samples.
                Assert.Equal(samples[r], Unpack(decoded, r * rowBytes, bits, columns * colors));
            }
        }

        [Fact]
        public void Tiff_KnownValues_EightBitRgb()
        {
            byte[] decoded = Run(new byte[] { 10, 20, 30, 1, 2, 3, 255, 0, 1 }, Params(2, 3, 8, 3));
            Assert.Equal(new byte[] { 10, 20, 30, 11, 22, 33, 10, 22, 34 }, decoded);
        }

        [Fact]
        public void Tiff_ShortLastRow_EightBitMissingBytesAreZero()
        {
            byte[] decoded = Run(new byte[] { 1, 1, 1, 1, 7, 7 }, Params(2, 1, 8, 4));
            Assert.Equal(new byte[] { 1, 2, 3, 4, 7, 14, 0, 0 }, decoded);
        }

        [Fact]
        public void Tiff_EmptyInput()
        {
            Assert.Empty(Run(new byte[0], Params(2, 1, 8, 4)));
        }

        [Fact]
        public void Source_AndDict_AreTheWrappedStream()
        {
            Dict d = Params(12, 1, 8, 2);
            var src = new Stream(new byte[] { 0, 1, 2 }, 0, 3, d);
            BaseStream p = PredictorStream.Create(src, 3, d);
            Assert.Same(src, p.Source);
            Assert.Same(d, p.Dict);
        }
    }
}
