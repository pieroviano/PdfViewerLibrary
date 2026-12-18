using System;
using System.Drawing;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// <see cref="IPdfPortableRendering" /> on the GTK build, where the HDC and window handle members are not available.
    /// The portable tests of <c>PdfPortableRenderingTests</c> compare with those members and run on Windows only.
    /// </summary>
    public class PortableRenderingGtkTests
    {
        [Fact]
        public void DrawPage_PaintsThePageText()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var target = new Bitmap(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height))
            {
                var portable = wrapper.Portable();
                Assert.True(portable.RenderPage(false, false));
                wrapper.ClientBounds = new Rectangle(0, 0, target.Width, target.Height);

                using (var g = Graphics.FromImage(target))
                {
                    g.Clear(Color.Gray);
                    Assert.True(portable.DrawPage(g));
                }

                Assert.True(ImageAssert.CountDarkPixels(target, new Rectangle(60, 60, 260, 90)) > 50);
                Assert.True(ImageAssert.IsUniform(target, new Rectangle(0, 0, 10, target.Height), Color.White));
            }
        }

        [Fact]
        public void DrawPage_WithAScrollOffsetAndClientOrigin_PaintsTheVisibleSliceOfThePage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var whole = new Bitmap(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height))
            using (var sliced = new Bitmap(300, 300))
            {
                var portable = wrapper.Portable();
                Assert.True(portable.RenderPage(false, false));

                wrapper.ClientBounds = new Rectangle(0, 0, whole.Width, whole.Height);
                using (var g = Graphics.FromImage(whole))
                {
                    g.Clear(Color.Gray);
                    portable.DrawPage(g);
                }

                // The page offset (40, 70) lands at the client origin (10, 20), and nothing is painted outside the bitmap.
                wrapper.CurrentX = 40;
                wrapper.CurrentY = 70;
                wrapper.ClientBounds = new Rectangle(10, 20, 300, 300);
                using (var g = Graphics.FromImage(sliced))
                {
                    g.Clear(Color.Gray);
                    Assert.True(portable.DrawPage(g));
                }

                Assert.True(ImageAssert.IsUniform(sliced, new Rectangle(0, 0, 10, 300), Color.Gray));
                Assert.True(ImageAssert.IsUniform(sliced, new Rectangle(0, 0, 300, 20), Color.Gray));
                for (var y = 20; y < 300; y += 7)
                {
                    for (var x = 10; x < 300; x += 7)
                    {
                        Assert.True(sliced.GetPixel(x, y) == whole.GetPixel(x - 10 + 40, y - 20 + 70), "Pixel differs at " + x + "," + y);
                    }
                }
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

                portable.FitToWidth(new Size(400, 300));
                Assert.Equal(400 * 72.0 / TestPdfBuilder.Page1Width, wrapper.Zoom, 6);

                portable.FitToHeight(new Size(400, 300));
                Assert.Equal(300 * 72.0 / TestPdfBuilder.Page1Height, wrapper.Zoom, 6);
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
        public void TheHandleMembers_ThrowPlatformNotSupported()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Throws<PlatformNotSupportedException>(() => wrapper.FitToWidth(new IntPtr(1)));
                Assert.Throws<PlatformNotSupportedException>(() => wrapper.FitToHeight(new IntPtr(1)));
                Assert.Throws<PlatformNotSupportedException>(() => wrapper.DrawPageHdc(new IntPtr(1)));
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
    }
}
