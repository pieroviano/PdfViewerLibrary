// Tests for the JPEG decoder ported from pdf.js src/core/jpg.js (v3.11.174, commit ce871674), Apache-2.0.
// The images are written by TestJpegBuilder, so the expected pixels are known.
using System;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Dct
{
    public class JpegImageTests
    {
        // DC coefficient giving the sample value v (quantization step 1): sample = dc / 8 + 128.
        private static int DcFor(int v) { return 8 * (v - 128); }

        private static int BlockValue(int c, int r, int col) { return (r * 37 + col * 53 + c * 91) % 256; }

        private static void AssertBlocks(byte[] data, int width, int height, int comps, Func<int, int, int, int> value,
            int tolerance = 0)
        {
            Assert.Equal(width * height * comps, data.Length);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    for (int c = 0; c < comps; c++)
                    {
                        int expected = value(c, y / 8, x / 8);
                        int actual = data[(y * width + x) * comps + c];
                        Assert.True(Math.Abs(expected - actual) <= tolerance,
                            "pixel (" + x + "," + y + ") component " + c + ": expected " + expected + " got " + actual);
                    }
                }
            }
        }

        private static int Clamp(double v) { return (int)Math.Max(0, Math.Min(255, Math.Round(v))); }

        private static JpegImage Parse(byte[] jpeg, int[] decodeTransform = null, int colorTransform = -1)
        {
            var img = new JpegImage(decodeTransform, colorTransform);
            img.Parse(jpeg);
            return img;
        }

        [Theory]
        [InlineData(8, 8)]
        [InlineData(1, 1)]
        [InlineData(13, 7)]
        [InlineData(17, 33)]
        [InlineData(64, 40)]
        public void Baseline_Gray_ExactBlocks(int w, int h)
        {
            byte[] jpeg = new TestJpegBuilder
            {
                Width = w, Height = h, Dc = (c, r, col) => DcFor(BlockValue(c, r, col))
            }.Build();
            JpegImage img = Parse(jpeg);
            Assert.Equal(w, img.Width);
            Assert.Equal(h, img.Height);
            Assert.Equal(1, img.NumComponents);
            AssertBlocks(img.GetData(w, h, isSourcePDF: true), w, h, 1, BlockValue);
        }

        [Fact]
        public void ShortJfifSegment_DecodesLikeNormalJpeg()
        {
            Func<int, int, int, int> dc = (c, r, col) => DcFor(BlockValue(c, r, col));
            byte[] expected = new TestJpegBuilder { Width = 16, Height = 16, Dc = dc }.Build();
            byte[] shortJfif = new TestJpegBuilder { Width = 16, Height = 16, Dc = dc, ShortJfif = true }.Build();
            Assert.Equal(Parse(expected).GetData(16, 16, isSourcePDF: true), Parse(shortJfif).GetData(16, 16, isSourcePDF: true));
        }

        [Fact]
        public void FillBytesBeforeMarker_DecodeIdentically()
        {
            Func<int, int, int, int> dc = (c, r, col) => DcFor(BlockValue(c, r, col));
            byte[] expected = new TestJpegBuilder { Width = 16, Height = 16, Dc = dc }.Build();
            byte[] filled = new TestJpegBuilder { Width = 16, Height = 16, Dc = dc, FillBytes = true }.Build();
            Assert.Equal(Parse(expected).GetData(16, 16, isSourcePDF: true), Parse(filled).GetData(16, 16, isSourcePDF: true));
        }

        // A flat block whose DC differs from the previous by 4..7 is exactly 8 bits (category 3, 3 value bits, EOB), so the scan data ends on
        // a byte boundary and the decoder meets the marker right after the last block.
        [Fact]
        public void DnlMarker_CorrectsTooLargeDeclaredHeight()
        {
            byte[] expected = new TestJpegBuilder { Width = 8, Height = 16, Dc = (c, r, col) => 4 * (r + 1) }.Build();
            byte[] dnl = new TestJpegBuilder
            {
                Width = 8, Height = 16, Dc = (c, r, col) => 4 * (r + 1), DeclaredHeight = 24, WriteDnl = true
            }.Build();
            JpegImage img = Parse(dnl);
            Assert.Equal(16, img.Height);
            Assert.Equal(Parse(expected).GetData(8, 16, isSourcePDF: true), img.GetData(8, 16, isSourcePDF: true));
        }

        [Fact]
        public void EarlyEoi_WithFarTooManyDeclaredLines_UsesDecodedRows()
        {
            byte[] expected = new TestJpegBuilder { Width = 8, Height = 8, Dc = (c, r, col) => 4 }.Build();
            byte[] early = new TestJpegBuilder { Width = 8, Height = 8, Dc = (c, r, col) => 4, DeclaredHeight = 80 }.Build();
            JpegImage img = Parse(early);
            Assert.Equal(8, img.Height);
            Assert.Equal(Parse(expected).GetData(8, 8, isSourcePDF: true), img.GetData(8, 8, isSourcePDF: true));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(5)]
        public void RestartIntervals_DecodeLikeNoRestart(int interval)
        {
            Func<int, int, int, int> dc = (c, r, col) => DcFor(BlockValue(c, r, col));
            byte[] plain = new TestJpegBuilder { Width = 40, Height = 24, Dc = dc }.Build();
            byte[] withRst = new TestJpegBuilder { Width = 40, Height = 24, Dc = dc, RestartInterval = interval }.Build();
            Assert.True(withRst.Length > plain.Length - 1);
            byte[] a = Parse(plain).GetData(40, 24, isSourcePDF: true);
            byte[] b = Parse(withRst).GetData(40, 24, isSourcePDF: true);
            Assert.Equal(a, b);
            AssertBlocks(b, 40, 24, 1, BlockValue);
        }

        [Fact]
        public void RestartInterval_ResetsDcPrediction()
        {
            // With a restart interval of 1, every block restarts its DC prediction at zero, so the stream differs from
            // the one without restarts, but the decoded pixels are the same.
            var plainB = new TestJpegBuilder { Width = 24, Height = 8, Dc = (c, r, col) => DcFor(100 + 30 * col) };
            var rstB = new TestJpegBuilder { Width = 24, Height = 8, Dc = plainB.Dc, RestartInterval = 1 };
            byte[] rst = rstB.Build();
            // Two RSTn markers (FFD0, FFD1) must be present between the three blocks.
            int found = 0;
            for (int i = 0; i + 1 < rst.Length; i++)
            {
                if (rst[i] == 0xff && rst[i + 1] >= 0xd0 && rst[i + 1] <= 0xd7) found++;
            }
            Assert.Equal(2, found);
            AssertBlocks(Parse(rst).GetData(24, 8, isSourcePDF: true), 24, 8, 1, (c, r, col) => 100 + 30 * col);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Progressive_DcScans_MatchBaseline(int successiveBit)
        {
            // Odd coefficients exercise the successive approximation refinement bit.
            Func<int, int, int, int> dc = (c, r, col) => DcFor(BlockValue(c, r, col)) + 1 + 2 * ((r + col) % 3);
            byte[] baseline = new TestJpegBuilder { Width = 30, Height = 20, Dc = dc }.Build();
            byte[] progressive = new TestJpegBuilder
            {
                Width = 30, Height = 20, Dc = dc, Progressive = true, SuccessiveBit = successiveBit
            }.Build();
            Assert.Equal(Parse(baseline).GetData(30, 20, isSourcePDF: true),
                Parse(progressive).GetData(30, 20, isSourcePDF: true));
        }

        [Fact]
        public void Progressive_WithRestartsAndThreeComponents_Decodes()
        {
            Func<int, int, int, int> dc = (c, r, col) => DcFor(BlockValue(c, r, col));
            var b = new TestJpegBuilder
            {
                Width = 24, Height = 16, Components = 3, Progressive = true, RestartInterval = 2, Dc = dc,
                AdobeTransform = 0
            };
            AssertBlocks(Parse(b.Build()).GetData(24, 16, isSourcePDF: true), 24, 16, 3, BlockValue);
        }

        // ------------------------------------------------------------------ colour decisions

        private static byte[] Rgb(int transform, Func<int, int, int, int> dc, int[] ids = null, int w = 8, int h = 8,
            int? adobe = null)
        {
            var b = new TestJpegBuilder { Width = w, Height = h, Components = 3, Dc = dc, AdobeTransform = adobe };
            if (ids != null) b.ComponentIds = ids;
            return b.Build();
        }

        private static readonly Func<int, int, int, int> Ycc = (c, r, col) => DcFor(c == 0 ? 120 : c == 1 ? 90 : 200);

        [Fact]
        public void ThreeComponents_AdobeTransformZero_IsNotConverted()
        {
            byte[] data = Parse(Rgb(0, Ycc, adobe: 0)).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(new byte[] { 120, 90, 200 }, new[] { data[0], data[1], data[2] });
        }

        [Fact]
        public void ThreeComponents_DefaultAndAdobeTransformOne_ConvertYccToRgb()
        {
            // R = Y - 179.456 + 1.402 Cr, G = Y + 135.459 - 0.344 Cb - 0.714 Cr, B = Y - 226.816 + 1.772 Cb
            byte[] expected =
            {
                (byte)Math.Round(120 - 179.456 + 1.402 * 200),
                (byte)Math.Round(120 + 135.459 - 0.344 * 90 - 0.714 * 200),
                (byte)Math.Round(120 - 226.816 + 1.772 * 90),
            };
            byte[] noAdobe = Parse(Rgb(0, Ycc)).GetData(8, 8, isSourcePDF: true);
            byte[] adobe1 = Parse(Rgb(0, Ycc, adobe: 1)).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(expected, new[] { noAdobe[0], noAdobe[1], noAdobe[2] });
            Assert.Equal(expected, new[] { adobe1[0], adobe1[1], adobe1[2] });
        }

        [Fact]
        public void ThreeComponents_ColorTransformParameter_AppliesOnlyWithoutAdobeMarker()
        {
            byte[] raw = Parse(Rgb(0, Ycc), colorTransform: 0).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(new byte[] { 120, 90, 200 }, new[] { raw[0], raw[1], raw[2] });
            // The Adobe marker overrides /ColorTransform.
            byte[] conv = Parse(Rgb(0, Ycc, adobe: 1), colorTransform: 0).GetData(8, 8, isSourcePDF: true);
            Assert.NotEqual(120, (int)conv[0]);
        }

        [Fact]
        public void ThreeComponents_ComponentIdsRgb_AreNotConverted()
        {
            byte[] data = Parse(Rgb(0, Ycc, ids: new[] { 0x52, 0x47, 0x42, 4 })).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(new byte[] { 120, 90, 200 }, new[] { data[0], data[1], data[2] });
        }

        [Fact]
        public void ThreeComponents_ForceRgba_AddsOpaqueAlpha()
        {
            byte[] rgb = Parse(Rgb(0, Ycc)).GetData(8, 8, forceRGB: true, isSourcePDF: true);
            byte[] rgba = Parse(Rgb(0, Ycc)).GetData(8, 8, forceRGBA: true, isSourcePDF: true);
            Assert.Equal(8 * 8 * 4, rgba.Length);
            for (int i = 0; i < 64; i++)
            {
                Assert.Equal(rgb[i * 3], rgba[i * 4]);
                Assert.Equal(rgb[i * 3 + 1], rgba[i * 4 + 1]);
                Assert.Equal(rgb[i * 3 + 2], rgba[i * 4 + 2]);
                Assert.Equal(255, rgba[i * 4 + 3]);
            }
        }

        [Fact]
        public void Gray_ForceRgbAndRgba_ReplicateTheValue()
        {
            byte[] jpeg = new TestJpegBuilder { Width = 8, Height = 8, Dc = (c, r, col) => DcFor(77) }.Build();
            byte[] rgb = Parse(jpeg).GetData(8, 8, forceRGB: true, isSourcePDF: true);
            byte[] rgba = Parse(jpeg).GetData(8, 8, forceRGBA: true, isSourcePDF: true);
            Assert.Equal(192, rgb.Length);
            Assert.Equal(256, rgba.Length);
            Assert.Equal(new byte[] { 77, 77, 77 }, new[] { rgb[0], rgb[1], rgb[2] });
            Assert.Equal(new byte[] { 77, 77, 77, 255 }, new[] { rgba[0], rgba[1], rgba[2], rgba[3] });
        }

        private static byte[] Cmyk(int? adobe, Func<int, int, int, int> dc)
        {
            return new TestJpegBuilder { Width = 8, Height = 8, Components = 4, Dc = dc, AdobeTransform = adobe }.Build();
        }

        private static readonly Func<int, int, int, int> CmykDc = (c, r, col) => DcFor(new[] { 10, 60, 130, 250 }[c]);

        [Fact]
        public void FourComponents_FromPdf_AreReturnedAsIs_StandaloneAreInverted()
        {
            byte[] jpeg = Cmyk(0, CmykDc);
            byte[] fromPdf = Parse(jpeg).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(new byte[] { 10, 60, 130, 250 }, new[] { fromPdf[0], fromPdf[1], fromPdf[2], fromPdf[3] });
            byte[] standalone = Parse(jpeg).GetData(8, 8, isSourcePDF: false);
            Assert.Equal(new byte[] { 245, 195, 125, 5 },
                new[] { standalone[0], standalone[1], standalone[2], standalone[3] });
        }

        [Fact]
        public void FourComponents_AdobeTransformTwo_ConvertsYcckToCmyk()
        {
            byte[] data = Parse(Cmyk(2, CmykDc)).GetData(8, 8, isSourcePDF: true);
            int Y = 10, Cb = 60, Cr = 130;
            Assert.Equal(Clamp(434.456 - Y - 1.402 * Cr), data[0]);
            Assert.Equal(Clamp(119.541 - Y + 0.344 * Cb + 0.714 * Cr), data[1]);
            Assert.Equal(Clamp(481.816 - Y - 1.772 * Cb), data[2]);
            Assert.Equal(250, data[3]); // K is unchanged
        }

        [Fact]
        public void FourComponents_ColorTransformOne_ConvertsWithoutAdobeMarker()
        {
            byte[] data = Parse(Cmyk(null, CmykDc), colorTransform: 1).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(Clamp(434.456 - 10 - 1.402 * 130), data[0]);
            byte[] none = Parse(Cmyk(null, CmykDc)).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(10, none[0]);
        }

        [Fact]
        public void FourComponents_ForceRgb_ConvertsCmykToRgb()
        {
            // White paper, full black and full cyan.
            Func<int, int, int, int> white = (c, r, col) => DcFor(0);
            byte[] w = Parse(Cmyk(0, white)).GetData(8, 8, forceRGB: true, isSourcePDF: true);
            Assert.Equal(8 * 8 * 3, w.Length);
            Assert.Equal(new byte[] { 255, 255, 255 }, new[] { w[0], w[1], w[2] });

            Func<int, int, int, int> black = (c, r, col) => DcFor(c == 3 ? 255 : 0);
            byte[] k = Parse(Cmyk(0, black)).GetData(8, 8, forceRGB: true, isSourcePDF: true);
            Assert.True(k[0] < 70 && k[1] < 70 && k[2] < 70, k[0] + "," + k[1] + "," + k[2]);

            Func<int, int, int, int> cyan = (c, r, col) => DcFor(c == 0 ? 255 : 0);
            byte[] cy = Parse(Cmyk(0, cyan)).GetData(8, 8, forceRGBA: true, isSourcePDF: true);
            Assert.Equal(8 * 8 * 4, cy.Length);
            Assert.True(cy[0] < 60 && cy[1] > 120 && cy[2] > 150, cy[0] + "," + cy[1] + "," + cy[2]);
            Assert.Equal(255, cy[3]);
        }

        [Fact]
        public void DecodeTransform_IsAppliedToEveryComponent()
        {
            // [1 0] decode array: multiplier -256, additive 255 (an inversion).
            byte[] jpeg = new TestJpegBuilder { Width = 8, Height = 8, Dc = (c, r, col) => DcFor(40) }.Build();
            byte[] data = Parse(jpeg, new[] { -256, 255 }).GetData(8, 8, isSourcePDF: true);
            Assert.Equal(215, data[0]);
        }

        [Fact]
        public void GetData_ScalesNearestNeighbour()
        {
            byte[] jpeg = new TestJpegBuilder
            {
                Width = 16, Height = 8, Dc = (c, r, col) => DcFor(col == 0 ? 30 : 200)
            }.Build();
            byte[] data = Parse(jpeg).GetData(32, 16, isSourcePDF: true);
            Assert.Equal(32 * 16, data.Length);
            Assert.Equal(30, data[0]);
            Assert.Equal(30, data[15]);
            Assert.Equal(200, data[16]);
            Assert.Equal(200, data[31]);
            Assert.Equal(30, data[15 * 32]);
        }

        // ------------------------------------------------------------------ malformed and truncated data

        [Fact]
        public void Truncated_ScanData_IsDecodedWithZeroBitsLikePdfJs()
        {
            // Reading past the end yields zero bits: a zero DC difference and an end-of-block, so the remaining
            // blocks repeat the last decoded DC value.
            Func<int, int, int, int> dc = (c, r, col) => DcFor(60 + 40 * ((r * 4 + col) % 4));
            byte[] full = new TestJpegBuilder { Width = 32, Height = 16, Dc = dc }.Build();
            byte[] cut = new TestJpegBuilder { Width = 32, Height = 16, Dc = dc, KeepScanBytes = 3, WriteEoi = false }.Build();
            Assert.True(cut.Length < full.Length);
            JpegImage img = Parse(cut);
            Assert.Equal(32, img.Width);
            Assert.Equal(16, img.Height);
            byte[] data = img.GetData(32, 16, isSourcePDF: true);
            Assert.Equal(32 * 16, data.Length);
            // First block is intact, the last block repeats a previous value instead of the real 60 + 40 * 3.
            Assert.Equal(60, data[0]);
            Assert.NotEqual(180, (int)data[15 * 32 + 31]);
            Assert.Equal(data[8 * 32 + 15], data[15 * 32 + 31]);
        }

        [Fact]
        public void EoiInsideScan_StopsDecodingAndLeavesMidGrayBlocks()
        {
            // Two blocks of data, then EOI while a third is expected: pdf.js ignores the rest of the data.
            var b = new TestJpegBuilder { Width = 32, Height = 8, Dc = (c, r, col) => DcFor(col < 2 ? 20 : 250) };
            byte[] full = b.Build();
            var cutB = new TestJpegBuilder { Width = 32, Height = 8, Dc = b.Dc, KeepScanBytes = 2 };
            byte[] data = Parse(cutB.Build()).GetData(32, 8, isSourcePDF: true);
            Assert.Equal(20, data[0]);
            Assert.Equal(128, data[31]);
            Assert.True(full.Length >= cutB.Build().Length);
        }

        [Fact]
        public void NotAJpeg_Throws()
        {
            var ex = Assert.Throws<JpegError>(() => Parse(new byte[] { 1, 2, 3, 4 }));
            Assert.Contains("SOI not found", ex.Message);
        }

        [Fact]
        public void HeaderOnly_ThrowsNoFrame()
        {
            var ex = Assert.Throws<JpegError>(() => Parse(new byte[] { 0xff, 0xd8, 0xff, 0xd9 }));
            Assert.Contains("no frame data found", ex.Message);
        }

        [Fact]
        public void EmptyData_Throws()
        {
            Assert.Throws<JpegError>(() => Parse(new byte[0]));
        }

        [Fact]
        public void MissingQuantizationTable_Throws()
        {
            var ex = Assert.Throws<JpegError>(() => Parse(new TestJpegBuilder { OmitDqt = true }.Build()));
            Assert.Contains("Quantization Table", ex.Message);
        }

        [Fact]
        public void InvalidHuffmanCode_Throws()
        {
            // 0xEE starts with 1110, which is not a code of the DC table (only 0000..1011 are used).
            byte[] jpeg = new TestJpegBuilder { ScanOverride = new byte[] { 0xee, 0xee, 0xee, 0xee } }.Build();
            var ex = Assert.Throws<JpegError>(() => Parse(jpeg));
            Assert.Contains("invalid huffman sequence", ex.Message);
        }

        [Fact]
        public void UnexpectedMarkerInsideScan_Throws()
        {
            byte[] jpeg = new TestJpegBuilder { ScanOverride = new byte[] { 0xff, 0xe0, 0, 0 } }.Build();
            var ex = Assert.Throws<JpegError>(() => Parse(jpeg));
            Assert.Contains("unexpected marker ffe0", ex.Message);
        }

        [Fact]
        public void SecondFrame_Throws()
        {
            byte[] one = new TestJpegBuilder().Build();
            // Insert a copy of the SOF segment right after itself.
            int sof = Array.IndexOf(one, (byte)0xc0, 2);
            while (one[sof - 1] != 0xff) sof = Array.IndexOf(one, (byte)0xc0, sof + 1);
            int len = (one[sof + 1] << 8) | one[sof + 2];
            var two = new byte[one.Length + len + 2];
            Array.Copy(one, 0, two, 0, sof - 1 + 2 + len);
            Array.Copy(one, sof - 1, two, sof - 1 + 2 + len, one.Length - (sof - 1));
            Assert.Throws<JpegError>(() => Parse(two));
        }

        [Fact]
        public void GetData_BeforeParse_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => new JpegImage().GetData(1, 1));
        }

        [Fact]
        public void Jfif_And_Adobe_HeadersAreReported()
        {
            byte[] jpeg = new TestJpegBuilder { AdobeTransform = 1, Components = 3 }.Build();
            JpegImage img = Parse(jpeg);
            Assert.NotNull(img.Adobe);
            Assert.Equal(1, img.Adobe.TransformCode);
            Assert.Equal(100, img.Adobe.Version);
            Assert.Null(img.Jfif);
        }
    }
}
