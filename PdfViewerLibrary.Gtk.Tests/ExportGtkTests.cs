using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The exports and utilities on the GTK build: the files they write are decoded again and compared with what the engine
    /// renders, and the exports are run the way a console application runs them (no UI thread).
    /// </summary>
    public class ExportGtkTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        [Fact]
        public void GetBitmap_MatchesTheEngineDibBitmapPixelForPixel()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var dib = RenderWithTheEngine(File.ReadAllBytes(files.PdfPath), 0, 72);

                using (var bitmap = wrapper.Pages[1].GetBitmap(72))
                {
                    Assert.Equal(new Size(dib.Width, dib.Height), bitmap.Size);
                    AssertPixelsEqual(dib, bitmap, 0);
                    // The text is really there, not only a matching blank page.
                    Assert.True(ImageAssert.CountDarkPixels(bitmap, new Rectangle(60, 60, 260, 90)) > 50);
                }
            }
        }

        [Fact]
        public void GetBitmapWithADpi_IsTheEngineRenderAtThatResolution()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var dib = RenderWithTheEngine(File.ReadAllBytes(files.PdfPath), 1, 144);

                using (var bitmap = wrapper.Pages[2].GetBitmap(144))
                {
                    Assert.Equal(new Size(dib.Width, dib.Height), bitmap.Size);
                    AssertPixelsEqual(dib, bitmap, 0);
                }
            }
        }

        [Fact]
        public void GetImage_ReturnsThePixelsOfTheEmbeddedImage()
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("image.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildWithImage(2));
                using (var wrapper = TestFiles.Open(path))
                using (var image = (Bitmap)wrapper.Pages[1].GetImage(0))
                {
                    Assert.Equal(new Size(2, 2), image.Size);
                    Assert.Equal(PixelFormat.Format24bppRgb, image.PixelFormat);
                    Assert.Equal(Color.FromArgb(255, 0, 0), RgbOf(image.GetPixel(0, 0)));
                    Assert.Equal(Color.FromArgb(0, 255, 0), RgbOf(image.GetPixel(1, 0)));
                    Assert.Equal(Color.FromArgb(0, 0, 255), RgbOf(image.GetPixel(0, 1)));
                    Assert.Equal(Color.FromArgb(255, 255, 255), RgbOf(image.GetPixel(1, 1)));
                }
            }
        }

        [Fact]
        public void PageBitmapSavedAsPng_DecodesToTheSamePixels()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var output = files.PathFor("page.png");
                var dib = RenderWithTheEngine(File.ReadAllBytes(files.PdfPath), 0, 72);

                using (var bitmap = wrapper.Pages[1].GetBitmap(72))
                {
                    bitmap.Save(output, ImageFormat.Png);
                }

                Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, File.ReadAllBytes(output).Take(4));
                using (var decoded = new Bitmap(output))
                {
                    Assert.Equal(ImageFormat.Png.Guid, decoded.RawFormat.Guid);
                    Assert.Equal(new Size(dib.Width, dib.Height), decoded.Size);
                    AssertPixelsEqual(dib, decoded, 0);
                }
            }
        }

        [Fact]
        public void ExportJpg_HonoursTheQuality()
        {
            using (var files = new TestFiles())
            {
                var low = ExportJpegAndWait(files, "low.jpg", 5);
                var high = ExportJpegAndWait(files, "high.jpg", 95);

                var lowSize = new FileInfo(low).Length;
                var highSize = new FileInfo(high).Length;
                Assert.True(lowSize < highSize, "quality 5 gave " + lowSize + " bytes, quality 95 gave " + highSize);

                var dib = RenderWithTheEngine(File.ReadAllBytes(files.PdfPath), 0, 72);
                double lowError;
                double highError;
                using (var lowImage = new Bitmap(low))
                using (var highImage = new Bitmap(high))
                {
                    Assert.Equal(ImageFormat.Jpeg.Guid, lowImage.RawFormat.Guid);
                    Assert.Equal(ImageFormat.Jpeg.Guid, highImage.RawFormat.Guid);
                    Assert.Equal(new Size(dib.Width, dib.Height), highImage.Size);
                    lowError = MeanError(dib, lowImage);
                    highError = MeanError(dib, highImage);
                }

                // A high quality JPEG stays close to the render and is closer than a low quality one.
                Assert.True(highError < 6, "mean error at quality 95: " + highError);
                Assert.True(highError < lowError, highError + " vs " + lowError);
            }
        }

        [Fact]
        public void ExportJpg_WritesOneDecodableFilePerPageWithTheEngineSize()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var finished = new ManualResetEventSlim())
            {
                wrapper.ExportJpgFinished += (s, e) => finished.Set();

                Assert.Equal(0, wrapper.ExportJpg(files.PathFor("p%d.jpg"), 1, 2, 72, 80));

                Assert.True(finished.Wait(Timeout));
                var first = new Size(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height);
                var second = new Size(TestPdfBuilder.Page2Width, TestPdfBuilder.Page2Height);
                using (var one = new Bitmap(files.PathFor("p1.jpg")))
                using (var two = new Bitmap(files.PathFor("p2.jpg")))
                {
                    Assert.Equal(first, one.Size);
                    // Page 2 is rotated.
                    Assert.True(two.Size == second || two.Size == new Size(second.Height, second.Width), two.Size.ToString());
                    Assert.True(ImageAssert.CountDarkPixels(one, new Rectangle(60, 60, 260, 90)) > 50);
                }
            }
        }

        [Fact]
        public void ExportHtml_WithJpegImages_WritesADecodableJpeg()
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("image.pdf");
                File.WriteAllBytes(path, TestPdfBuilder.BuildWithImage(1));
                using (var wrapper = TestFiles.Open(path))
                {
                    var parameters = ExportHtmlParamsHelper.GetInstance();
                    parameters.ComplexMode = false;
                    parameters.ImageExtension = "jpg";
                    parameters.JpegQuality = 90;

                    Assert.Equal(0, wrapper.ExportHtml(files.PathFor("img.html"), 1, 1, parameters));

                    using (var image = new Bitmap(files.PathFor("img-1_1.jpg")))
                    {
                        Assert.Equal(ImageFormat.Jpeg.Guid, image.RawFormat.Guid);
                        Assert.Equal(new Size(2, 2), image.Size);
                    }
                }
            }
        }

        [Fact]
        public void ExportHtml_InComplexMode_WritesThePageBackgroundAsADecodableImage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var parameters = ExportHtmlParamsHelper.GetInstance();
                parameters.ComplexMode = true;
                parameters.ImageExtension = "png";

                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("c.html"), 1, 2, parameters));

                Assert.Contains("Alpha", File.ReadAllText(files.PathFor("c-1.html")));
                foreach (var png in Directory.GetFiles(files.Directory, "*.png"))
                {
                    using (var image = new Bitmap(png))
                    {
                        Assert.Equal(ImageFormat.Png.Guid, image.RawFormat.Guid);
                    }
                }
            }
        }

        [Fact]
        public void PrintToFile_WritesPostScriptWithThePageContent()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var output = files.PathFor("page.ps");

                Assert.Equal(0, wrapper.PrintToFile(output, 1, 1));

                var text = Encoding.ASCII.GetString(File.ReadAllBytes(output));
                Assert.StartsWith("%!PS", text);
                Assert.Contains("%%Pages: 1", text);
                Assert.Contains("%%EOF", text);
                Assert.Contains("showpage", text);
                Assert.True(text.Length > 500);
            }
        }

        [Fact]
        public void ExportText_ThroughTheUtility_AndTheWrapper_ReturnTheSameWords()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var output = files.PathFor("t.txt");
                Assert.Equal(0, wrapper.ExportText(output, 1, 2, false, false));

                var fromUtility = PdfToTextUtility.CreateInstance().RecognizeFile(files.PdfPath);

                var words = File.ReadAllText(output).Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                var utilityWords = fromUtility.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                Assert.Equal(words, utilityWords);
            }
        }

        [Fact]
        public void PdfToTextUtility_DoesNotCreateAForm()
        {
            using (var files = new TestFiles())
            {
                var before = global::System.Windows.Forms.Application.OpenForms.Count;

                var text = PdfToTextUtility.CreateInstance().RecognizeFile(files.PdfPath);

                Assert.Contains(TestPdfBuilder.Page2Line2, text);
                Assert.Equal(before, global::System.Windows.Forms.Application.OpenForms.Count);
            }
        }

        [Fact]
        public void PdfToTextUtility_WithAMissingFile_Throws()
        {
            using (var files = new TestFiles())
            {
                Assert.ThrowsAny<Exception>(() => PdfToTextUtility.CreateInstance().RecognizeFile(files.PathFor("missing.pdf")));
            }
        }

        [Fact]
        public void EveryExport_RunsFromAThreadPoolThread_LikeAConsoleApplication()
        {
            using (var files = new TestFiles())
            {
                var result = Task.Run(() => RunAllExports(files)).Wait(Timeout);

                Assert.True(result, "the exports did not finish");
            }
        }

        [Fact]
        public void EveryExport_RunsFromAPlainBackgroundThread()
        {
            using (var files = new TestFiles())
            {
                Exception error = null;
                var thread = new Thread(() =>
                {
                    try
                    {
                        RunAllExports(files);
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                    }
                });
                thread.Start();

                Assert.True(thread.Join(Timeout));
                Assert.Null(error);
            }
        }

        // What a console application does, from the thread it happens to run on.
        private static void RunAllExports(TestFiles files)
        {
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var finished = new ManualResetEventSlim())
            {
                using (var bitmap = wrapper.Pages[1].GetBitmap(72))
                {
                    Assert.True(ImageAssert.CountDarkPixels(bitmap, new Rectangle(60, 60, 260, 90)) > 50);
                }

                wrapper.ExportJpgFinished += (s, e) => finished.Set();
                Assert.Equal(0, wrapper.ExportJpg(files.PathFor("thread%d.jpg"), 1, 2, 72, 70));
                Assert.True(finished.Wait(Timeout));
                using (var jpeg = new Bitmap(files.PathFor("thread1.jpg")))
                {
                    Assert.Equal(ImageFormat.Jpeg.Guid, jpeg.RawFormat.Guid);
                }

                var parameters = ExportHtmlParamsHelper.GetInstance();
                parameters.ImageExtension = "png";
                parameters.ComplexMode = true;
                Assert.Equal(0, wrapper.ExportHtml(files.PathFor("thread.html"), 1, 2, parameters));
                Assert.Equal(0, wrapper.ExportText(files.PathFor("thread.txt"), 1, 2, false, false));
                Assert.Equal(0, wrapper.PrintToFile(files.PathFor("thread.ps"), 1, 2));
                Assert.Contains(TestPdfBuilder.Page1Line1, File.ReadAllText(files.PathFor("thread.txt")));
            }

            var images = PdfToImageHelper.Instance.ConvertPdfToFiles(files.PdfPath, files.PathFor("thread-images"));
            Assert.Equal(2, images.Length);
            using (var image = new Bitmap(images[0]))
            {
                Assert.True(image.Width > 0);
            }

            Assert.Contains(TestPdfBuilder.Page1Line1, PdfToTextUtility.CreateInstance().RecognizeFile(files.PdfPath));
        }

        private static string ExportJpegAndWait(TestFiles files, string name, int quality)
        {
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var finished = new ManualResetEventSlim())
            {
                wrapper.ExportJpgFinished += (s, e) => finished.Set();
                var output = files.PathFor(name);

                Assert.Equal(0, wrapper.ExportJpg(output, 1, 1, 72, quality));

                Assert.True(finished.Wait(Timeout));
                return output;
            }
        }

        private static DibBitmap RenderWithTheEngine(byte[] pdf, int pageIndex, double dpi)
        {
            var file = PdfFile.Open(pdf);
            return PageRenderer.Render(file, pageIndex, new PageRenderOptions { Dpi = dpi, AntiAlias = true });
        }

        private static Color RgbOf(Color color)
        {
            return Color.FromArgb(color.R, color.G, color.B);
        }

        // Compares a grid of pixels (every one would take minutes through GetPixel).
        private static void AssertPixelsEqual(DibBitmap dib, Bitmap bitmap, int tolerance)
        {
            var buffer = dib.GetBuffer();
            var pitch = (int)dib.Pitch;
            for (var y = 0; y < dib.Height; y += 3)
            {
                for (var x = 0; x < dib.Width; x += 3)
                {
                    var o = y * pitch + x * 4;
                    var actual = bitmap.GetPixel(x, y);
                    Assert.True(
                        Math.Abs(actual.B - buffer[o]) <= tolerance && Math.Abs(actual.G - buffer[o + 1]) <= tolerance
                        && Math.Abs(actual.R - buffer[o + 2]) <= tolerance,
                        "pixel " + x + "," + y + ": " + actual + " vs BGR " + buffer[o] + "," + buffer[o + 1] + "," + buffer[o + 2]);
                }
            }
        }

        private static double MeanError(DibBitmap dib, Bitmap bitmap)
        {
            var buffer = dib.GetBuffer();
            var pitch = (int)dib.Pitch;
            long sum = 0;
            long count = 0;
            for (var y = 0; y < dib.Height; y += 2)
            {
                for (var x = 0; x < dib.Width; x += 2)
                {
                    var o = y * pitch + x * 4;
                    var actual = bitmap.GetPixel(x, y);
                    sum += Math.Abs(actual.B - buffer[o]) + Math.Abs(actual.G - buffer[o + 1]) + Math.Abs(actual.R - buffer[o + 2]);
                    count += 3;
                }
            }

            return (double)sum / count;
        }
    }
}
