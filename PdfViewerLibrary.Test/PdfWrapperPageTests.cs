using System.Drawing;
using System.Linq;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the per-page API (<see cref="IPdfPage" />) through the native wrapper.
    /// </summary>
    public class PdfWrapperPageTests
    {
        // Page sizes are reported in tenths of a millimetre: points / 72 * 254.
        private const double TenthsOfMillimetrePerPoint = 254.0 / 72.0;

        [Theory]
        [AllEngines]
        public void Pages_AreKeyedByOneBasedPageNumber(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(new[] { 1, 2 }, wrapper.Pages.Keys.OrderBy(k => k));
            }
        }

        [Theory]
        [AllEngines]
        public void PageSizeAndRotation_ComeFromTheMediaBox(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var pages = wrapper.Pages;

                Assert.Equal(TestPdfBuilder.Page1Width * TenthsOfMillimetrePerPoint, pages[1].Width, 1);
                Assert.Equal(TestPdfBuilder.Page1Height * TenthsOfMillimetrePerPoint, pages[1].Height, 1);
                Assert.Equal(0, pages[1].Rotation);
                Assert.Equal(TestPdfBuilder.Page2Width * TenthsOfMillimetrePerPoint, pages[2].Width, 1);
                Assert.Equal(TestPdfBuilder.Page2Height * TenthsOfMillimetrePerPoint, pages[2].Height, 1);
                Assert.Equal(TestPdfBuilder.Page2Rotation, pages[2].Rotation);
            }
        }

        [Theory]
        [AllEngines]
        public void IsoaName_NamesLetterAndIsoPageSizes(PdfEngineKind engine)
        {
            // Regression: reading the name of a Letter page freed a string literal and crashed the process.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var pages = wrapper.Pages;

                Assert.Equal("letter", pages[1].IsoaName);
                Assert.Equal("A4", pages[2].IsoaName);
            }
        }

        [Theory]
        [RenderingEngines]
        public void Text_ReturnsEachLineOfThePageEndedByAFormFeed(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var pages = wrapper.Pages;

                Assert.Equal(TestPdfBuilder.Page1Line1 + "\r\n" + TestPdfBuilder.Page1Line2 + "\r\n\f", pages[1].Text);
                Assert.Equal(TestPdfBuilder.Page2Line1 + "\r\n" + TestPdfBuilder.Page2Line2 + "\r\n\f", pages[2].Text);
            }
        }

        [Theory]
        [RenderingEngines]
        public void ImagesCount_IsZeroForATextOnlyPage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(0, wrapper.Pages[1].ImagesCount);
            }
        }

        [Theory]
        [RenderingEngines]
        public void HasText_IsTrueOverAWordAndFalseOnEmptyArea(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var page = wrapper.Pages[1];

                Assert.True(page.HasText(80, 90));
                Assert.False(page.HasText(500, 700));
            }
        }

        [Theory]
        [RenderingEngines]
        public void WordList_DescribesWordsWithFontColourAndLayout(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var words = wrapper.Pages[1].WordList.Where(w => !string.IsNullOrEmpty(w.Word)).ToList();

                var alpha = words.Single(w => w.Word == "Alpha");
                var second = words.Single(w => w.Word == "Second");
                Assert.Equal("Helvetica", alpha.FontName);
                Assert.Equal(24, alpha.FontSize);
                Assert.Equal(Color.Black.ToArgb(), alpha.ForeColor.ToArgb());
                Assert.Equal(5, alpha.Length);
                Assert.True(alpha.Bounds.Width > 0 && alpha.Bounds.Height > 0);
                // The second line is below the first one, in top-down device coordinates.
                Assert.True(second.Bounds.Top > alpha.Bounds.Bottom);
                Assert.Contains(words, w => w.Word == "World");
                Assert.Contains(words, w => w.Word == "beta");
            }
        }

        [Fact(Skip = "Known defect in the native PDFTextWordList: the first word of the page is missing and an empty word is appended.")]
        public void WordList_ContainsExactlyTheWordsOfThePage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var words = wrapper.Pages[1].WordList.Select(w => w.Word);

                Assert.Equal(new[] { "Hello", "Alpha", "World", "Second", "line", "beta" }, words);
            }
        }

        [Fact(Skip = "Known defect in the native PDFPage.GetBitmap: it throws AccessViolationException.")]
        public void GetBitmap_RendersThePageAtTheRequestedResolution()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var bitmap = wrapper.Pages[1].GetBitmap(72.0))
            {
                Assert.Equal(new Size(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height), bitmap.Size);
            }
        }

        [Fact(Skip = "Known defect in the native PDFPage.ExtractText: it returns an empty string for any rectangle.")]
        public void ExtractText_ReturnsTheTextInsideTheRectangle()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Contains("Alpha", wrapper.Pages[1].ExtractText(new Rectangle(0, 0, 2000, 2000)));
            }
        }

        [Fact]
        public void ManagedWordList_ContainsExactlyTheWordsOfThePage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var words = wrapper.Pages[1].WordList.Select(w => w.Word);

                Assert.Equal(new[] { "Hello", "Alpha", "World", "Second", "line", "beta" }, words);
            }
        }

        [Fact]
        public void ManagedGetBitmap_RendersThePageAtTheRequestedResolution()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                using (var bitmap = wrapper.Pages[1].GetBitmap(72.0))
                {
                    Assert.Equal(new Size(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height), bitmap.Size);
                    Assert.True(ImageAssert.CountDarkPixels(bitmap, new Rectangle(60, 60, 260, 90)) > 50);
                }

                using (var bitmap = wrapper.Pages[1].GetBitmap(100, 120))
                {
                    Assert.Equal(new Size(100, 120), bitmap.Size);
                }
            }
        }

        [Fact]
        public void ManagedExtractText_ReturnsTheTextInsideTheRectangle()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var page = wrapper.Pages[1];

                Assert.Contains("Alpha", page.ExtractText(new Rectangle(0, 0, 2000, 2000)));
                Assert.Equal(string.Empty, page.ExtractText(new Rectangle(400, 500, 100, 100)));
            }
        }

        [Fact]
        public void ManagedThumbnail_IsRenderedInTheBackgroundAndThenReturned()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            using (var finished = new System.Threading.ManualResetEventSlim())
            {
                var page = wrapper.Pages[1];
                page.RenderThumbnailFinished += (s, e) =>
                {
                    if (e.Success)
                    {
                        finished.Set();
                    }
                };

                page.LoadThumbnail(306, 396).Dispose();

                Assert.True(finished.Wait(System.TimeSpan.FromSeconds(60)));
                var thumbnail = page.LoadThumbnail(306, 396);
                Assert.True(ImageAssert.CountDarkPixels(thumbnail, new Rectangle(0, 0, 306, 396)) > 10);
            }
        }

        [Theory]
        [RenderingEngines]
        public void LoadThumbnail_ReturnsABitmapOfTheRequestedSize(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var thumbnail = wrapper.Pages[1].LoadThumbnail(50, 60))
            {
                Assert.Equal(new Size(50, 60), thumbnail.Size);
            }
        }

        [Theory]
        [RenderingEngines]
        public void DisposeAndReload_WhileThumbnailsRender_DoNotCrash(PdfEngineKind engine)
        {
            // Regression: the document was deleted while the thumbnail thread was still rendering from it.
            using (var files = new TestFiles())
            {
                for (var i = 0; i < 10; i++)
                {
                    using (var wrapper = TestFiles.Open(files.PdfPath, engine))
                    {
                        QueueThumbnails(wrapper);
                        Assert.True(wrapper.LoadPdf(files.PdfPath));
                        QueueThumbnails(wrapper);
                    }
                }
            }
        }

        private static void QueueThumbnails(IPdfWrapper wrapper)
        {
            for (var page = 1; page <= wrapper.PageCount; page++)
            {
                wrapper.Pages[page].LoadThumbnail(400, 520);
            }
        }

        [Theory]
        [RenderingEngines]
        public void TextStream_IsAvailable(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.NotNull(wrapper.Pages[1].TextStream);
            }
        }
    }
}
