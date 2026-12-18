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

        [Theory]
        [RenderingEngines]
        public void ExportHtml_WithTheDefaultParameters_WritesOnePagePerFileAndAnIndex(PdfEngineKind engine)
        {
            // Regression: creating the parameters recursed until the stack overflowed and killed the process.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var parameters = ExportHtmlParamsHelper.GetInstance(engine);
                parameters.ImageExtension = "png";
                parameters.JpegQuality = 60;
                parameters.ComplexMode = true;

                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("out.html"), 1, 2, parameters));

                Assert.True(File.Exists(files.PathFor("out.html")));
                Assert.Contains("Alpha", File.ReadAllText(files.PathFor("out-1.html")));
                Assert.Contains("gamma", File.ReadAllText(files.PathFor("out-2.html")));
                Assert.Contains("out_ind.html", File.ReadAllText(files.PathFor("out.html")));
                var index = File.ReadAllText(files.PathFor("out_ind.html"));
                Assert.Contains("out-1.html", index);
                Assert.Contains("out-2.html", index);
                AssertIsPng(files.PathFor("out001.png"));
                AssertIsPng(files.PathFor("out002.png"));
            }
        }

        [Theory]
        [RenderingEngines]
        public void ExportHtml_InSimpleMode_WritesTheTextOfAllPagesInOneFile(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var parameters = ExportHtmlParamsHelper.GetInstance(engine);
                parameters.ComplexMode = false;

                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("simple.html"), 1, 2, parameters));

                var text = File.ReadAllText(files.PathFor("simples.html"));
                Assert.Contains("Alpha", text);
                Assert.Contains("gamma", text);
                Assert.Contains("simples.html#2", File.ReadAllText(files.PathFor("simple_ind.html")));
            }
        }

        // Managed only: the native engine keeps NoFrames in process-wide state, so a native run of it would turn every
        // later native export of the test process into a single file.
        [Fact]
        public void ExportHtml_WithoutFrames_WritesASingleFile_OnTheManagedEngine()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var parameters = ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Managed);
                parameters.ComplexMode = true;
                parameters.NoFrames = true;

                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("one.html"), 1, 2, parameters));

                var text = File.ReadAllText(files.PathFor("one.html"));
                Assert.Contains("Alpha", text);
                Assert.Contains("gamma", text);
                Assert.False(File.Exists(files.PathFor("one_ind.html")));
            }
        }

        [Fact]
        public void ExportHtml_ExtractsTheImagesInSimpleMode_OnTheManagedEngine()
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("image.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildWithImage(3));
                using (var wrapper = TestFiles.Open(path, PdfEngineKind.Managed))
                {
                    var parameters = ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Managed);
                    parameters.ComplexMode = false;
                    parameters.ImageExtension = "png";

                    Assert.Equal(0, wrapper.ExportHtml(files.PathFor("img.html"), 1, 1, parameters));

                    // The image is drawn three times and written once.
                    AssertIsPng(files.PathFor("img-1_1.png"));
                    Assert.False(File.Exists(files.PathFor("img-1_2.png")));
                    Assert.Contains("img-1_1.png", File.ReadAllText(files.PathFor("imgs.html")));
                }
            }
        }

        [Fact]
        public void ExportHtml_WithAnUnknownEncoding_Fails_OnTheManagedEngine()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var parameters = ExportHtmlParamsHelper.GetInstance(PdfEngineKind.Managed);
                parameters.EncodeName = "no-such-encoding";

                Assert.Equal(-1, wrapper.ExportHtml(files.PathFor("x.html"), 1, 1, parameters));
            }
        }

        [Theory]
        [RenderingEngines]
        public void ImagesCountAndGetImage_FollowTheDrawingOperations(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("image.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildWithImage(3));
                using (var wrapper = TestFiles.Open(path, engine))
                {
                    var page = wrapper.Pages[1];

                    Assert.Equal(3, page.ImagesCount);
                    using (var image = (Bitmap)page.GetImage(0))
                    {
                        Assert.Equal(2, image.Width);
                        Assert.Equal(2, image.Height);
                        Assert.Equal(Color.FromArgb(255, 0, 0), Color.FromArgb(image.GetPixel(0, 0).ToArgb() | unchecked((int)0xFF000000)));
                    }

                    Assert.NotNull(page.GetImage(2));
                    Assert.Null(page.GetImage(3));
                }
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

        [Theory]
        [RenderingEngines]
        public void PrintToFile_WritesPostScript(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var output = files.PathFor("out.ps");

                Assert.Equal(0, wrapper.PrintToFile(output, 1, 2));

                var text = Encoding.ASCII.GetString(File.ReadAllBytes(output));
                Assert.StartsWith("%!PS", text);
                Assert.Contains("%%Pages: 2", text);
                Assert.Contains("%%EOF", text);
                Assert.Equal(2, text.Split(new[] { "\nshowpage" }, StringSplitOptions.None).Length - 1);
            }
        }

        [Theory]
        [RenderingEngines]
        public void PrintToFile_ForASinglePage_WritesOnlyThatPage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var output = files.PathFor("one.ps");

                Assert.Equal(0, wrapper.PrintToFile(output, 2, 2));

                Assert.Contains("%%Pages: 1", Encoding.ASCII.GetString(File.ReadAllBytes(output)));
            }
        }

        [Theory]
        [RenderingEngines]
        public void PrintToFile_WithAReversedRange_WritesADocumentWithoutPages(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            {
                var output = files.PathFor("empty.ps");

                Assert.Equal(0, wrapper.PrintToFile(output, 2, 1));

                var text = Encoding.ASCII.GetString(File.ReadAllBytes(output));
                Assert.StartsWith("%!PS", text);
                Assert.Contains("%%Pages: 0", text);
            }
        }

        [Fact]
        public void PerfomLinkAction_WithAnUnknownHandle_DoesNothing_OnTheManagedEngine()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                wrapper.CurrentPage = 1;

                Assert.Equal(0, wrapper.PerfomLinkAction(IntPtr.Zero));
                Assert.Equal(0, wrapper.PerfomLinkAction(new IntPtr(12345)));
                Assert.Equal(1, wrapper.CurrentPage);
            }
        }

        [Fact]
        public void PerfomLinkAction_WithAGoToHandle_MovesToThePage_OnTheManagedEngine()
        {
            using (var files = new TestFiles())
            using (var wrapper = (Wrapping.Managed.PdfWrapper)TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                wrapper.CurrentPage = 1;
                var link = wrapper.GetLinks(1).Select(l => l.Action).First(a => a.Kind == LinkActionKind.ActionGoTo);
                var handle = wrapper.GetLinkHandle(((Wrapping.Managed.PageLinkAction)link).Target);

                Assert.Equal(0, wrapper.PerfomLinkAction(handle));

                Assert.Equal(2, wrapper.CurrentPage);
            }
        }

        private static void AssertIsPng(string path)
        {
            Assert.True(File.Exists(path), path + " was not written");
            using (var image = Image.FromFile(path))
            {
                Assert.Equal(System.Drawing.Imaging.ImageFormat.Png.Guid, image.RawFormat.Guid);
                Assert.True(image.Width > 0 && image.Height > 0);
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

                // Raw order: lines in content-stream order, CR LF line ends and a form feed after the page.
                Assert.Equal(TestPdfBuilder.Page2Line1 + "\r\n" + TestPdfBuilder.Page2Line2 + "\r\n\f", File.ReadAllText(output));
            }
        }
    }
}
