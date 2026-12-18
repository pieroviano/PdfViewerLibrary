using System.Drawing;
using System.Drawing.Imaging;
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

        [Fact]
        public void DistinctIndexes_ListsARepeatedImageOnce()
        {
            PageImageList images = Load("perf_images_repeated.pdf");
            Assert.True(images.DistinctIndexes().Length < 50);
        }
    }
}
