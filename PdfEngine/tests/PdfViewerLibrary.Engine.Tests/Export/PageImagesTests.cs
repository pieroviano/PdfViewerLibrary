using System.Drawing;
#if !ENGINE_NO_GDI
using System.Drawing.Imaging;
#endif
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Export;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    /// <summary>The image listing; counts and sizes were observed on the replaced engine.</summary>
    public class PageImagesTests
    {
        private static PageImageList Load(string pdf)
        {
            return PageImageList.Load(PdfFile.Open(Corpus.ReadPdf(pdf)).Catalog.GetPage(0));
        }

        [Theory]
        [InlineData("alphatrans.pdf", 1)]
        [InlineData("images.pdf", 5)]
        [InlineData("perf_images_masks.pdf", 6)]
        [InlineData("perf_images_inline.pdf", 1200)]
        [InlineData("perf_images_repeated.pdf", 3000)]
        [InlineData("tracemonkey.pdf", 0)]
        public void Count_IsTheNumberOfImageDrawings(string pdf, int expected)
        {
            Assert.Equal(expected, Load(pdf).Count);
        }

        [Fact]
        public void Images_AreInDrawingOrderAtTheirOwnResolution()
        {
            PageImageList images = Load("images.pdf");
            Assert.Equal(new Size(1600, 1608), images.GetSize(0));
            Assert.Equal(new Size(500, 504), images.GetSize(1));
            Assert.Equal(new Size(1023, 626), images.GetSize(2));
            Assert.Equal(new Size(2980, 2977), images.GetSize(3));
            Assert.Equal(new Size(1361, 702), images.GetSize(4));
        }

#if !ENGINE_NO_GDI
        [Fact]
        public void GetImage_ReturnsRgbBitmapsAndNullPastTheEnd()
        {
            PageImageList images = Load("alphatrans.pdf");
            using (Bitmap bitmap = images.GetImage(0))
            {
                Assert.Equal(new Size(170, 170), bitmap.Size);
                Assert.Equal(PixelFormat.Format24bppRgb, bitmap.PixelFormat);
            }
            Assert.Null(images.GetImage(1));
            Assert.Null(images.GetImage(-1));
        }

        [Fact]
        public void GetImage_ReturnsStencilMasksAsGrayBitmaps()
        {
            PageImageList images = Load("perf_images_stencil_masks.pdf");
            Assert.True(images.Count > 0);
            using (Bitmap bitmap = images.GetImage(0))
            {
                Assert.Equal(PixelFormat.Format8bppIndexed, bitmap.PixelFormat);
            }
            // Images with a /Mask or /SMask are returned as their colour data.
            using (Bitmap bitmap = Load("perf_images_masks.pdf").GetImage(0))
            {
                Assert.Equal(new Size(800, 520), bitmap.Size);
                Assert.Equal(PixelFormat.Format24bppRgb, bitmap.PixelFormat);
            }
        }
#endif

        [Fact]
        public void GetImageData_ReturnsRgbPixelsAndNullPastTheEnd()
        {
            PageImageList images = Load("alphatrans.pdf");
            RawImageData image = images.GetImageData(0);
            Assert.Equal(170, image.Width);
            Assert.Equal(170, image.Height);
            Assert.Equal(RawImageFormat.Rgb24, image.Format);
            Assert.Equal(170 * 3, image.Stride);
            Assert.Equal(image.Stride * image.Height, image.Data.Length);
            Assert.Null(images.GetImageData(1));
            Assert.Null(images.GetImageData(-1));
        }

        [Fact]
        public void GetImageData_ReturnsStencilMasksAsGray()
        {
            PageImageList images = Load("perf_images_stencil_masks.pdf");
            Assert.True(images.Count > 0);
            Assert.Equal(RawImageFormat.Gray8, images.GetImageData(0).Format);
            RawImageData color = Load("perf_images_masks.pdf").GetImageData(0);
            Assert.Equal(800, color.Width);
            Assert.Equal(520, color.Height);
            Assert.Equal(RawImageFormat.Rgb24, color.Format);
        }

        [Fact]
        public void GetImageData_AgreesWithTheSizeAndEncodesToPng()
        {
            PageImageList images = Load("alphatrans.pdf");
            RawImageData image = images.GetImageData(0);
            Assert.Equal(images.GetSize(0), new Size(image.Width, image.Height));
            byte[] png = image.ToPng();
            using (RefImage back = RefImage.FromPng(png))
            {
                Assert.Equal(170, back.Width);
                RefColor c = back.GetPixel(10, 20);
                int o = 20 * image.Stride + 10 * 3;
                Assert.Equal(image.Data[o], c.R);
                Assert.Equal(image.Data[o + 1], c.G);
                Assert.Equal(image.Data[o + 2], c.B);
            }
        }

        [Fact]
        public void DistinctIndexes_ListsARepeatedImageOnce()
        {
            PageImageList images = Load("perf_images_repeated.pdf");
            Assert.True(images.DistinctIndexes().Length < 50);
        }
    }
}
