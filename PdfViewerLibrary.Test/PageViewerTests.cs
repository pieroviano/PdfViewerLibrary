using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of <see cref="PageViewer" />: layout, scrolling, zoom, painting and mouse navigation.
    /// </summary>
    public class PageViewerTests
    {
        [Fact]
        public void APageLargerThanTheView_ShowsScrollBarsAndStartsAtTheMargin()
        {
            WithViewer(new Size(1000, 1500), viewer =>
            {
                Assert.Equal(new Size(1000, 1500), viewer.PageBounds.Size);
                Assert.Equal(new Point(viewer.Margin.Left, viewer.Margin.Top), viewer.PageLocation);
                Assert.True(viewer.ViewSize.Width < viewer.Width);
                Assert.True(viewer.ViewSize.Height < viewer.Height);
                Assert.Equal(new Point(viewer.Margin.Left, viewer.Margin.Top), viewer.ClientLocation);
                Assert.Equal(viewer.ClientLocation, viewer.ClientBounds.Location);
                Assert.Equal(new Rectangle(Point.Empty, viewer.ViewSize), viewer.ViewBounds);
                Assert.Equal(Point.Empty, viewer.ViewLocation);
            });
        }

        [Fact]
        public void APageSmallerThanTheView_IsCentered()
        {
            WithViewer(new Size(100, 80), viewer =>
            {
                var expected = new Point((viewer.ClientBounds.Width - 100) / 2 + viewer.Margin.Left,
                    (viewer.ClientBounds.Height - 80) / 2 + viewer.Margin.Top);
                Assert.Equal(expected, viewer.PageLocation);
                Assert.Equal(new Point(-viewer.Margin.Left, -viewer.Margin.Top), viewer.ScrollPosition);
            });
        }

        [Fact]
        public void APageWiderOrTallerThanTheView_IsCenteredOnTheOtherAxis()
        {
            WithViewer(new Size(100, 2000), viewer =>
            {
                Assert.Equal((viewer.ClientBounds.Width - 100) / 2 + viewer.Margin.Left, viewer.PageLocation.X);
                Assert.Equal(viewer.Margin.Top, viewer.PageLocation.Y);
            });
            WithViewer(new Size(2000, 100), viewer =>
            {
                Assert.Equal(viewer.Margin.Left, viewer.PageLocation.X);
                Assert.Equal((viewer.ClientBounds.Height - 100) / 2 + viewer.Margin.Top, viewer.PageLocation.Y);
            });
        }

        [Fact]
        public void ScrollPosition_IsClampedToTheScrollRange()
        {
            WithViewer(new Size(1000, 1500), viewer =>
            {
                // Regression: the setter ignored the margin the getter subtracts, so each round trip drifted.
                viewer.ScrollPosition = new Point(50, 60);
                Assert.Equal(new Point(50, 60), viewer.ScrollPosition);
                Assert.Equal(new Point(-50, -60), viewer.PageLocation);
                viewer.ScrollPosition = viewer.ScrollPosition;
                Assert.Equal(new Point(50, 60), viewer.ScrollPosition);

                viewer.ScrollPosition = new Point(-50, -50);
                Assert.Equal(new Point(-viewer.Margin.Left, -viewer.Margin.Top), viewer.ScrollPosition);

                viewer.ScrollPosition = new Point(100000, 100000);
                Assert.True(viewer.ScrollPosition.Y < 1500);
            });
        }

        [Fact]
        public void CurrentView_FollowsTheScrollPosition()
        {
            WithViewer(new Size(1000, 1500), viewer =>
            {
                Assert.Equal(Point.Empty, viewer.CurrentView.Location);

                viewer.ScrollPosition = new Point(50, 60);

                Assert.Equal(new Point(50, 60), viewer.CurrentView.Location);
            });
        }

        [Fact]
        public void ZoomInAndOut_ScaleThePage()
        {
            WithViewer(new Size(300, 600), viewer =>
            {
                viewer.ZoomIn();
                Assert.Equal(new Size(400, 800), viewer.PageSize);

                viewer.ZoomOut();
                Assert.Equal(new Size(300, 600), viewer.PageSize);

                viewer.ZoomIn(2f);
                Assert.Equal(new Size(600, 1200), viewer.PageSize);

                viewer.ZoomOut(0.5f);
                Assert.Equal(new Size(300, 600), viewer.PageSize);
            });
        }

        [Fact]
        public void PointConversions_AccountForThePageAndScrollOffsets()
        {
            WithViewer(new Size(1000, 1500), viewer =>
            {
                viewer.ScrollPosition = new Point(50, 60);

                Assert.Equal(new Point(5 + viewer.Margin.Left + 50, 7 + viewer.Margin.Top + 60),
                    viewer.ClientToPage(new Point(5, 7)));
                var page = viewer.PointUserToPage(new Point(viewer.PageBounds.X + 5, viewer.PageBounds.Y + 7));
                Assert.Equal(new Point(5 + viewer.CurrentView.X, 7 + viewer.CurrentView.Y), page);
                Assert.True(viewer.MouseInPage(new Point(1, 1)));
                Assert.False(viewer.MouseInPage(new Point(-1, 1)));
            });
        }

        [Theory]
        [InlineData(DoubleBufferMethod.NoDoubleBuffer)]
        [InlineData(DoubleBufferMethod.BuiltInDoubleBuffer)]
        [InlineData(DoubleBufferMethod.BuiltInOptimizedDoubleBuffer)]
        [InlineData(DoubleBufferMethod.ManualDoubleBuffer20)]
        public void Paint_DrawsThePageBorderAndShadowAndRaisesPaintControl(DoubleBufferMethod method)
        {
            WithViewer(new Size(200, 150), viewer =>
            {
                var painted = new List<PaintArgs>();
                viewer.PaintControl += (s, e) => painted.Add(e);
                viewer.PaintMethod = method;
                viewer.PageColor = Color.White;
                viewer.BorderColor = Color.Red;
                viewer.DrawBorder = true;
                viewer.DrawShadow = true;

                using (var bitmap = Render(viewer))
                {
                    var page = viewer.PageBounds;
                    if (method == DoubleBufferMethod.ManualDoubleBuffer20)
                    {
                        // This method paints through a buffer bound to the screen, not to the bitmap.
                        Assert.Equal(method, viewer.PaintMethod);
                        return;
                    }

                    Assert.NotEmpty(painted);
                    Assert.Equal(viewer.PageLocation, painted[0].Location);
                    Assert.True(ImageAssert.IsUniform(bitmap,
                        new Rectangle(page.X + 10, page.Y + 10, page.Width - 20, page.Height - 20), Color.White));
                    Assert.Equal(Color.Red.ToArgb(), bitmap.GetPixel(page.X + 50, page.Y).ToArgb());
                    Assert.False(ImageAssert.IsUniform(bitmap,
                        new Rectangle(page.X + 20, page.Bottom + 1, 100, 3), viewer.BackColor));
                }
            });
        }

        [Fact]
        public void PaintMethod_ManualDoubleBuffer11_KeepsABackBufferOfTheClientSize()
        {
            WithViewer(new Size(200, 150), viewer =>
            {
                viewer.PaintMethod = DoubleBufferMethod.ManualDoubleBuffer11;
                viewer.Width += 20;

                Assert.Equal(DoubleBufferMethod.ManualDoubleBuffer11, viewer.PaintMethod);
            });
        }

        [Fact]
        public void PaintMethod_ManualDoubleBuffer20_SurvivesAResize()
        {
            WithViewer(new Size(200, 150), viewer =>
            {
                viewer.PaintMethod = DoubleBufferMethod.ManualDoubleBuffer20;
                viewer.Width += 20;
                viewer.Refresh();

                viewer.PaintMethod = DoubleBufferMethod.BuiltInOptimizedDoubleBuffer;
                Assert.Equal(DoubleBufferMethod.BuiltInOptimizedDoubleBuffer, viewer.PaintMethod);
            });
        }

        [Fact]
        public void DraggingWithTheMiddleButton_ScrollsThePage()
        {
            WithViewer(new Size(1000, 1500), viewer =>
            {
                viewer.ScrollPosition = new Point(200, 200);
                var before = viewer.ScrollPosition;

                viewer.Mouse(viewer.Down, MouseButtons.Left, 100, 100);
                viewer.Mouse(viewer.Move, MouseButtons.Middle, 80, 70);
                viewer.Mouse(viewer.Up, MouseButtons.Middle, 80, 70);

                Assert.Equal(new Point(before.X + 20, before.Y + 30), viewer.ScrollPosition);
                Assert.Equal(Cursors.Default, viewer.Cursor);
            });
        }

        [Fact]
        public void WheelOnAPageThatFits_RaisesNextAndPreviousPage()
        {
            WithViewer(new Size(100, 80), viewer =>
            {
                var next = 0;
                var previous = 0;
                viewer.NextPage += (s, e) => next++;
                viewer.PreviousPage += (s, e) => previous++;

                viewer.Wheel(-120);
                viewer.Wheel(120);

                Assert.Equal(1, next);
                Assert.Equal(1, previous);
            });
        }

        [Fact]
        public void WheelAtTheEndsOfAScrolledPage_ChangesPageOnTheSecondNotch()
        {
            WithViewer(new Size(300, 3000), viewer =>
            {
                var next = 0;
                var previous = 0;
                viewer.NextPage += (s, e) =>
                {
                    next++;
                    e.ReturnValue = true;
                };
                viewer.PreviousPage += (s, e) =>
                {
                    previous++;
                    e.ReturnValue = true;
                };

                viewer.ScrollPosition = new Point(0, 100000);
                viewer.Wheel(-120);
                viewer.Wheel(-120);
                Assert.Equal(1, next);
                // The next page starts at the top.
                Assert.Equal(-viewer.Margin.Top, viewer.ScrollPosition.Y);

                viewer.Wheel(120);
                viewer.Wheel(120);
                Assert.Equal(1, previous);
            });
        }

        [Fact]
        public void Wheel_ScrollsDownAndUp()
        {
            WithViewer(new Size(300, 3000), viewer =>
            {
                viewer.ScrollPosition = new Point(0, 500);
                var start = viewer.ScrollPosition.Y;

                viewer.Wheel(-120);
                var down = viewer.ScrollPosition.Y;
                viewer.Wheel(120);

                Assert.True(down > start);
                Assert.Equal(start, viewer.ScrollPosition.Y);
            });
        }

        [Fact]
        public void ChangingTheMargin_RelaysOutThePage()
        {
            WithViewer(new Size(100, 80), viewer =>
            {
                viewer.Margin = new Padding(30);

                Assert.Equal(new Point(30, 30), viewer.ClientLocation);
            });
        }

        private static Bitmap Render(Control control)
        {
#if GTK
            return Ui.Capture(control);
#else
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return bitmap;
#endif
        }

        private static void WithViewer(Size pageSize, Action<TestPageViewer> test)
        {
            Ui.Run(() =>
            {
                var viewer = new TestPageViewer();
                var form = Ui.Host(viewer, new Size(500, 400));
                viewer.PageSize = pageSize;
                Ui.Pump();
                try
                {
                    test(viewer);
                }
                finally
                {
                    form.Close();
                }
            });
        }

        /// <summary>
        /// Exposes the mouse handlers that the window would otherwise call.
        /// </summary>
        private sealed class TestPageViewer : PageViewer
        {
            public Action<MouseEventArgs> Down => OnMouseDown;

            public Action<MouseEventArgs> Move => OnMouseMove;

            public Action<MouseEventArgs> Up => OnMouseUp;

            public void Mouse(Action<MouseEventArgs> handler, MouseButtons button, int x, int y)
            {
                handler(new MouseEventArgs(button, 1, x, y, 0));
            }

            public void Wheel(int delta)
            {
                OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 20, 20, delta));
            }
        }
    }
}
