using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Images;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Images.ImageTestKit;

namespace PdfViewerLibrary.Engine.Tests.Images
{
    /// <summary>Ports of pdf.js test/unit/image_spec.js (PDFImage._fillDownscaledRgba) and image_utils_spec.js.</summary>
    public class ImageSpecTests
    {
        private readonly ImageTestKit _kit = new ImageTestKit();

        private byte[] Downscale(PdfImage image, int width, int height)
        {
            var dest = new byte[width * height * 4];
            image.FillDownscaledRgba(dest, width, height);
            return dest;
        }

        [Fact]
        public void Downscale_IgnoresTheColorsOfTransparentPixels()
        {
            // Transparent red (or matte white) alternates with opaque blue.
            foreach (var c in new[] { new { Transparent = new[] { 255, 0, 0 }, Matte = (List<object>)null },
                                      new { Transparent = new[] { 255, 255, 255 }, Matte = Nums(1, 1, 1) } })
            {
                var t = c.Transparent;
                byte[] data = B(t[0], t[1], t[2], 0, 0, 255, t[0], t[1], t[2], 0, 0, 255);
                PdfImage image = _kit.Create(4, 1, data, smask: _kit.SMask(4, 1, B(0, 255, 0, 255), matte: c.Matte));
                Assert.Equal(B(0, 0, 255, 128, 0, 0, 255, 128), Downscale(image, 2, 1));
            }
        }

        [Fact]
        public void Downscale_UndoesTheMattePreBlendingOfPartiallyTransparentPixels()
        {
            // Blue (alpha 51) and green (alpha 204), preblended with magenta.
            PdfImage image = _kit.Create(2, 1, B(204, 0, 255, 51, 204, 51),
                smask: _kit.SMask(2, 1, B(51, 204), matte: Nums(1, 0, 1)));
            // Weighted RGB: (0, 255 * 204, 255 * 51) / (51 + 204).
            Assert.Equal(B(0, 204, 51, 128), Downscale(image, 1, 1));
        }

        [Fact]
        public void Downscale_AveragesA1BpcSMaskLargerThanTheImage()
        {
            // Mask rows 1100 and 1000: the left 2x2 block is 3/4 opaque, the right 0.
            PdfImage image = _kit.Create(1, 1, B(0, 255, 0), smask: _kit.SMask(4, 2, B(0xc0, 0x80), bpc: 1));
            Assert.Equal(B(0, 255, 0, 191, 0, 0, 0, 0), Downscale(image, 2, 1));
        }

        [Fact]
        public void Downscale_UsesTheInvertedMaskSamplesAsOpacity()
        {
            // With the default /Decode, a /Mask sample of 1 is transparent.
            PdfImage image = _kit.Create(1, 1, B(255, 0, 0), mask: _kit.MaskStream(2, 1, B(0x40)));
            Assert.Equal(B(255, 0, 0, 128), Downscale(image, 1, 1));
        }

        [Fact]
        public void Downscale_AveragesThePixelsOfAnOpaqueImage()
        {
            byte[] data = B(0, 0, 0, 100, 50, 30, 200, 100, 60, 0, 0, 0, 100, 50, 30, 200, 100, 60);
            PdfImage image = _kit.Create(3, 2, data);
            // Rounded-down block boundaries group columns as [0] and [1, 2].
            Assert.Equal(B(0, 0, 0, 255, 150, 75, 45, 255), Downscale(image, 2, 1));
        }

        [Fact]
        public void Downscale_AveragesPaletteColorsWithNonIntegerScalingRatios()
        {
            var palette = new Core.Stream(B(255, 0, 0, 0, 255, 0, 0, 0, 255));
            var cs = new List<object> { Name.Get("Indexed"), Name.Get("DeviceRGB"), 2, palette };
            PdfImage image = _kit.Create(5, 3, B(0, 1, 2, 0, 1, 2, 2, 0, 1, 2, 1, 0, 2, 2, 1), cs);
            // Average RGB colors over blocks of sizes 2x1, 3x1, 2x2 and 3x2.
            Assert.Equal(B(128, 128, 0, 255, 85, 85, 85, 255, 64, 64, 128, 255, 42, 85, 128, 255), Downscale(image, 2, 2));
        }

        [Fact]
        public void Downscale_DecodesPackedGrayscaleSamplesBeforeAveraging()
        {
            PdfImage image = _kit.Create(4, 2, B(0xc0, 0x80), Name.Get("DeviceGray"), 1, Nums(1, 0));
            // The decoded rows are 0011 and 0111.
            Assert.Equal(B(64, 64, 64, 255, 255, 255, 255, 255), Downscale(image, 2, 1));
        }

        // image_utils_spec.js

        private static byte[] Px(params uint[] colors)
        {
            var b = new byte[colors.Length * 4];
            for (int i = 0; i < colors.Length; i++)
            {
                b[i * 4] = (byte)colors[i];
                b[i * 4 + 1] = (byte)(colors[i] >> 8);
                b[i * 4 + 2] = (byte)(colors[i] >> 16);
                b[i * 4 + 3] = (byte)(colors[i] >> 24);
            }
            return b;
        }

        private const uint Black = 0xff000000, White = 0xffffffff, Red = 0xff0000ff;

        [Fact]
        public void BlackAndWhite_ConvertsASingleByte()
        {
            var dest = new byte[32];
            ConversionResult r = ImageUtils.ConvertBlackAndWhiteToRgba(B(0xaa), 0, dest, 8, 1);
            Assert.Equal(1, r.SrcPos);
            Assert.Equal(8, r.DestPos);
            Assert.Equal(Px(White, Black, White, Black, White, Black, White, Black), dest);
        }

        [Fact]
        public void BlackAndWhite_ConvertsTwoRows()
        {
            var dest = new byte[64];
            ConversionResult r = ImageUtils.ConvertBlackAndWhiteToRgba(B(0xaa, 0x55), 0, dest, 8, 2);
            Assert.Equal(2, r.SrcPos);
            Assert.Equal(16, r.DestPos);
            Assert.Equal(Px(White, Black, White, Black, White, Black, White, Black), Slice(dest, 0, 32));
            Assert.Equal(Px(Black, White, Black, White, Black, White, Black, White), Slice(dest, 32, 32));
        }

        private static byte[] Slice(byte[] a, int start, int count)
        {
            var r = new byte[count];
            System.Array.Copy(a, start, r, 0, count);
            return r;
        }

        [Fact]
        public void BlackAndWhite_HandlesWidthsNotDivisibleBy8()
        {
            var dest = new byte[20];
            ConversionResult r = ImageUtils.ConvertBlackAndWhiteToRgba(B(0xe0), 0, dest, 5, 1);
            Assert.Equal(1, r.SrcPos);
            Assert.Equal(5, r.DestPos);
            Assert.Equal(Px(White, White, White, Black, Black), dest);
        }

        [Fact]
        public void BlackAndWhite_HandlesAWidthSpanningTwoBytes()
        {
            var dest = new byte[40];
            ConversionResult r = ImageUtils.ConvertBlackAndWhiteToRgba(B(0xff, 0xc0), 0, dest, 10, 1);
            Assert.Equal(2, r.SrcPos);
            Assert.Equal(10, r.DestPos);
            for (int i = 0; i < 10; i++) Assert.Equal(Px(White), Slice(dest, i * 4, 4));
        }

        [Fact]
        public void BlackAndWhite_HonoursTheSourcePosition()
        {
            var dest = new byte[32];
            ConversionResult r = ImageUtils.ConvertBlackAndWhiteToRgba(B(0, 0, 0x80), 2, dest, 8, 1);
            Assert.Equal(3, r.SrcPos);
            Assert.Equal(8, r.DestPos);
            Assert.Equal(Px(White, Black, Black, Black, Black, Black, Black, Black), dest);
        }

        [Fact]
        public void BlackAndWhite_AppliesInverseDecode()
        {
            var dest = new byte[32];
            ImageUtils.ConvertBlackAndWhiteToRgba(B(0xaa), 0, dest, 8, 1, White, true);
            Assert.Equal(Px(Black, White, Black, White, Black, White, Black, White), dest);
        }

        [Fact]
        public void BlackAndWhite_UsesNonBlackColorForTheOneBits()
        {
            var dest = new byte[32];
            ImageUtils.ConvertBlackAndWhiteToRgba(B(0xf0), 0, dest, 8, 1, Red);
            Assert.Equal(Px(Red, Red, Red, Red, Black, Black, Black, Black), dest);
        }

        [Fact]
        public void BlackAndWhite_TreatsAMissingLastByteAsAllWhite()
        {
            // width=10 needs 2 bytes but only 1 is provided; the missing byte counts as 0xff.
            var dest = new byte[40];
            ImageUtils.ConvertBlackAndWhiteToRgba(B(0xf0), 0, dest, 10, 1);
            Assert.Equal(Px(White, White, White, White, Black, Black, Black, Black, White, White), dest);
        }

        [Fact]
        public void GrayToRgba_ConvertsBlackMidGrayAndWhite()
        {
            var dest = new byte[12];
            ImageUtils.GrayToRgba(B(0, 128, 255), dest);
            Assert.Equal(Px(Black, 0xff808080, White), dest);
        }

        [Fact]
        public void GrayToRgba_HandlesEmptyInput()
        {
            ImageUtils.GrayToRgba(new byte[0], new byte[0]);
        }

        [Fact]
        public void GrayToRgba_AlphaIsAlwaysOpaqueAndChannelsAreEqual()
        {
            var src = new byte[256];
            for (int i = 0; i < 256; i++) src[i] = (byte)i;
            var dest = new byte[1024];
            ImageUtils.GrayToRgba(src, dest);
            for (int i = 0; i < 256; i++)
            {
                Assert.Equal(i, dest[i * 4]);
                Assert.Equal(i, dest[i * 4 + 1]);
                Assert.Equal(i, dest[i * 4 + 2]);
                Assert.Equal(255, dest[i * 4 + 3]);
            }
        }

        [Fact]
        public void ConvertToRgba_DispatchesByKind()
        {
            var dest = new byte[32];
            ConversionResult? r = ImageUtils.ConvertToRgba(ImageKind.Grayscale1Bpp, B(0xf0), 0, dest, 0, 8, 1);
            Assert.Equal(8, r.Value.DestPos);
            Assert.Equal(Px(White, White, White, White, Black, Black, Black, Black), dest);

            dest = new byte[12];
            r = ImageUtils.ConvertToRgba(ImageKind.Rgb24Bpp, B(255, 255, 255, 0, 0, 0, 255, 0, 0), 0, dest, 0, 3, 1);
            Assert.Equal(9, r.Value.SrcPos);
            Assert.Equal(3, r.Value.DestPos);
            Assert.Equal(Px(White, Black, Red), dest);
        }

        [Fact]
        public void ConvertToRgba_ReturnsNullForUnknownKinds()
        {
            Assert.Null(ImageUtils.ConvertToRgba((ImageKind)999, new byte[4], 0, new byte[4], 0, 1, 1));
            Assert.Null(ImageUtils.ConvertToRgba(ImageKind.Rgba32Bpp, new byte[4], 0, new byte[4], 0, 1, 1));
        }

        [Fact]
        public void ConvertRgbToRgba_HonoursSourceAndDestinationOffsets()
        {
            var dest = new byte[16];
            ConversionResult? r = ImageUtils.ConvertToRgba(ImageKind.Rgb24Bpp, B(255, 0, 0), 0, dest, 2, 1, 1);
            Assert.Equal(3, r.Value.DestPos);
            Assert.Equal(Px(0, 0, Red, 0), dest);

            dest = new byte[4];
            r = ImageUtils.ConvertToRgba(ImageKind.Rgb24Bpp, B(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 0, 0), 12, dest, 0, 1, 1);
            Assert.Equal(15, r.Value.SrcPos);
            Assert.Equal(Px(Red), dest);
        }

        [Fact]
        public void ConvertRgbToRgba_PadsATruncatedSourceWithBlack()
        {
            var src = new byte[12];
            for (int i = 0; i < src.Length; i++) src[i] = 255;
            var dest = new byte[24];
            ConversionResult? r = ImageUtils.ConvertToRgba(ImageKind.Rgb24Bpp, src, 0, dest, 0, 3, 2);
            Assert.Equal(18, r.Value.SrcPos);
            Assert.Equal(6, r.Value.DestPos);
            Assert.Equal(Px(White, White, White, White, Black, Black), dest);
        }

        [Fact]
        public void ConvertRgbToRgba_DoesNotReadPastTheEndOfTheSource()
        {
            var dest = new byte[16];
            ConversionResult? r = ImageUtils.ConvertToRgba(ImageKind.Rgb24Bpp, B(255, 255, 255), 0, dest, 0, 4, 1);
            Assert.Equal(12, r.Value.SrcPos);
            Assert.Equal(Px(White, Black, Black, Black), dest);

            dest = new byte[8];
            r = ImageUtils.ConvertToRgba(ImageKind.Rgb24Bpp, B(255, 0, 0), 6, dest, 0, 2, 1);
            Assert.Equal(12, r.Value.SrcPos);
            Assert.Equal(Px(Black, Black), dest);
        }
    }

}
