using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Images;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Images
{
    /// <summary>
    /// Images of the pdf.js corpus decoded through the real filters. The FNV-1a checksums are regression values
    /// recorded from this port (the pixels were also inspected visually); the JBIG2 pictures are additionally checked
    /// against the independent reference checksum of the JBIG2 tests.
    /// </summary>
    public class ImageCorpusTests
    {
        public static IEnumerable<object[]> Cases()
        {
            // file, image name, DrawWidth, DrawHeight, kind, data length, FNV-1a of the data
            // DCT
            yield return Row("xobject-image.pdf", "SomeImage", 200, 100, ImageKind.Rgb24Bpp, 60000, 0x2e690345);
            yield return Row("decodeACSuccessive.pdf", "Im1", 73, 76, ImageKind.Rgb24Bpp, 16644, 0x5455db61);
            yield return Row("cmykjpeg.pdf", "Im0", 200, 150, ImageKind.Rgb24Bpp, 90000, 0x71a6b92b);
            yield return Row("alphatrans.pdf", "I1", 170, 170, ImageKind.Rgb24Bpp, 86700, 0x813150dd);
            // JPX
            yield return Row("jp2k-resetprob.pdf", "Im0", 40, 27, ImageKind.Rgb24Bpp, 3240, 0x3ea0dddb);
            // Gray image with subsampled component, replicated to full size.
            yield return Row("jpx_subsampling.pdf", "C", 32, 32, ImageKind.Rgb24Bpp, 3072, 0xe18721c5);
            yield return Row("jpx_numcomps.pdf", "B", 32, 32, ImageKind.Rgba32Bpp, 4096, 0x3c52a8dd);
            yield return Row("jpx_smaskindata.pdf", "Im8", 2, 1, ImageKind.Rgba32Bpp, 8, 0x4790a4b2);
            // JBIG2 and CCITT
            yield return Row("bitmap-template1.pdf", "Im", 399, 400, ImageKind.Grayscale1Bpp, 20000, 0xcda5aa18);
            yield return Row("bitmap-stripe.pdf", "Im", 399, 400, ImageKind.Grayscale1Bpp, 20000, 0xcda5aa18);
            yield return Row("ccitt_EndOfBlock_false.pdf", "Im1", 81, 26, ImageKind.Grayscale1Bpp, 286, 0x6a9a6695);
            yield return Row("ccitt_EndOfBlock_false.pdf", "Im3", 81, 26, ImageKind.Grayscale1Bpp, 286, 0xd6051b96);
            yield return Row("images_1bit_grayscale.pdf", "Im6", 105, 29, ImageKind.Grayscale1Bpp, 406, 0x162aa7c7);
            // Flate with predictors
            yield return Row("issue22487.pdf", "Im1", 8, 8, ImageKind.Rgb24Bpp, 192, 0xce2c3ec5);
            // Indexed, Separation / DeviceN (function based), CalRGB
            yield return Row("issue12213.pdf", "Im0", 684, 74, ImageKind.Rgb24Bpp, 151848, 0x6733fbe5);
            yield return Row("issue10339_reduced.pdf", "Im1", 39, 40, ImageKind.Rgb24Bpp, 4680, 0x9e5465a3);
            yield return Row("issue10339_reduced.pdf", "Im2", 39, 40, ImageKind.Rgb24Bpp, 4680, 0xbaa32930);
            yield return Row("issue7200.pdf", "Img1", 501, 583, ImageKind.Rgb24Bpp, 876249, 0x5c5a7252);
            yield return Row("colorspace_atan.pdf", "X4", 256, 256, ImageKind.Rgb24Bpp, 196608, 0xa727fd9f);
            yield return Row("issue6099.pdf", "img0", 59, 59, ImageKind.Rgb24Bpp, 10443, 0xed58763b);
            // SMask, Mask, colour key mask
            yield return Row("160F-2019.pdf", "Im0", 102, 72, ImageKind.Rgba32Bpp, 29376, 0x71aa8779);
            yield return Row("blendmode.pdf", "I2", 100, 100, ImageKind.Rgba32Bpp, 40000, 0x52414998);
            yield return Row("perf_images_masks.pdf", "Im1", 800, 520, ImageKind.Rgba32Bpp, 1664000, 0x83c7c1fa);
            yield return Row("perf_images_masks.pdf", "Im2", 800, 520, ImageKind.Rgba32Bpp, 1664000, 0x5d5fee4b);
            yield return Row("perf_images_masks.pdf", "Im4", 800, 520, ImageKind.Rgba32Bpp, 1664000, 0xa9166a14);
            yield return Row("smaskdim.pdf", "Im0", 76, 102, ImageKind.Rgba32Bpp, 31008, 0x59833365);
            yield return Row("issue21570.pdf", "Im13", 128, 128, ImageKind.Rgba32Bpp, 65536, 0x9e5dd725);
        }

        private static object[] Row(string file, string name, int w, int h, ImageKind kind, int length, uint fnv)
        {
            return new object[] { file, name, w, h, kind, length, fnv };
        }

        private static ImageData Decode(string file, string name, out PdfImage image)
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf(file));
            for (int p = 0; p < pdf.Catalog.NumPages; p++)
            {
                foreach (var kv in ImageTestKit.PageImages(pdf, p))
                {
                    if (kv.Key != name) continue;
                    var kit = new ImageTestKit(pdf.Xref);
                    image = kit.Build(kv.Value);
                    return image.CreateImageData();
                }
            }
            throw new KeyNotFoundException(file + " " + name);
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void DecodesToTheExpectedPixels(string file, string name, int width, int height, ImageKind kind, int length, uint fnv)
        {
            PdfImage image;
            ImageData d = Decode(file, name, out image);
            Assert.Equal(width, d.Width);
            Assert.Equal(height, d.Height);
            Assert.Equal(kind, d.Kind);
            Assert.Equal(length, d.Data.Length);
            Assert.Equal(fnv, ImageTestKit.Fnv(d.Data));
        }

        [Fact]
        public void JpxSMaskInData_ProducesTheAlphaOfTheCodestream()
        {
            // SMaskInData 1: the alpha channel of the JPX data is the opacity.
            PdfImage image;
            ImageData d = Decode("jpx_smaskindata.pdf", "Im8", out image);
            Assert.Equal(new byte[] { 0xff, 0x00, 0x00, 0x80, 0x00, 0xff, 0x00, 0xff }, d.Data);
        }

        [Fact]
        public void JpxSMaskInData2_UndoesThePremultiplication()
        {
            PdfImage image;
            ImageData d = Decode("jpx_smaskindata.pdf", "Im5", out image);
            Assert.Equal(new byte[] { 0xff, 0xff, 0xff, 0x80, 0xff, 0xff, 0xff, 0x00 }, d.Data);
            Assert.Equal("DeviceRGBA", image.ColorSpace.Name);
        }

        [Fact]
        public void JbigPicturesMatchTheReferenceChecksumOfTheJbig2Tests()
        {
            PdfImage image;
            ImageData d = Decode("bitmap-template1.pdf", "Im", out image);
            Assert.Equal(1, image.Bpc);
            Assert.Equal(Jbig2.Jbig2CorpusData.ReferenceChecksum, ImageTestKit.Fnv(d.Data));
        }

        [Fact]
        public void InvertedCcittImage_NeedsDecode()
        {
            PdfImage image;
            Decode("images_1bit_grayscale.pdf", "Im6", out image);
            Assert.True(image.NeedsDecode);
            Assert.Equal(new double[] { 1, 0 }, image.Decode);
        }

        [Fact]
        public void IndexedImageWithInvertedDecode_UsesTheDecodedIndices()
        {
            PdfImage image;
            Decode("issue10339_reduced.pdf", "Im1", out image);
            Assert.True(image.NeedsDecode);
            Assert.Equal("Indexed", image.ColorSpace.Name);
        }

        [Fact]
        public void ColorKeyMaskImage_HasTheMaskRanges()
        {
            PdfImage image;
            ImageData d = Decode("perf_images_masks.pdf", "Im2", out image);
            Assert.NotNull(image.ColorKeyMask);
            Assert.Equal(image.NumComps * 2, image.ColorKeyMask.Length);
            Assert.Equal(ImageKind.Rgba32Bpp, d.Kind);
        }

        [Fact]
        public void MaskImagesOfTheCorpus_ProduceBitMasks()
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf("issue4379.pdf"));
            bool found = false;
            foreach (var kv in ImageTestKit.PageImages(pdf, 0))
            {
                var dict = kv.Value.Dict;
                if (!(dict.Get("ImageMask") is bool) || !(bool)dict.Get("ImageMask")) continue;
                ImageMaskData m = PdfImage.CreateMask(kv.Value);
                Assert.False(m.IsSingleOpaquePixel);
                Assert.Equal(((m.Width + 7) / 8) * m.Height, m.Data.Length);
                found = true;
            }
            Assert.True(found);
        }

        [Fact]
        public void CorruptImageDictionary_IsAFormatError()
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf("issue4575.pdf"));
            var kv = ImageTestKit.PageImages(pdf, 0)[0];
            Assert.Throws<FormatError>(() => new ImageTestKit(pdf.Xref).Build(kv.Value));
        }

        [Fact]
        public void LargeImagesCanBeDecodedReduced()
        {
            // 2480x1748 CalGray bilevel scan: a /4 reduction needs no full-size RGBA buffer.
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf("issue5747.pdf"));
            var kv = ImageTestKit.PageImages(pdf, 0)[0];
            PdfImage image = new ImageTestKit(pdf.Xref).Build(kv.Value);
            ImageData d = image.CreateDownscaledImageData(2);
            Assert.Equal(620, d.Width);
            Assert.Equal(437, d.Height);
            Assert.Equal(ImageKind.Rgba32Bpp, d.Kind);
            Assert.Equal(620 * 437 * 4, d.Data.Length);
        }
    }
}
