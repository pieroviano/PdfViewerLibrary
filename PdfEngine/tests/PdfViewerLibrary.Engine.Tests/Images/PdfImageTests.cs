using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Images;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Images.ImageTestKit;

namespace PdfViewerLibrary.Engine.Tests.Images
{
    /// <summary>Synthetic images: every bits-per-component / colour space / decode / mask combination with exact pixels.</summary>
    public class PdfImageTests
    {
        private readonly ImageTestKit _kit = new ImageTestKit();

        private static Name Cs(string name) { return Name.Get(name); }

        private static List<object> Indexed(string baseName, int hival, byte[] palette)
        {
            return new List<object> { Cs("Indexed"), Cs(baseName), hival, new Core.Stream(palette) };
        }

        private static void AssertImage(ImageData d, ImageKind kind, int width, int height, byte[] data)
        {
            Assert.Equal(kind, d.Kind);
            Assert.Equal(width, d.Width);
            Assert.Equal(height, d.Height);
            Assert.Equal(data, d.Data);
        }

        // bits per component

        [Fact]
        public void Gray8_IsRgb24()
        {
            ImageData d = _kit.Create(2, 2, B(0, 85, 170, 255), Cs("DeviceGray")).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 2, B(0, 0, 0, 85, 85, 85, 170, 170, 170, 255, 255, 255));
        }

        [Fact]
        public void Gray1_StaysOneBitPerPixel()
        {
            byte[] data = B(0xaa, 0xc0, 0x55, 0x00);
            PdfImage image = _kit.Create(10, 2, data, Cs("DeviceGray"), 1);
            Assert.False(image.NeedsDecode);
            AssertImage(image.CreateImageData(), ImageKind.Grayscale1Bpp, 10, 2, data);
        }

        [Fact]
        public void Gray1_WithDecode10_InvertsTheBytes()
        {
            PdfImage image = _kit.Create(10, 2, B(0xaa, 0xc0, 0x55, 0x00), Cs("DeviceGray"), 1, Nums(1, 0));
            Assert.True(image.NeedsDecode);
            AssertImage(image.CreateImageData(), ImageKind.Grayscale1Bpp, 10, 2, B(0x55, 0x3f, 0xaa, 0xff));
        }

        [Fact]
        public void Gray1_DefaultDecodeIsNotNeedsDecode()
        {
            Assert.False(_kit.Create(8, 1, B(0), Cs("DeviceGray"), 1, Nums(0, 1)).NeedsDecode);
        }

        [Fact]
        public void Gray1_ForcedToRgba()
        {
            ImageData d = _kit.Create(3, 1, B(0xa0), Cs("DeviceGray"), 1).CreateImageData(true);
            AssertImage(d, ImageKind.Rgba32Bpp, 3, 1, B(255, 255, 255, 255, 0, 0, 0, 255, 255, 255, 255, 255));
        }

        [Fact]
        public void Gray2_Scales0to3()
        {
            // Rows are byte aligned: 00 01 10 (+pad) and 11 10 01 (+pad).
            ImageData d = _kit.Create(3, 2, B(0x18, 0xe4), Cs("DeviceGray"), 2).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 3, 2,
                B(0, 0, 0, 85, 85, 85, 170, 170, 170, 255, 255, 255, 170, 170, 170, 85, 85, 85));
        }

        [Fact]
        public void Gray4_Scales0to15()
        {
            ImageData d = _kit.Create(3, 1, B(0x08, 0xf0), Cs("DeviceGray"), 4).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 3, 1, B(0, 0, 0, 136, 136, 136, 255, 255, 255));
        }

        [Fact]
        public void Gray16_ScalesTheWholeRange()
        {
            ImageData d = _kit.Create(3, 1, B(0x00, 0x00, 0x80, 0x00, 0xff, 0xff), Cs("DeviceGray"), 16).CreateImageData();
            // 0x8000 / 65535 * 255 = 127.5019.
            AssertImage(d, ImageKind.Rgb24Bpp, 3, 1, B(0, 0, 0, 128, 128, 128, 255, 255, 255));
        }

        [Fact]
        public void Rgb8_IsPassedThroughAsRgb24()
        {
            byte[] data = B(255, 0, 0, 0, 255, 0);
            AssertImage(_kit.Create(2, 1, data).CreateImageData(), ImageKind.Rgb24Bpp, 2, 1, data);
        }

        [Fact]
        public void Rgb4_Scales0to15()
        {
            // R=15, G=0, B=8 in 12 bits, padded to two bytes.
            ImageData d = _kit.Create(1, 1, B(0xf0, 0x80), null, 4).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 1, 1, B(255, 0, 136));
        }

        [Fact]
        public void Rgb16_UsesTheHighPrecisionPath()
        {
            ImageData d = _kit.Create(1, 1, B(0xff, 0xff, 0x00, 0x00, 0xff, 0xff), null, 16).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 1, 1, B(255, 0, 255));
        }

        [Fact]
        public void Rgb8_WithDecode_IsRgb24ButNotPassedThrough()
        {
            PdfImage image = _kit.Create(1, 1, B(255, 0, 100), null, 8, Nums(1, 0, 1, 0, 1, 0));
            Assert.True(image.NeedsDecode);
            AssertImage(image.CreateImageData(), ImageKind.Rgb24Bpp, 1, 1, B(0, 255, 155));
        }

        [Fact]
        public void Rgb8_ForcedToRgba()
        {
            ImageData d = _kit.Create(1, 1, B(1, 2, 3)).CreateImageData(true);
            AssertImage(d, ImageKind.Rgba32Bpp, 1, 1, B(1, 2, 3, 255));
        }

        [Fact]
        public void Cmyk8_ConvertsToRgb()
        {
            ImageData d = _kit.Create(1, 1, B(0, 0, 0, 0), Cs("DeviceCMYK")).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 1, 1, B(255, 255, 255));
        }

        [Fact]
        public void Indexed1_UsesThePalette()
        {
            var cs = Indexed("DeviceRGB", 1, B(255, 0, 0, 0, 0, 255));
            ImageData d = _kit.Create(4, 1, B(0x60), cs, 1).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 4, 1, B(255, 0, 0, 0, 0, 255, 0, 0, 255, 255, 0, 0));
        }

        [Fact]
        public void Indexed1_WithDecode10_ReversesTheIndices()
        {
            var cs = Indexed("DeviceRGB", 1, B(255, 0, 0, 0, 0, 255));
            PdfImage image = _kit.Create(4, 1, B(0x60), cs, 1, Nums(1, 0));
            Assert.True(image.NeedsDecode);
            AssertImage(image.CreateImageData(), ImageKind.Rgb24Bpp, 4, 1, B(0, 0, 255, 255, 0, 0, 255, 0, 0, 0, 0, 255));
        }

        [Fact]
        public void Indexed8_WithTheDefaultDecode_NeedsNoDecode()
        {
            var cs = Indexed("DeviceRGB", 2, B(255, 0, 0, 0, 255, 0, 0, 0, 255));
            PdfImage image = _kit.Create(3, 1, B(2, 1, 0), cs, 8, Nums(0, 255));
            Assert.False(image.NeedsDecode);
            AssertImage(image.CreateImageData(), ImageKind.Rgb24Bpp, 3, 1, B(0, 0, 255, 0, 255, 0, 255, 0, 0));
        }

        [Fact]
        public void Indexed4_ColorMapPath()
        {
            // 4 bpc, 2 pixels per byte, more pixels than palette entries.
            var cs = Indexed("DeviceGray", 3, B(0, 80, 160, 240));
            ImageData d = _kit.Create(5, 1, B(0x01, 0x23, 0x30), cs, 4).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 5, 1, B(0, 0, 0, 80, 80, 80, 160, 160, 160, 240, 240, 240, 240, 240, 240));
        }

        // decode arrays

        [Fact]
        public void Decode_Gray8_Inverts()
        {
            ImageData d = _kit.Create(2, 1, B(0, 255), Cs("DeviceGray"), 8, Nums(1, 0)).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 1, B(255, 255, 255, 0, 0, 0));
        }

        [Fact]
        public void Decode_Gray8_NarrowRange()
        {
            // 255 * 0.2 + v * 0.6, truncated: 51, 111, 204.
            ImageData d = _kit.Create(3, 1, B(0, 100, 255), Cs("DeviceGray"), 8, Nums(0.2, 0.8)).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 3, 1, B(51, 51, 51, 111, 111, 111, 204, 204, 204));
        }

        [Fact]
        public void Decode_Gray8_OutOfRangeValuesAreClamped()
        {
            ImageData d = _kit.Create(2, 1, B(0, 255), Cs("DeviceGray"), 8, Nums(-1, 2)).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 1, B(0, 0, 0, 255, 255, 255));
        }

        [Fact]
        public void Decode_Gray4_Inverts()
        {
            ImageData d = _kit.Create(2, 1, B(0x0f), Cs("DeviceGray"), 4, Nums(1, 0)).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 1, B(255, 255, 255, 0, 0, 0));
        }

        [Fact]
        public void Decode_Gray16_Inverts()
        {
            ImageData d = _kit.Create(2, 1, B(0, 0, 0xff, 0xff), Cs("DeviceGray"), 16, Nums(1, 0)).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 1, B(255, 255, 255, 0, 0, 0));
        }

        [Fact]
        public void Decode_ShortArray_IsTreatedAsDefault()
        {
            PdfImage image = _kit.Create(1, 1, B(7), Cs("DeviceGray"), 8, Nums(1));
            Assert.False(image.NeedsDecode);
        }

        // colour key mask

        [Fact]
        public void ColorKeyMask_Rgb_MakesMatchingPixelsTransparent()
        {
            byte[] data = B(255, 0, 0, 0, 255, 0, 255, 0, 0);
            ImageData d = _kit.Create(3, 1, data, null, 8, null, null, Nums(250, 255, 0, 5, 0, 5)).CreateImageData();
            AssertImage(d, ImageKind.Rgba32Bpp, 3, 1, B(255, 0, 0, 0, 0, 255, 0, 255, 255, 0, 0, 0));
        }

        [Fact]
        public void ColorKeyMask_Gray_UsesInclusiveRanges()
        {
            ImageData d = _kit.Create(5, 1, B(50, 100, 125, 150, 200), Cs("DeviceGray"), 8, null, null, Nums(100, 150)).CreateImageData();
            Assert.Equal(B(255, 0, 0, 0, 255), new[] { d.Data[3], d.Data[7], d.Data[11], d.Data[15], d.Data[19] });
            Assert.Equal(B(50, 50, 50, 255), new[] { d.Data[0], d.Data[1], d.Data[2], d.Data[3] });
        }

        [Fact]
        public void ColorKeyMask_IsAppliedToTheRawSamplesBeforeDecode()
        {
            // The sample 0 is keyed out although /Decode maps it to 255.
            ImageData d = _kit.Create(2, 1, B(0, 255), Cs("DeviceGray"), 8, Nums(1, 0), null, Nums(0, 0)).CreateImageData();
            AssertImage(d, ImageKind.Rgba32Bpp, 2, 1, B(255, 255, 255, 0, 0, 0, 0, 255));
        }

        [Fact]
        public void ColorKeyMask_Indexed1()
        {
            var cs = Indexed("DeviceRGB", 1, B(255, 0, 0, 0, 0, 255));
            ImageData d = _kit.Create(2, 1, B(0x40), cs, 1, null, null, Nums(1, 1)).CreateImageData();
            AssertImage(d, ImageKind.Rgba32Bpp, 2, 1, B(255, 0, 0, 255, 0, 0, 255, 0));
        }

        // explicit mask

        [Fact]
        public void Mask_OneBitsAreTransparent()
        {
            byte[] red = B(255, 0, 0, 255, 0, 0, 255, 0, 0, 255, 0, 0);
            PdfImage image = _kit.Create(2, 2, red, mask: _kit.MaskStream(2, 2, B(0x40, 0x80)));
            Assert.NotNull(image.MaskImage);
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 2,
                B(255, 0, 0, 255, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 255));
        }

        [Fact]
        public void Mask_WithDecode10_ZeroBitsAreTransparent()
        {
            byte[] red = B(255, 0, 0, 255, 0, 0, 255, 0, 0, 255, 0, 0);
            PdfImage image = _kit.Create(2, 2, red, mask: _kit.MaskStream(2, 2, B(0x40, 0x80), Nums(1, 0)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 2,
                B(255, 0, 0, 0, 255, 0, 0, 255, 255, 0, 0, 255, 255, 0, 0, 0));
        }

        [Fact]
        public void Mask_LargerThanTheImage_ResizesTheImage()
        {
            PdfImage image = _kit.Create(2, 1, B(255, 0, 0, 0, 255, 0), mask: _kit.MaskStream(4, 2, B(0, 0)));
            Assert.Equal(4, image.DrawWidth);
            Assert.Equal(2, image.DrawHeight);
            byte[] row = B(255, 0, 0, 255, 255, 0, 0, 255, 0, 255, 0, 255, 0, 255, 0, 255);
            var expected = new byte[32];
            Array.Copy(row, 0, expected, 0, 16);
            Array.Copy(row, 0, expected, 16, 16);
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 4, 2, expected);
        }

        [Fact]
        public void Mask_WithoutImageMask_IsIgnored()
        {
            var notAMask = _kit.Stream(B(0), "Width", 1, "Height", 1, "BitsPerComponent", 1);
            PdfImage image = _kit.Create(1, 1, B(1, 2, 3), mask: notAMask);
            Assert.Null(image.MaskImage);
            AssertImage(image.CreateImageData(), ImageKind.Rgb24Bpp, 1, 1, B(1, 2, 3));
        }

        [Fact]
        public void Mask_WithoutDimensions_UsesTheParentDimensions()
        {
            var mask = _kit.Stream(B(0x40), "ImageMask", true);
            PdfImage image = _kit.Create(2, 1, B(255, 0, 0, 255, 0, 0), mask: mask);
            Assert.Equal(2, image.MaskImage.Width);
            Assert.Equal(1, image.MaskImage.Height);
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, B(255, 0, 0, 255, 255, 0, 0, 0));
        }

        // soft mask

        [Fact]
        public void SMask_SameSize_ProvidesTheAlpha()
        {
            PdfImage image = _kit.Create(2, 2, B(10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120),
                smask: _kit.SMask(2, 2, B(0, 100, 255, 50)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 2,
                B(10, 20, 30, 0, 40, 50, 60, 100, 70, 80, 90, 255, 100, 110, 120, 50));
        }

        [Fact]
        public void SMask_SmallerThanTheImage_IsStretched()
        {
            PdfImage image = _kit.Create(2, 2, B(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12), smask: _kit.SMask(1, 1, B(128)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 2,
                B(1, 2, 3, 128, 4, 5, 6, 128, 7, 8, 9, 128, 10, 11, 12, 128));
        }

        [Fact]
        public void SMask_LargerThanTheImage_ResizesTheImage()
        {
            PdfImage image = _kit.Create(1, 1, B(255, 0, 0), smask: _kit.SMask(2, 2, B(10, 20, 30, 40)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 2,
                B(255, 0, 0, 10, 255, 0, 0, 20, 255, 0, 0, 30, 255, 0, 0, 40));
        }

        [Fact]
        public void SMask_4Bpc_Scales()
        {
            PdfImage image = _kit.Create(2, 1, B(1, 2, 3, 4, 5, 6), smask: _kit.SMask(2, 1, B(0x0f), bpc: 4));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, B(1, 2, 3, 0, 4, 5, 6, 255));
        }

        [Fact]
        public void SMask_1Bpc_OneIsOpaque()
        {
            PdfImage image = _kit.Create(2, 1, B(1, 2, 3, 4, 5, 6), smask: _kit.SMask(2, 1, B(0x80), bpc: 1));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, B(1, 2, 3, 255, 4, 5, 6, 0));
        }

        [Fact]
        public void SMask_16Bpc_Scales()
        {
            PdfImage image = _kit.Create(2, 1, B(1, 2, 3, 4, 5, 6), smask: _kit.SMask(2, 1, B(0xff, 0xff, 0, 0), bpc: 16));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, B(1, 2, 3, 255, 4, 5, 6, 0));
        }

        [Fact]
        public void SMask_WithDecode_IsInverted()
        {
            var smask = _kit.Stream(B(0, 255), "Width", 2, "Height", 1, "BitsPerComponent", 8, "ColorSpace", Cs("DeviceGray"),
                "Decode", Nums(1, 0));
            PdfImage image = _kit.Create(2, 1, B(1, 2, 3, 4, 5, 6), smask: smask);
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, B(1, 2, 3, 255, 4, 5, 6, 0));
        }

        [Fact]
        public void SMask_WithoutDimensions_UsesTheParentDimensions()
        {
            var smask = _kit.Stream(B(10, 20), "BitsPerComponent", 8, "ColorSpace", Cs("DeviceGray"));
            PdfImage image = _kit.Create(2, 1, B(1, 2, 3, 4, 5, 6), smask: smask);
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, B(1, 2, 3, 10, 4, 5, 6, 20));
        }

        [Fact]
        public void SMask_TakesPrecedenceOverMask()
        {
            var entries = new object[]
            {
                "Width", 1, "Height", 1, "BitsPerComponent", 8, "ColorSpace", Cs("DeviceRGB"),
                "SMask", _kit.SMask(1, 1, B(77)), "Mask", _kit.MaskStream(1, 1, B(0x80)),
            };
            PdfImage image = _kit.Build(_kit.Stream(B(1, 2, 3), entries));
            Assert.Null(image.MaskImage);
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 1, 1, B(1, 2, 3, 77));
        }

        [Fact]
        public void SMask_WithAnUnsupportedFormat_IsIgnored()
        {
            var entries = new object[]
            {
                "Width", 1, "Height", 1, "BitsPerComponent", 8, "ColorSpace", Cs("DeviceRGB"), "SMask", 42,
            };
            PdfImage image = _kit.Build(_kit.Stream(B(1, 2, 3), entries));
            Assert.Null(image.SoftMask);
            AssertImage(image.CreateImageData(), ImageKind.Rgb24Bpp, 1, 1, B(1, 2, 3));
        }

        // matte

        [Fact]
        public void Matte_IsUndone()
        {
            // 100 = 200 * 128 / 255 pre-blended with a black matte: (100 - 0) * 255 / 128 = 199.2.
            PdfImage image = _kit.Create(1, 1, B(100, 100, 100), smask: _kit.SMask(1, 1, B(128), matte: Nums(0, 0, 0)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 1, 1, B(199, 199, 199, 128));
        }

        [Fact]
        public void Matte_FullyTransparentPixelsBecomeWhite()
        {
            PdfImage image = _kit.Create(1, 1, B(100, 50, 7), smask: _kit.SMask(1, 1, B(0), matte: Nums(0, 0, 0)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 1, 1, B(255, 255, 255, 0));
        }

        [Fact]
        public void Matte_ResultIsClamped()
        {
            // (250 - 0) * 255 / 128 would be 498.
            PdfImage image = _kit.Create(1, 1, B(250, 0, 128), smask: _kit.SMask(1, 1, B(128), matte: Nums(0, 0, 0)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 1, 1, B(255, 0, 255, 128));
        }

        // DeviceRGBA

        [Fact]
        public void DeviceRgba_IsPassedThrough()
        {
            byte[] data = B(1, 2, 3, 4, 5, 6, 7, 8);
            AssertImage(_kit.Create(2, 1, data, Cs("DeviceRGBA")).CreateImageData(), ImageKind.Rgba32Bpp, 2, 1, data);
        }

        // incomplete data

        [Fact]
        public void IncompleteData_FillsOnlyTheRowsPresent()
        {
            ImageData d = _kit.Create(2, 2, B(10, 20), Cs("DeviceGray")).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 2, B(10, 10, 10, 20, 20, 20, 0, 0, 0, 0, 0, 0));
        }

        [Fact]
        public void IncompleteData_OfAPlainRgbImage_IsReturnedAsIs()
        {
            ImageData d = _kit.Create(2, 2, B(1, 2, 3, 4, 5, 6)).CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 2, B(1, 2, 3, 4, 5, 6));
        }

        [Fact]
        public void IncompleteData_WithASoftMask_LeavesTheMissingRowsTransparent()
        {
            PdfImage image = _kit.Create(1, 2, B(10, 20, 30), smask: _kit.SMask(1, 2, B(200, 100)));
            AssertImage(image.CreateImageData(), ImageKind.Rgba32Bpp, 1, 2, B(10, 20, 30, 200, 0, 0, 0, 0));
        }

        [Fact]
        public void IncompleteBitData_ReadsAsZeros()
        {
            ImageData d = _kit.Create(8, 2, B(0xff), Cs("DeviceGray"), 1).CreateImageData(true);
            Assert.Equal(64, d.Data.Length);
            Assert.Equal(255, d.Data[0]);
            Assert.Equal(255, d.Data[28]);
            Assert.Equal(0, d.Data[32]);
        }

        // inline images and colour space resolution

        [Fact]
        public void InlineImage_UsesTheAbbreviationsAndTheResources()
        {
            Dict res = _kit.Xref.D("ColorSpace", _kit.Xref.D("Cs1", Indexed("DeviceRGB", 1, B(255, 0, 0, 0, 255, 0))));
            Core.Stream stream = _kit.Stream(B(0x40), "W", 2, "H", 1, "BPC", 1, "CS", Cs("Cs1"), "I", true);
            PdfImage image = _kit.Build(stream, true, res);
            Assert.True(image.Interpolate);
            ImageData d = image.CreateImageData();
            AssertImage(d, ImageKind.Rgb24Bpp, 2, 1, B(255, 0, 0, 0, 255, 0));
            Assert.True(d.Interpolate);
        }

        [Fact]
        public void NonInlineImage_DoesNotUseTheResourcesForColorSpaceNames()
        {
            Dict res = _kit.Xref.D("ColorSpace", _kit.Xref.D("Cs1", Indexed("DeviceRGB", 1, B(255, 0, 0, 0, 255, 0))));
            Core.Stream stream = _kit.Stream(B(0x40), "W", 2, "H", 1, "BPC", 1, "CS", Cs("Cs1"));
            PdfImage image = _kit.Build(stream, false, res);
            Assert.Equal("DeviceGray", image.ColorSpace.Name);
        }

        [Fact]
        public void InlineImage_ImageMaskDefaultsToOneBit()
        {
            Core.Stream stream = _kit.Stream(B(0x80), "W", 1, "H", 1, "IM", true);
            PdfImage image = _kit.Build(stream, true);
            Assert.True(image.IsImageMask);
            Assert.Equal(1, image.Bpc);
            Assert.Null(image.ColorSpace);
            Assert.Throws<FormatError>(() => image.CreateImageData());
        }

        [Fact]
        public void WithoutColorSpaceAndWithoutAnImageDecoder_ThereIsNothingToDeriveItFrom()
        {
            Core.Stream stream = _kit.Stream(B(1), "Width", 1, "Height", 1, "BitsPerComponent", 8);
            Assert.Throws<PdfException>(() => _kit.Build(stream));
        }

        // errors and limits

        [Fact]
        public void InvalidWidthOrHeight_IsAFormatError()
        {
            object gray = Cs("DeviceGray");
            Assert.Throws<FormatError>(() => _kit.Build(_kit.Stream(B(1), "Height", 1, "BitsPerComponent", 8, "ColorSpace", gray)));
            Assert.Throws<FormatError>(() => _kit.Build(_kit.Stream(B(1), "Width", 1, "BitsPerComponent", 8, "ColorSpace", gray)));
            Assert.Throws<FormatError>(() => _kit.Build(_kit.Stream(B(1), "Width", 0, "Height", 1, "BitsPerComponent", 8, "ColorSpace", gray)));
            Assert.Throws<FormatError>(() => _kit.Build(_kit.Stream(B(1), "Width", -3, "Height", 1, "BitsPerComponent", 8, "ColorSpace", gray)));
            Assert.Throws<FormatError>(() => _kit.Build(_kit.Stream(B(1), "Width", Cs("Height"), "Height", 1, "BitsPerComponent", 8, "ColorSpace", gray)));
        }

        [Fact]
        public void MissingBitsPerComponent_IsAFormatError()
        {
            Assert.Throws<FormatError>(() => _kit.Build(_kit.Stream(B(1), "Width", 1, "Height", 1, "ColorSpace", Cs("DeviceGray"))));
        }

        [Fact]
        public void UnsupportedBitsPerComponent_IsAFormatError()
        {
            Assert.Throws<FormatError>(() => _kit.Create(1, 1, B(1, 2, 3, 4), Cs("DeviceGray"), 32));
        }

        [Fact]
        public void AnImageWhoseBufferWouldExceedTheArrayLimit_IsAFormatError()
        {
            Assert.Throws<FormatError>(() => _kit.Create(100000, 100000, B(1), Cs("DeviceGray")));
        }

        [Fact]
        public void ADrawSizeBeyondTheArrayLimit_IsAFormatError()
        {
            // The raster limit rejects the 60000 x 60000 mask when the image is built (or, failing that, when it is drawn).
            Assert.Throws<FormatError>(() =>
            {
                PdfImage image = _kit.Create(1, 1, B(1, 2, 3), smask: _kit.SMask(60000, 60000, B(1), bpc: 1));
                image.CreateImageData();
            });
        }

        [Fact]
        public void BuildImage_RequiresAStreamWithADictionary()
        {
            Assert.Throws<FormatError>(() => _kit.Build(new Core.Stream(B(1))));
        }

        // FillGrayBuffer

        [Fact]
        public void FillGrayBuffer_4Bpc()
        {
            PdfImage image = _kit.Create(2, 1, B(0x0f), Cs("DeviceGray"), 4);
            var buffer = new byte[2];
            image.FillGrayBuffer(buffer);
            Assert.Equal(B(0, 255), buffer);
            image.FillGrayBuffer(buffer, 0, 0, true);
            Assert.Equal(B(255, 0), buffer);
        }

        [Fact]
        public void FillGrayBuffer_ResamplesWithNearestNeighbour()
        {
            PdfImage image = _kit.Create(2, 2, B(10, 20, 30, 40), Cs("DeviceGray"));
            var buffer = new byte[16];
            image.FillGrayBuffer(buffer, 4, 4);
            Assert.Equal(B(10, 10, 20, 20, 10, 10, 20, 20, 30, 30, 40, 40, 30, 30, 40, 40), buffer);
            var small = new byte[1];
            image.FillGrayBuffer(small, 1, 1);
            Assert.Equal(B(10), small);
        }

        [Fact]
        public void FillGrayBuffer_1Bpc_Resamples_AndHonoursOffsetStrideAndMaxRows()
        {
            PdfImage image = _kit.Create(2, 2, B(0x80, 0x40), Cs("DeviceGray"), 1);
            var buffer = new byte[16];
            image.FillGrayBuffer(buffer, 2, 2, false, 1, 3, 4);
            // First row only (maxRows 1): samples 1 and 0 at offsets 3 and 7.
            Assert.Equal(B(0, 0, 0, 255, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), buffer);
            var big = new byte[16];
            image.FillGrayBuffer(big, 4, 4);
            Assert.Equal(B(255, 255, 0, 0, 255, 255, 0, 0, 0, 0, 255, 255, 0, 0, 255, 255), big);
        }

        [Fact]
        public void FillGrayBuffer_1BpcWithDecode_Inverts()
        {
            PdfImage image = _kit.Create(2, 1, B(0x80), Cs("DeviceGray"), 1, Nums(1, 0));
            var buffer = new byte[2];
            image.FillGrayBuffer(buffer);
            Assert.Equal(B(0, 255), buffer);
        }

        [Fact]
        public void FillGrayBuffer_RejectsColorImages()
        {
            PdfImage image = _kit.Create(1, 1, B(1, 2, 3));
            Assert.Throws<FormatError>(() => image.FillGrayBuffer(new byte[1]));
        }

        // CreateMask

        [Fact]
        public void CreateMask_ReturnsTheBits()
        {
            ImageMaskData m = PdfImage.CreateMask(_kit.MaskStream(8, 1, B(0xb0)));
            Assert.False(m.IsSingleOpaquePixel);
            Assert.Equal(8, m.Width);
            Assert.Equal(1, m.Height);
            Assert.Equal(B(0xb0), m.Data);
        }

        [Fact]
        public void CreateMask_WithDecode10_InvertsTheBits()
        {
            ImageMaskData m = PdfImage.CreateMask(_kit.MaskStream(8, 1, B(0xb0), Nums(1, 0)));
            Assert.Equal(B(0x4f), m.Data);
        }

        [Fact]
        public void CreateMask_WithDecode10_PadsMissingDataWithTransparentBits()
        {
            ImageMaskData m = PdfImage.CreateMask(_kit.MaskStream(8, 2, B(0x0f), Nums(1, 0)));
            Assert.Equal(B(0xf0, 0xff), m.Data);
        }

        [Fact]
        public void CreateMask_WithoutDecode_KeepsShortData()
        {
            ImageMaskData m = PdfImage.CreateMask(_kit.MaskStream(8, 2, B(0x0f)));
            Assert.Equal(B(0x0f), m.Data);
        }

        [Fact]
        public void CreateMask_ReadsInlineKeysAndInterpolate()
        {
            ImageMaskData m = PdfImage.CreateMask(_kit.Stream(B(0x55, 0x80), "W", 9, "H", 1, "IM", true, "I", true, "D", Nums(0, 1)));
            Assert.Equal(9, m.Width);
            Assert.True(m.Interpolate);
            Assert.Equal(B(0x55, 0x80), m.Data);
        }

        [Fact]
        public void CreateMask_SinglePixel()
        {
            // Without /Decode a 0 bit is painted: nothing to draw but the fill colour.
            Assert.True(PdfImage.CreateMask(_kit.MaskStream(1, 1, B(0x00))).IsSingleOpaquePixel);
            Assert.False(PdfImage.CreateMask(_kit.MaskStream(1, 1, B(0x80))).IsSingleOpaquePixel);
            Assert.True(PdfImage.CreateMask(_kit.MaskStream(1, 1, B(0x80), Nums(1, 0))).IsSingleOpaquePixel);
            Assert.False(PdfImage.CreateMask(_kit.MaskStream(1, 1, B(0x00), Nums(1, 0))).IsSingleOpaquePixel);
            Assert.False(PdfImage.CreateMask(_kit.MaskStream(1, 1, new byte[0])).IsSingleOpaquePixel);
        }

        [Fact]
        public void CreateMask_RejectsInvalidDimensions()
        {
            Assert.Throws<FormatError>(() => PdfImage.CreateMask(_kit.Stream(B(0), "ImageMask", true)));
            Assert.Throws<FormatError>(() => PdfImage.CreateMask(_kit.MaskStream(0, 1, B(0))));
            Assert.Throws<FormatError>(() => PdfImage.CreateMask(_kit.MaskStream(200000, 200000, B(0))));
        }

        // downscaling

        [Fact]
        public void CreateDownscaledImageData_AveragesTheBlocks()
        {
            PdfImage image = _kit.Create(2, 2, B(0, 0, 0, 100, 50, 30, 200, 100, 60, 100, 50, 30));
            ImageData d = image.CreateDownscaledImageData(1);
            AssertImage(d, ImageKind.Rgba32Bpp, 1, 1, B(100, 50, 30, 255));
        }

        [Fact]
        public void CreateDownscaledImageData_RejectsColorKeyMasks()
        {
            PdfImage image = _kit.Create(2, 2, new byte[12], null, 8, null, null, Nums(0, 0, 0, 0, 0, 0));
            Assert.Throws<FormatError>(() => image.CreateDownscaledImageData(1));
        }

        // caches

        [Fact]
        public void LocalImageCache_ByNameAndReference()
        {
            var cache = new LocalImageCache<string>();
            cache.Set("Im1", Ref.Get(5, 0), "ref");
            cache.Set("Im1", Ref.Get(5, 0), "second");
            cache.Set("Im2", null, "named");
            cache.Set("Im2", null, "named2");
            Assert.Equal("ref", cache.GetByRef(Ref.Get(5, 0)));
            Assert.Equal("ref", cache.GetByName("Im1"));
            Assert.Equal("named", cache.GetByName("Im2"));
            Assert.Null(cache.GetByName("Im3"));
            Assert.Throws<ArgumentException>(() => cache.Set(null, null, "x"));
        }

        [Fact]
        public void GlobalImageCache_CachesImagesUsedByEnoughPages()
        {
            var cache = new GlobalImageCache();
            Ref r = Ref.Get(7, 0);
            Assert.False(cache.ShouldCache(r, 0));
            Assert.Null(cache.GetData(r, 0));
            Assert.True(cache.ShouldCache(r, 1));
            cache.SetData(r, "data");
            cache.AddByteSize(r, 100);
            cache.AddByteSize(r, 200);
            GlobalImageEntry e = cache.GetData(r, 2);
            Assert.Equal("data", e.Data);
            Assert.Equal(100, e.ByteSize);
            cache.Clear(true);
            Assert.Null(cache.GetData(r, 2));
        }

        [Fact]
        public void GlobalImageCache_SetDataRequiresShouldCache_AndTracksFailures()
        {
            var cache = new GlobalImageCache();
            Ref r = Ref.Get(1, 0);
            Assert.Throws<InvalidOperationException>(() => cache.SetData(r, "x"));
            Assert.False(cache.HasDecodeFailed(r));
            cache.AddDecodeFailed(r);
            Assert.True(cache.HasDecodeFailed(r));
            cache.Clear();
            Assert.False(cache.HasDecodeFailed(r));
        }

        [Fact]
        public void GlobalImageCache_StopsCachingNewImagesAtTheByteLimit()
        {
            var cache = new GlobalImageCache();
            for (int i = 0; i < GlobalImageCache.MinImagesToCache; i++)
            {
                Ref r = Ref.Get(100 + i, 0);
                cache.ShouldCache(r, 0);
                Assert.True(cache.ShouldCache(r, 1));
                cache.SetData(r, i);
                cache.AddByteSize(r, GlobalImageCache.MaxByteSize / 5);
            }
            Ref extra = Ref.Get(500, 0);
            cache.ShouldCache(extra, 0);
            Assert.False(cache.ShouldCache(extra, 1));
        }
    }
}
