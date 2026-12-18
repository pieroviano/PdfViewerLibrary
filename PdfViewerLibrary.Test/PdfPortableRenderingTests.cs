using System;
using System.Drawing;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests of the handle-free <see cref="IPdfPortableRendering" /> API against the HDC and HWND members.
    /// </summary>
    public class PdfPortableRenderingTests
    {
        [Fact]
        public void DrawPage_IsPixelEqualToDrawPageHdc()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var viaHdc = new Bitmap(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height))
            using (var viaGraphics = new Bitmap(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height))
            {
                var portable = wrapper.Portable();
                Assert.True(portable.RenderPage(false, false));
                wrapper.ClientBounds = new Rectangle(0, 0, viaHdc.Width, viaHdc.Height);

                using (var g = Graphics.FromImage(viaHdc))
                {
                    g.Clear(Color.White);
                    var hdc = g.GetHdc();
                    try
                    {
                        Assert.True(wrapper.DrawPageHdc(hdc));
                    }
                    finally
                    {
                        g.ReleaseHdc(hdc);
                    }
                }

                using (var g = Graphics.FromImage(viaGraphics))
                {
                    g.Clear(Color.White);
                    Assert.True(portable.DrawPage(g));
                }

                Assert.True(ImageAssert.CountDarkPixels(viaGraphics, new Rectangle(60, 60, 260, 90)) > 50);
                AssertSamePixels(viaHdc, viaGraphics);
            }
        }

        [Fact]
        public void DrawPage_WithAScrollOffsetAndClientOrigin_IsPixelEqualToDrawPageHdc()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var viaHdc = new Bitmap(300, 300))
            using (var viaGraphics = new Bitmap(300, 300))
            {
                var portable = wrapper.Portable();
                Assert.True(portable.RenderPage(false, false));
                wrapper.CurrentX = 40;
                wrapper.CurrentY = 70;
                wrapper.ClientBounds = new Rectangle(10, 20, 300, 300);

                using (var g = Graphics.FromImage(viaHdc))
                {
                    g.Clear(Color.White);
                    var hdc = g.GetHdc();
                    try
                    {
                        wrapper.DrawPageHdc(hdc);
                    }
                    finally
                    {
                        g.ReleaseHdc(hdc);
                    }
                }

                using (var g = Graphics.FromImage(viaGraphics))
                {
                    g.Clear(Color.White);
                    portable.DrawPage(g);
                }

                AssertSamePixels(viaHdc, viaGraphics);
            }
        }

        [Fact]
        public void DrawPage_BeforeAnyRender_ReturnsFalse()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var bitmap = new Bitmap(10, 10))
            using (var g = Graphics.FromImage(bitmap))
            {
                Assert.False(wrapper.Portable().DrawPage(g));
            }
        }

        [Fact]
        public void DrawPage_WithoutGraphics_Throws()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Throws<ArgumentNullException>(() => wrapper.Portable().DrawPage(null));
            }
        }

        [Fact]
        public void FitToWidthAndHeight_SetTheZoomFromTheClientSize()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var portable = wrapper.Portable();
                var pageWidthPoints = TestPdfBuilder.Page1Width * 72.0 / 72;
                var pageHeightPoints = TestPdfBuilder.Page1Height * 72.0 / 72;

                portable.FitToWidth(new Size(400, 300));
                Assert.Equal(400 * 72.0 / pageWidthPoints, wrapper.Zoom, 6);

                portable.FitToHeight(new Size(400, 300));
                Assert.Equal(300 * 72.0 / pageHeightPoints, wrapper.Zoom, 6);
            }
        }

        [Fact]
        public void FitToWidthAndHeight_MatchTheHandleBasedFit()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var form = new System.Windows.Forms.Form { Width = 400, Height = 300 })
            {
                var portable = wrapper.Portable();

                wrapper.FitToWidth(form.Handle);
                var byHandleWidth = wrapper.Zoom;
                portable.FitToWidth(form.ClientSize);
                Assert.Equal(byHandleWidth, wrapper.Zoom, 9);

                wrapper.FitToHeight(form.Handle);
                var byHandleHeight = wrapper.Zoom;
                portable.FitToHeight(form.ClientSize);
                Assert.Equal(byHandleHeight, wrapper.Zoom, 9);
            }
        }

        [Fact]
        public void FitToWidthAndHeight_IgnoreAnEmptyClientSize()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var zoom = wrapper.Zoom;
                wrapper.Portable().FitToWidth(Size.Empty);
                wrapper.Portable().FitToHeight(new Size(100, 0));
                Assert.Equal(zoom, wrapper.Zoom);
            }
        }

        [Fact]
        public void RenderPage_WithAndWithoutAThread_Succeeds()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var portable = wrapper.Portable();
                var finished = new System.Threading.ManualResetEventSlim();
                wrapper.RenderFinished += (s, e) => finished.Set();

                Assert.True(portable.RenderPage(false, false));
                Assert.True(portable.RenderPage(true, false));
                Assert.True(portable.RenderPage(true, true));
                Assert.True(finished.Wait(TimeSpan.FromSeconds(30)));
                var deadline = DateTime.UtcNow.AddSeconds(30);
                while (wrapper.IsBusy && DateTime.UtcNow < deadline)
                {
                    System.Threading.Thread.Sleep(10);
                }
            }
        }

        [Fact]
        public void Portable_OnAWrapperWithoutThePortableInterface_Throws()
        {
            var other = NSubstitute.Substitute.For<IPdfWrapper>();
            Assert.Throws<InvalidOperationException>(() => other.Portable());
        }

        private static void AssertSamePixels(Bitmap expected, Bitmap actual)
        {
            Assert.Equal(expected.Size, actual.Size);
            for (var y = 0; y < expected.Height; y++)
            {
                for (var x = 0; x < expected.Width; x++)
                {
                    Assert.True(expected.GetPixel(x, y) == actual.GetPixel(x, y), "Pixel differs at " + x + "," + y);
                }
            }
        }
    }
}
