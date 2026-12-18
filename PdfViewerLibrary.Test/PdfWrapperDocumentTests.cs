#pragma warning disable CS0618 // checks the deprecated native wrappers
using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of document loading and document-level properties through the native wrapper.
    /// </summary>
    public class PdfWrapperDocumentTests
    {
        [Fact]
        public void GetPdfWrapper_ReturnsTheWrapperMatchingTheProcessBitness()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(PdfEngineKind.Native))
            {
                var expected = X64Detector.Is64BitProcess
                    ? typeof(Wrapping.x64.PdfWrapper)
                    : typeof(Wrapping.x86.PdfWrapper);
                Assert.IsType(expected, wrapper);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_FromFile_ExposesPageCountAndInformationDictionary(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(2, wrapper.PageCount);
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
                Assert.Equal(TestPdfBuilder.Author, wrapper.Author);
                Assert.Equal(TestPdfBuilder.Subject, wrapper.Subject);
                Assert.Equal(TestPdfBuilder.Keywords, wrapper.Keywords);
                Assert.Equal(TestPdfBuilder.Creator, wrapper.Creator);
                Assert.Equal(TestPdfBuilder.Producer, wrapper.Producer);
            }
        }

        [Theory]
        [AllEngines]
        public void Subject_IsReadEvenAfterTitle(PdfEngineKind engine)
        {
            // Regression: Subject used to test the cached title, so reading Title first made Subject null.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
                Assert.Equal(TestPdfBuilder.Subject, wrapper.Subject);
            }
        }

        [Theory]
        [AllEngines]
        public void Author_IsReadBeforeTitle(PdfEngineKind engine)
        {
            // Regression: Author tested the title buffer, so reading it before Title returned an empty string.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(TestPdfBuilder.Author, wrapper.Author);
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
            }
        }

        [Theory]
        [AllEngines]
        public void CreationAndModificationDates_AreParsedFromThePdfDateFormat(PdfEngineKind engine)
        {
            // Regression: both used to throw FormatException, and the modification date read a non-existent key.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(new DateTime(2024, 1, 2, 3, 4, 5), wrapper.CreationDate);
                Assert.Equal(new DateTime(2024, 6, 7, 8, 9, 10), wrapper.LastModifiedDate);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_FromStream_LoadsTheSameDocument(PdfEngineKind engine)
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                Assert.True(wrapper.LoadPdf(new MemoryStream(TestPdfBuilder.Build())));

                Assert.Equal(2, wrapper.PageCount);
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_RaisesLoadBeginThenLoadCompleted(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                var events = new List<string>();
                wrapper.PdfLoadBegin += (s, e) => events.Add("begin");
                wrapper.PdfLoadCompeted += (s, e) => events.Add("completed");

                wrapper.LoadPdf(files.PdfPath);

                Assert.Equal(new[] { "begin", "completed" }, events);
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_WithAFileThatIsNotAPdf_Throws(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                var path = files.PathFor("not-a-pdf.pdf");
                File.WriteAllText(path, "this is not a pdf");

                Assert.Throws<InvalidDataException>(() => wrapper.LoadPdf(path));
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_WithAMissingFile_ThrowsIOException(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
            {
                Assert.ThrowsAny<IOException>(() => wrapper.LoadPdf(files.PathFor("missing.pdf")));
            }
        }

        [Theory]
        [AllEngines]
        public void LoadPdf_StartsOnTheFirstPageWithTheDefaultViewSettings(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(1, wrapper.CurrentPage);
                Assert.Equal(72, wrapper.Zoom);
                Assert.Equal(72, wrapper.RenderDpi);
                Assert.Equal(TestPdfBuilder.Page1Width, wrapper.PageWidth);
                Assert.Equal(TestPdfBuilder.Page1Height, wrapper.PageHeight);
                Assert.False(wrapper.IsBusy);
                Assert.False(wrapper.IsJpgBusy);
            }
        }

        [Fact]
        public void TryLoadPdf_SucceedsForAValidPdf()
        {
            using (var files = new TestFiles())
            {
                var loader = new PdfTryLoader();

                loader.TryLoadPdf(files.PdfPath);

                Assert.True(loader.TryLoadPdfOk);
                Assert.True(loader.AutoEvent.WaitOne(0));
            }
        }

        [Fact]
        public void TryLoadPdf_FailsWithoutThrowingForAnInvalidFile()
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("broken.pdf");
                File.WriteAllText(path, "broken");
                var loader = new PdfTryLoader();

                loader.TryLoadPdf(path);

                Assert.False(loader.TryLoadPdfOk);
                Assert.False(loader.AutoEvent.WaitOne(0));
            }
        }
    
        [Theory]
        [RenderingEngines]
        public void PageSize_IsTruncatedAtAFractionalZoom(PdfEngineKind engine)
        {
            // 792 pt at 100.5 dpi is 1105.5 pixels: the native engine reports 1105.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                wrapper.Zoom = 100.5;
                Assert.True(wrapper.RenderPage(IntPtr.Zero));

                Assert.Equal(854, wrapper.PageWidth);
                Assert.Equal(1105, wrapper.PageHeight);

                // Page 2 is 595 pt wide: 830.5 pixels.
                wrapper.CurrentPage = 2;
                Assert.True(wrapper.RenderPage(IntPtr.Zero));
                Assert.Equal(830, wrapper.PageWidth);
            }
        }

        [Theory]
        [RenderingEngines]
        public void DrawPageHdc_PaintsTheRenderedPageSize(PdfEngineKind engine)
        {
            // Both sizes have a fractional part above .5 at these zooms; page 2 is turned by 90 degrees.
            // The native engine paints the rounded size, the managed engine the truncated one (DIFFERENCES.md).
            var native = engine == PdfEngineKind.Native;
            AssertPaintedExtent(engine, 1, 100.07, native ? 851 : 850, native ? 1101 : 1100);
            AssertPaintedExtent(engine, 2, 100.02, native ? 1170 : 1169, native ? 827 : 826);
        }

        private static void AssertPaintedExtent(PdfEngineKind engine, int page, double zoom, int expectedWidth, int expectedHeight)
        {
            var magenta = Color.FromArgb(255, 0, 255);
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                wrapper.Zoom = zoom;
                wrapper.CurrentPage = page;
                Assert.True(wrapper.RenderPage(IntPtr.Zero));

                using (var bitmap = new Bitmap(expectedWidth + 3, expectedHeight + 3))
                {
                    wrapper.ClientBounds = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
                    using (var graphics = Graphics.FromImage(bitmap))
                    {
                        graphics.Clear(magenta);
                        var hdc = graphics.GetHdc();
                        try
                        {
                            Assert.True(wrapper.DrawPageHdc(hdc));
                        }
                        finally
                        {
                            graphics.ReleaseHdc(hdc);
                        }
                    }

                    // The page is white: it covers exactly the rendered size, the extra rows and columns stay untouched.
                    int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                    for (var y = 0; y < bitmap.Height; y++)
                    {
                        for (var x = 0; x < bitmap.Width; x++)
                        {
                            if (bitmap.GetPixel(x, y).ToArgb() != magenta.ToArgb())
                            {
                                minX = Math.Min(minX, x);
                                minY = Math.Min(minY, y);
                                maxX = Math.Max(maxX, x);
                                maxY = Math.Max(maxY, y);
                            }
                        }
                    }

                    Assert.Equal(new Rectangle(0, 0, expectedWidth, expectedHeight), Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1));
                }
            }
        }
    }
}
