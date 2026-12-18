using System;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of paging, zoom, coordinates and rendering through the native wrapper.
    /// </summary>
    public class PdfWrapperNavigationTests
    {
        [Fact]
        public void NextAndPreviousPage_MoveTheCurrentPage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                wrapper.NextPage();
                Assert.Equal(2, wrapper.CurrentPage);

                wrapper.PreviousPage();
                Assert.Equal(1, wrapper.CurrentPage);
            }
        }

        [Fact]
        public void CurrentPage_CanBeSetDirectly()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                wrapper.CurrentPage = 2;

                Assert.Equal(2, wrapper.CurrentPage);
            }
        }

        [Fact]
        public void ZoomInAndOut_ScaleTheZoomByFourThirds()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var initial = wrapper.Zoom;

                wrapper.ZoomIn();
                Assert.Equal(96, wrapper.Zoom, 3);

                wrapper.ZoomOut();
                Assert.Equal(initial, wrapper.Zoom, 3);

                wrapper.ZoomOut();
                Assert.Equal(54, wrapper.Zoom, 3);
            }
        }

        [Fact]
        public void ViewSettings_RoundTrip()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                wrapper.CurrentX = 5;
                wrapper.CurrentY = 7;
                wrapper.ClientBounds = new Rectangle(1, 2, 300, 400);

                Assert.Equal(5, wrapper.CurrentX);
                Assert.Equal(7, wrapper.CurrentY);
                Assert.Equal(new Rectangle(1, 2, 300, 400), wrapper.ClientBounds);
            }
        }

        [Fact]
        public void ZoomAndRenderDpi_AreTheSameSetting()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                wrapper.Zoom = 150;
                Assert.Equal(150, wrapper.RenderDpi);

                wrapper.RenderDpi = 96;
                Assert.Equal(96, wrapper.Zoom);
            }
        }

        [Fact]
        public void PointUserToDev_FlipsTheVerticalAxisAtTheDefaultZoom()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                // The user-to-device transform is set up by rendering the page.
                Assert.True(wrapper.RenderPage(IntPtr.Zero));

                var device = wrapper.PointUserToDev(new PointF(72, 700));

                Assert.Equal(new PointF(72, TestPdfBuilder.Page1Height - 700), device);
            }
        }

        [Fact]
        public void PointDevToUser_IsTheInverseOfPointUserToDev()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.True(wrapper.RenderPage(IntPtr.Zero));
                var user = new PointF(100, 500);

                var roundTrip = wrapper.PointDevToUser(wrapper.PointUserToDev(user));

                Assert.Equal(user.X, roundTrip.X, 3);
                Assert.Equal(user.Y, roundTrip.Y, 3);
            }
        }

#if GTK
        [Fact(Skip = "The HDC and window handle members are Windows only (PlatformNotSupportedException on GTK); IPdfPortableRendering is tested in PortableRenderingGtkTests.")]
#else
        [Fact]
#endif
        public void FitToWidthAndHeight_ShrinkTheZoomToTheWindow()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var form = new Form { Width = 400, Height = 300 })
            {
                wrapper.FitToWidth(form.Handle);
                var widthZoom = wrapper.Zoom;
                wrapper.FitToHeight(form.Handle);
                var heightZoom = wrapper.Zoom;

                // The page is wider than 400px and taller than 300px at 100%, and taller than wide.
                Assert.InRange(widthZoom, 1, 72);
                Assert.InRange(heightZoom, 1, widthZoom);
            }
        }

        [Fact]
        public void RenderPage_Succeeds_WithAndWithoutAWindow()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var form = new Form())
            {
                Assert.True(wrapper.RenderPage(IntPtr.Zero));
                Assert.True(wrapper.RenderPage(form.Handle, true));
                Assert.True(wrapper.RenderPage(form.Handle, true, false));
                Assert.True(wrapper.RenderPageThread(form.Handle, true));

                // The threaded render works on the document in the background: let it finish before disposing.
                WaitUntilIdle(wrapper);
            }
        }

#if GTK
        [Fact(Skip = "The HDC and window handle members are Windows only (PlatformNotSupportedException on GTK); IPdfPortableRendering is tested in PortableRenderingGtkTests.")]
#else
        [Fact]
#endif
        public void DrawPageHdc_PaintsThePageText()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            using (var bitmap = new Bitmap(TestPdfBuilder.Page1Width, TestPdfBuilder.Page1Height))
            {
                Assert.True(wrapper.RenderPage(IntPtr.Zero));
                wrapper.ClientBounds = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.White);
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

                // The first line of text is drawn around y = 92 at the default zoom.
                Assert.True(ImageAssert.CountDarkPixels(bitmap, new Rectangle(60, 60, 260, 90)) > 50);
                Assert.Equal(0, ImageAssert.CountDarkPixels(bitmap, new Rectangle(400, 500, 150, 200)));
            }
        }

        private static void WaitUntilIdle(IPdfWrapper wrapper)
        {
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (wrapper.IsBusy && DateTime.UtcNow < deadline)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(50);
            }

            Assert.False(wrapper.IsBusy);
        }
    }
}
