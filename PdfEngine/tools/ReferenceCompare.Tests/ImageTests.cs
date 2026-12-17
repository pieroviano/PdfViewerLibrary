// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Drawing;
using System.IO;
using Xunit;

namespace PdfEngine.ReferenceCompare.Tests
{
    public class SsimTests
    {
        const double C1 = (0.01 * 255) * (0.01 * 255), C2 = (0.03 * 255) * (0.03 * 255);

        [Theory]
        [InlineData(SsimWindow.Uniform8)]
        [InlineData(SsimWindow.Gaussian11)]
        public void IdenticalImagesGiveOne(SsimWindow window)
        {
            var img = TestUtil.Noise(40, 30, 1);
            Assert.Equal(1.0, Ssim.Compute(img, img, window), 9);
        }

        [Fact]
        public void ConstantOffsetMatchesClosedForm()
        {
            // Constant images: variances and covariance are 0, so SSIM = (2 a b + C1) / (a^2 + b^2 + C1).
            var a = PixelImage.Solid(20, 20, 100, 100, 100);
            var b = PixelImage.Solid(20, 20, 110, 110, 110);
            double expected = (2 * 100 * 110 + C1) / (100.0 * 100 + 110.0 * 110 + C1);
            Assert.Equal(expected, Ssim.Compute(a, b, SsimWindow.Uniform8), 9);
            Assert.Equal(expected, Ssim.Compute(a, b, SsimWindow.Gaussian11), 9);
        }

        [Fact]
        public void BlackAgainstWhite()
        {
            var black = PixelImage.Solid(16, 16, 0, 0, 0);
            var white = PixelImage.Solid(16, 16, 255, 255, 255);
            Assert.Equal(C1 / (255.0 * 255 + C1), Ssim.Compute(black, white, SsimWindow.Uniform8), 9);
        }

        [Fact]
        public void BrightnessShiftOfTexturedImageStaysHigh()
        {
            // Same texture shifted by +10: structure term is 1, only the luminance term (about 0.99) lowers the score.
            var a = TestUtil.Noise(32, 32, 3);
            var b = new PixelImage(32, 32);
            for (int i = 0; i < a.Rgb.Length; i++) b.Rgb[i] = (byte)Math.Min(255, a.Rgb[i] / 2 + 10);
            var half = new PixelImage(32, 32);
            for (int i = 0; i < a.Rgb.Length; i++) half.Rgb[i] = (byte)(a.Rgb[i] / 2);
            double s = Ssim.Compute(half, b, SsimWindow.Uniform8);
            Assert.InRange(s, 0.95, 1.0);
        }

        [Fact]
        public void IndependentNoiseGivesNearZero()
        {
            double s = Ssim.Compute(TestUtil.Noise(64, 64, 1), TestUtil.Noise(64, 64, 2), SsimWindow.Uniform8);
            Assert.InRange(s, -0.1, 0.1);
        }

        [Fact]
        public void SmallNoiseOnTopOfImageLowersScoreSlightly()
        {
            var a = TestUtil.Noise(64, 64, 1);
            var b = new PixelImage(64, 64);
            var n = TestUtil.Noise(64, 64, 9);
            for (int i = 0; i < a.Rgb.Length; i++) b.Rgb[i] = (byte)Math.Max(0, Math.Min(255, a.Rgb[i] + (n.Rgb[i] - 128) / 16));
            double s = Ssim.Compute(a, b, SsimWindow.Uniform8);
            Assert.InRange(s, 0.9, 0.9999);
        }

        [Fact]
        public void KernelsAreNormalisedAndSymmetric()
        {
            foreach (var w in new[] { SsimWindow.Uniform8, SsimWindow.Gaussian11 })
            {
                double[] k = Ssim.Kernel(w, 100, 100);
                Assert.Equal(w == SsimWindow.Uniform8 ? 8 : 11, k.Length);
                double sum = 0;
                for (int i = 0; i < k.Length; i++) { sum += k[i]; Assert.Equal(k[i], k[k.Length - 1 - i], 12); }
                Assert.Equal(1.0, sum, 12);
            }
            double[] g = Ssim.Kernel(SsimWindow.Gaussian11, 100, 100);
            Assert.Equal(Math.Exp(-1 / (2 * 1.5 * 1.5)), g[4] / g[5], 9);
        }

        [Fact]
        public void ImageSmallerThanWindowUsesItsOwnSize()
        {
            Assert.Equal(3, Ssim.Kernel(SsimWindow.Gaussian11, 3, 50).Length);
            var img = TestUtil.Noise(3, 3, 5);
            Assert.Equal(1.0, Ssim.Compute(img, img, SsimWindow.Gaussian11), 9);
        }

        [Fact]
        public void DifferentSizesThrow()
        {
            Assert.Throws<ArgumentException>(() => Ssim.Compute(new PixelImage(10, 10), new PixelImage(11, 10), SsimWindow.Uniform8));
        }
    }

    public class ImageComparerTests
    {
        static PixelImage Gray(int w, int h, byte v) { return PixelImage.Solid(w, h, v, v, v); }

        [Fact]
        public void IdenticalImagesPass()
        {
            var img = TestUtil.Noise(30, 30, 4);
            var r = ImageComparer.Compare(img, TestUtil.Noise(30, 30, 4), new ComparisonOptions());
            Assert.True(r.Passed);
            Assert.Equal(0, r.OverTolerancePixels);
            Assert.Equal(0, r.MaxChannelDifference);
            Assert.Equal(1.0, r.Ssim);
            Assert.Null(r.Reason);
        }

        [Fact]
        public void SizeMismatchFails()
        {
            var r = ImageComparer.Compare(Gray(10, 10, 0), Gray(10, 11, 0), new ComparisonOptions());
            Assert.False(r.Passed);
            Assert.False(r.SizeMatches);
            Assert.True(double.IsNaN(r.Ssim));
            Assert.Contains("10x11", r.Reason);
            Assert.Contains("10x10", r.Reason);
        }

        [Fact]
        public void ToleranceEdge_SixteenIsInsideSeventeenIsOver()
        {
            var a = Gray(10, 10, 100);
            var inside = Gray(10, 10, 116);
            var over = Gray(10, 10, 117);
            var o = new ComparisonOptions { MinSsim = 0 };
            Assert.Equal(0, ImageComparer.Compare(a, inside, o).OverTolerancePixels);
            var r = ImageComparer.Compare(a, over, o);
            Assert.Equal(100, r.OverTolerancePixels);
            Assert.Equal(100.0, r.OverTolerancePercent);
            Assert.False(r.Passed);
        }

        [Fact]
        public void ToleranceAppliesToEachChannel()
        {
            var a = Gray(4, 4, 100);
            var b = Gray(4, 4, 100);
            b.SetPixel(1, 1, 100, 100, 117); // only the blue channel is over
            var r = ImageComparer.Compare(a, b, new ComparisonOptions { MinSsim = 0, MaxOverTolerancePercent = 100 });
            Assert.Equal(1, r.OverTolerancePixels);
            Assert.Equal(17, r.MaxChannelDifference);
        }

        [Fact]
        public void PercentageEdge_HalfPercentPassesMoreFails()
        {
            var o = new ComparisonOptions { MinSsim = 0 };
            var a = Gray(20, 10, 255); // 200 pixels
            var one = Gray(20, 10, 255); one.SetPixel(3, 3, 0, 0, 0);
            var two = Gray(20, 10, 255); two.SetPixel(3, 3, 0, 0, 0); two.SetPixel(9, 5, 0, 0, 0);
            var r1 = ImageComparer.Compare(a, one, o);
            Assert.Equal(0.5, r1.OverTolerancePercent, 9);
            Assert.True(r1.Passed);
            var r2 = ImageComparer.Compare(a, two, o);
            Assert.Equal(1.0, r2.OverTolerancePercent, 9);
            Assert.False(r2.Passed);
            Assert.Contains("1%", r2.Reason);
        }

        [Fact]
        public void SsimBelowThresholdFailsEvenWhenPixelsPass()
        {
            // Every pixel within tolerance (diff 16) but the structure of the image changes: reject by SSIM.
            var a = TestUtil.Noise(32, 32, 1);
            var b = new PixelImage(32, 32);
            for (int i = 0; i < a.Rgb.Length; i++) b.Rgb[i] = (byte)(a.Rgb[i] > 128 ? Math.Max(0, a.Rgb[i] - 16) : Math.Min(255, a.Rgb[i] + 16));
            var r = ImageComparer.Compare(a, b, new ComparisonOptions { MinSsim = 0.999 });
            Assert.Equal(0, r.OverTolerancePixels);
            Assert.False(r.Passed);
            Assert.Contains("SSIM", r.Reason);
            Assert.True(ImageComparer.Compare(a, b, new ComparisonOptions { MinSsim = 0 }).Passed);
        }

        [Fact]
        public void ThresholdsAreConfigurable()
        {
            var a = Gray(10, 10, 100);
            var b = Gray(10, 10, 120);
            Assert.False(ImageComparer.Compare(a, b, new ComparisonOptions { MinSsim = 0 }).Passed);
            Assert.True(ImageComparer.Compare(a, b, new ComparisonOptions { MinSsim = 0, PixelTolerance = 20 }).Passed);
        }

        [Fact]
        public void DiffImageMarksFailingPixelsRed()
        {
            var a = Gray(5, 5, 200);
            var b = Gray(5, 5, 200);
            b.SetPixel(2, 3, 0, 0, 0);
            b.SetPixel(0, 0, 210, 210, 210); // within tolerance
            var d = ImageComparer.CreateDiffImage(a, b, 16);
            Assert.Equal(new byte[] { 255, 0, 0 }, d.GetPixel(2, 3));
            byte[] ok = d.GetPixel(0, 0);
            Assert.Equal(ok[0], ok[1]);
            Assert.Equal(ok[1], ok[2]);
            Assert.Equal(237, ok[0]); // 255 - (255 - 200) / 3
            Assert.Null(ImageComparer.CreateDiffImage(a, Gray(5, 6, 0), 16));
        }

        [Theory]
        [InlineData(612, 792, 0, 72, 612, 792)]
        [InlineData(612, 792, 0, 150, 1275, 1650)]
        [InlineData(612, 792, 90, 150, 1650, 1275)]
        [InlineData(595.28, 841.89, 270, 72, 842, 595)]
        [InlineData(595.0, 842.0, -90, 150, 1754, 1240)]
        public void ExpectedPixelSize(double w, double h, int rot, int dpi, int ew, int eh)
        {
            int pw, ph;
            ImageComparer.ExpectedPixelSize(w, h, rot, dpi, out pw, out ph);
            Assert.Equal(ew, pw);
            Assert.Equal(eh, ph);
        }

        [Fact]
        public void PngRoundTripAndAlphaOnWhite()
        {
            string dir = TestUtil.TempDir();
            try
            {
                string path = Path.Combine(dir, "t.png");
                using (var bmp = new Bitmap(2, 1, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    bmp.SetPixel(0, 0, Color.FromArgb(255, 10, 20, 30));
                    bmp.SetPixel(1, 0, Color.FromArgb(0, 0, 0, 0)); // fully transparent -> white
                    bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                }
                var img = PixelImage.Load(path);
                Assert.Equal(new byte[] { 10, 20, 30 }, img.GetPixel(0, 0));
                Assert.Equal(new byte[] { 255, 255, 255 }, img.GetPixel(1, 0));

                string out2 = Path.Combine(dir, "sub", "o.png");
                var src = TestUtil.Noise(7, 5, 2);
                src.SavePng(out2);
                Assert.Equal(src.Rgb, PixelImage.Load(out2).Rgb);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
