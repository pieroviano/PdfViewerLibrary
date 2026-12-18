using System.Drawing;
using System.IO;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the PDF-to-image and PDF-to-text utilities.
    /// </summary>
    public class PdfConversionUtilityTests
    {
        [Fact]
        public void ConvertPdfToFiles_WritesOneJpegPerPageWithTheRenderedText()
        {
            using (var files = new TestFiles())
            {
                var outputDirectory = files.PathFor("images");

                var images = PdfToImageHelper.Instance.ConvertPdfToFiles(files.PdfPath, outputDirectory);

                Assert.Equal(2, images.Length);
                Assert.All(images, path => Assert.Equal(outputDirectory, Path.GetDirectoryName(path)));
                using (var first = new Bitmap(images[0]))
                {
                    Assert.Equal(new Size(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height), first.Size);
                    Assert.True(ImageAssert.CountDarkPixels(first, new Rectangle(60, 60, 260, 90)) > 50);
                    // The border is painted white.
                    Assert.True(ImageAssert.IsUniform(first, new Rectangle(0, 0, 10, first.Height), Color.White));
                }
            }
        }

        [Fact]
        public void ConvertPdfToFiles_WithoutADirectory_UsesANewTempDirectory()
        {
            using (var files = new TestFiles())
            {
                var images = PdfToImageHelper.Instance.ConvertPdfToFiles(files.PdfPath);
                try
                {
                    Assert.Equal(2, images.Length);
                    var directory = new DirectoryInfo(Path.GetDirectoryName(images[0]));
                    // A new directory named by a GUID ("N" format) under %TEMP%.
                    Assert.Matches("^[0-9a-f]{32}$", directory.Name);
                    Assert.True(IsSameDirectory(directory.Parent.FullName, Path.GetTempPath()));
                    Assert.All(images, path => Assert.True(File.Exists(path)));
                }
                finally
                {
                    Directory.Delete(Path.GetDirectoryName(images[0]), true);
                }
            }
        }

        // %TEMP% may be an 8.3 short path, so compare directories by content rather than by name.
        private static bool IsSameDirectory(string first, string second)
        {
            var marker = "marker_" + System.Guid.NewGuid().ToString("N");
            var markerPath = Path.Combine(first, marker);
            File.WriteAllText(markerPath, string.Empty);
            try
            {
                return File.Exists(Path.Combine(second, marker));
            }
            finally
            {
                File.Delete(markerPath);
            }
        }

#if GTK
        [Fact(Skip = "PdfToTextUtility drives a PdfViewer form on a second thread, which GTK does not support (the host crashes); to be reworked in Phase 5 (exports).")]
#else
        [Fact]
#endif
        public void RecognizeFile_ReturnsTheTextOfEveryPage()
        {
            using (var files = new TestFiles())
            {
                var text = PdfToTextUtility.CreateInstance().RecognizeFile(files.PdfPath);

                Assert.Contains(TestPdfBuilder.Page1Line1, text);
                Assert.Contains(TestPdfBuilder.Page1Line2, text);
                Assert.Contains(TestPdfBuilder.Page2Line1, text);
                Assert.Contains(TestPdfBuilder.Page2Line2, text);
            }
        }

#if GTK
        [Fact(Skip = "PdfToTextUtility drives a PdfViewer form on a second thread, which GTK does not support (the host crashes); to be reworked in Phase 5 (exports).")]
#else
        [Fact]
#endif
        public void RecognizeFile_WithATimeout_CompletesWithinIt()
        {
            using (var files = new TestFiles())
            {
                var text = PdfToTextUtility.CreateInstance().RecognizeFile(files.PdfPath, 60000);

                Assert.Contains(TestPdfBuilder.Page2Line2, text);
            }
        }

#if GTK
        [Fact(Skip = "PdfToTextUtility drives a PdfViewer form on a second thread, which GTK does not support (the host crashes); to be reworked in Phase 5 (exports).")]
#else
        [Fact]
#endif
        public void RecognizeFiles_ReturnsOneTextPerFile()
        {
            using (var first = new TestFiles())
            using (var second = new TestFiles())
            {
                var texts = PdfToTextUtility.CreateInstance()
                    .RecognizeFiles(new[] { first.PdfPath, second.PdfPath }, 60000);

                Assert.Equal(2, texts.Length);
                Assert.All(texts, text => Assert.Contains(TestPdfBuilder.Page1Line1, text));
            }
        }
    }
}
