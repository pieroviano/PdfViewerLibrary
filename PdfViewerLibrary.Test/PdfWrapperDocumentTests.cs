#pragma warning disable CS0618 // checks the deprecated native wrappers
using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of document loading and document-level properties through the native wrapper.
    /// </summary>
    public class PdfWrapperDocumentTests
    {
        [Fact]
        public void LoadPdf_FromFile_ExposesPageCountAndInformationDictionary()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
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

        [Fact]
        public void Subject_IsReadEvenAfterTitle()
        {
            // Regression: Subject used to test the cached title, so reading Title first made Subject null.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
                Assert.Equal(TestPdfBuilder.Subject, wrapper.Subject);
            }
        }

        [Fact]
        public void Author_IsReadBeforeTitle()
        {
            // Regression: Author tested the title buffer, so reading it before Title returned an empty string.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(TestPdfBuilder.Author, wrapper.Author);
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void CreationAndModificationDates_AreParsedFromThePdfDateFormat()
        {
            // Regression: both used to throw FormatException, and the modification date read a non-existent key.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(new DateTime(2024, 1, 2, 3, 4, 5), wrapper.CreationDate);
                Assert.Equal(new DateTime(2024, 6, 7, 8, 9, 10), wrapper.LastModifiedDate);
            }
        }

        [Fact]
        public void LoadPdf_FromStream_LoadsTheSameDocument()
        {
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.True(wrapper.LoadPdf(new MemoryStream(TestPdfBuilder.Build())));

                Assert.Equal(2, wrapper.PageCount);
                Assert.Equal(TestPdfBuilder.Title, wrapper.Title);
            }
        }

        [Fact]
        public void LoadPdf_RaisesLoadBeginThenLoadCompleted()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                var events = new List<string>();
                wrapper.PdfLoadBegin += (s, e) => events.Add("begin");
                wrapper.PdfLoadCompeted += (s, e) => events.Add("completed");

                wrapper.LoadPdf(files.PdfPath);

                Assert.Equal(new[] { "begin", "completed" }, events);
            }
        }

        [Fact]
        public void LoadPdf_WithAFileThatIsNotAPdf_Throws()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                var path = files.PathFor("not-a-pdf.pdf");
                File.WriteAllText(path, "this is not a pdf");

                Assert.Throws<InvalidDataException>(() => wrapper.LoadPdf(path));
            }
        }

        [Fact]
        public void LoadPdf_WithAMissingFile_ThrowsIOException()
        {
            using (var files = new TestFiles())
            using (var wrapper = new PdfWrapperCreator().GetPdfWrapper())
            {
                Assert.ThrowsAny<IOException>(() => wrapper.LoadPdf(files.PathFor("missing.pdf")));
            }
        }

        [Fact]
        public void LoadPdf_StartsOnTheFirstPageWithTheDefaultViewSettings()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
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
    
        [Fact]
        public void PageSize_IsTruncatedAtAFractionalZoom()
        {
            // 792 pt at 100.5 dpi is 1105.5 pixels: the native files.PdfPath reports 1105.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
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

        private static void AssertPaintedExtent(int page, double zoom, int expectedWidth, int expectedHeight)
        {
            var magenta = Color.FromArgb(255, 0, 255);
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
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
