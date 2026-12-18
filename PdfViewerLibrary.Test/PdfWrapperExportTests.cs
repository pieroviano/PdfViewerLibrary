using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using NSubstitute;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the text, HTML, JPEG and PostScript exports.
    /// </summary>
    public class PdfWrapperExportTests
    {
        private static readonly TimeSpan ExportTimeout = TimeSpan.FromSeconds(60);

        [Theory]
        [RenderingEngines]
        public void ExportText_WritesTheTextOfEveryPageInOrder(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var output = files.PathFor("out.txt");

                Assert.Equal(0, wrapper.ExportText(output, 1, 2, false, false));

                var text = File.ReadAllText(output);
                var positions = new[]
                {
                    TestPdfBuilder.Page1Line1, TestPdfBuilder.Page1Line2, TestPdfBuilder.Page2Line1,
                    TestPdfBuilder.Page2Line2
                }.Select(line => text.IndexOf(line, StringComparison.Ordinal)).ToList();
                Assert.DoesNotContain(-1, positions);
                Assert.Equal(positions.OrderBy(p => p), positions);
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportText_ForASinglePage_ExcludesTheOtherPages(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var output = files.PathFor("page2.txt");

                Assert.Equal(0, wrapper.ExportText(output, 2, 2, true, false));

                var text = File.ReadAllText(output);
                Assert.Contains("gamma", text);
                Assert.DoesNotContain("beta", text);
            }
        }

        [Fact]
        public void ExportHtml_WithTheDefaultParameters_WritesOnePagePerFileAndAnIndex()
        {
            // Regression: creating the parameters recursed until the stack overflowed and killed the process.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var parameters = ExportHtmlParamsHelper.GetInstance();
                parameters.ImageExtension = "png";
                parameters.JpegQuality = 60;

                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("out.html"), 1, 2, parameters));

                Assert.True(File.Exists(files.PathFor("out.html")));
                Assert.Contains("Alpha", File.ReadAllText(files.PathFor("out-1.html")));
                Assert.Contains("gamma", File.ReadAllText(files.PathFor("out-2.html")));
            }
        }

        [Fact]
        public void ExportHtml_AcceptsAnyIExportHtmlParamsImplementation()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var parameters = Substitute.For<IExportHtmlParams>();
                parameters.ImageExtension.Returns("png");
                parameters.EncodeName.Returns("UTF-8");
                parameters.Zoom.Returns(1.0);
                parameters.JpegQuality.Returns(75);
                parameters.ComplexMode.Returns(true);
                parameters.HtmlLinks.Returns(true);

                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("custom.html"), 1, 1, parameters));

                Assert.Contains("Alpha", File.ReadAllText(files.PathFor("custom-1.html")));
                _ = parameters.Received().ImageExtension;
            }
        }

        [Fact]
        public void ExportHtml_WithNullParameters_Throws()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Throws<ArgumentNullException>(() => wrapper.ExportHtml(files.PathFor("x.html"), 1, 1, null));
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportJpg_WritesAJpegAndReportsProgressForEveryPage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                var progress = new List<string>();
                wrapper.ExportJpgProgress += (s, e) =>
                {
                    lock (progress)
                    {
                        progress.Add(e.CurrentPage + "/" + e.PageCount);
                    }

                    e.ReturnValue = true;
                };
                wrapper.ExportJpgFinished += (s, e) => finished.Set();
                var output = files.PathFor("page.jpg");

                Assert.Equal(0, wrapper.ExportJpg(output, 1, 2, 30, 50, 0));

                Assert.True(finished.Wait(ExportTimeout));
                Assert.Equal(new[] { "1/2", "2/2" }, progress);
                AssertIsJpeg(output);
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportJpg_WithQualityOnly_ExportsTheDocument(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                wrapper.ExportJpgProgress += (s, e) => e.ReturnValue = true;
                wrapper.ExportJpgFinished += (s, e) => finished.Set();
                var output = files.PathFor("quality.jpg");

                Assert.Equal(0, wrapper.ExportJpg(output, 40));

                Assert.True(finished.Wait(ExportTimeout));
                AssertIsJpeg(output);
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportJpg_WithPageRangeAndDpi_ExportsTheDocument(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                wrapper.ExportJpgProgress += (s, e) => e.ReturnValue = true;
                wrapper.ExportJpgFinished += (s, e) => finished.Set();
                var output = files.PathFor("range.jpg");

                Assert.Equal(0, wrapper.ExportJpg(output, 1, 1, 30, 50));

                Assert.True(finished.Wait(ExportTimeout));
                AssertIsJpeg(output);
            }
        }

        [Theory]
        [RenderingEngines]
        public void CancelJpgExport_WhenNothingIsRunning_DoesNothing(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                wrapper.CancelJpgExport();

                Assert.False(wrapper.IsJpgBusy);
            }
        }

        [Fact]
        public void PrintToFile_WritesPostScript()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var output = files.PathFor("out.ps");

                Assert.Equal(0, wrapper.PrintToFile(output, 1, 2));

                var header = Encoding.ASCII.GetString(File.ReadAllBytes(output), 0, 4);
                Assert.Equal("%!PS", header);
            }
        }

        private static void AssertIsJpeg(string path)
        {
            Assert.True(File.Exists(path), path + " was not written");
            using (var image = Image.FromFile(path))
            {
                Assert.Equal(System.Drawing.Imaging.ImageFormat.Jpeg.Guid, image.RawFormat.Guid);
                Assert.True(image.Width > 0 && image.Height > 0);
            }
        }
    
        [Theory]
        [RenderingEngines]
        public void ExportJpg_ReplacesThePageNumberPlaceholderInTheFileName(PdfEngineKind engine)
        {
            // The export dialog names its files "name-page%d.jpg".
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                wrapper.ExportJpgProgress += (s, e) => e.ReturnValue = true;
                wrapper.ExportJpgFinished += (s, e) => finished.Set();

                Assert.Equal(0, wrapper.ExportJpg(files.PathFor("o-page%d.jpg"), 1, 2, 30, 50));
                Assert.True(finished.Wait(ExportTimeout));

                Assert.True(File.Exists(files.PathFor("o-page1.jpg")));
                Assert.True(File.Exists(files.PathFor("o-page2.jpg")));
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportJpg_PadsThePageNumberWhenAskedTo(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                wrapper.ExportJpgFinished += (s, e) => finished.Set();

                Assert.Equal(0, wrapper.ExportJpg(files.PathFor("p%03d.jpg"), 2, 2, 30, 50));
                Assert.True(finished.Wait(ExportTimeout));

                Assert.True(File.Exists(files.PathFor("p002.jpg")));
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportJpg_DoesNotStopWhenTheProgressHandlerLeavesTheReturnValueFalse(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                var progress = 0;
                wrapper.ExportJpgProgress += (s, e) => progress++;
                wrapper.ExportJpgFinished += (s, e) => finished.Set();

                Assert.Equal(0, wrapper.ExportJpg(files.PathFor("c%d.jpg"), 1, 2, 30, 50));
                Assert.True(finished.Wait(ExportTimeout));

                Assert.Equal(2, progress);
                Assert.True(File.Exists(files.PathFor("c2.jpg")));
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportText_ToAnUnwritableTarget_ReturnsTwo(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                Assert.Equal(2, wrapper.ExportText(files.PathFor(@"missing\dir\x.txt"), 1, 2, false, false));
            }
        }

        /// <summary>Pins the managed raw-order output (documented difference in Wrapping/Managed/DIFFERENCES.md).</summary>
        [Fact]
        public void ExportText_RawOrder_Managed_PinsTheCurrentOutput()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var output = files.PathFor("raw.txt");

                Assert.Equal(0, wrapper.ExportText(output, 2, 2, true, true));

                var text = File.ReadAllText(output);
                Assert.Contains(TestPdfBuilder.Page2Line1, text);
                Assert.Contains(TestPdfBuilder.Page2Line2, text);
                Assert.DoesNotContain(TestPdfBuilder.Page1Line1, text);
            }
        }
    }
}
