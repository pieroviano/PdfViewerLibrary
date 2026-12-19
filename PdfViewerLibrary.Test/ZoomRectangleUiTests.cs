using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The zoom-rectangle mode of the viewer, off-screen: the toolbar button is clicked and the mouse and keyboard
    /// events are raised on the page viewer as the window system would.
    /// </summary>
    public class ZoomRectangleUiTests
    {
        private static readonly BindingFlags NonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void Raise(Control control, string method, EventArgs args)
        {
            typeof(Control).GetMethod(method, NonPublic).Invoke(control, new object[] { args });
        }

        private static void Down(Control control, Point point)
        {
            Raise(control, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
        }

        private static void Drag(Control control, Point point)
        {
            Raise(control, "OnMouseMove", new MouseEventArgs(MouseButtons.Left, 0, point.X, point.Y, 0));
        }

        private static void Up(Control control, Point point)
        {
            Raise(control, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
        }

        private sealed class Session
        {
            public PdfViewerControl Viewer;
            public PageViewer Page;

            public IPdfWrapper Document => Viewer.PdfDocument;

            public ToolStripButton Button => Viewer.ZoomRectangleButton;

            // A rectangle inside the visible part of the page, away from the edges.
            public Rectangle Selection => new Rectangle(Page.ClientBounds.Left + 40, Page.ClientBounds.Top + 40, 200, 120);

            public void Settle()
            {
                Ui.PumpUntil(() => !Document.IsBusy);
                Ui.Pump();
            }

            public void Select(Rectangle area)
            {
                Down(Page, area.Location);
                Drag(Page, new Point(area.Right, area.Bottom));
                Ui.Pump();
                Up(Page, new Point(area.Right, area.Bottom));
                Settle();
            }
        }

        private static void WithDocument(Action<Session> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer);
                    viewer.OpenVisible = false;
                    var result = false;
                    viewer.LoadPdf(files.PdfPath, true, ref result);
                    Assert.True(result);
                    var page = Ui.Find<PageViewer>(viewer, "pageViewControl1");
                    try
                    {
#if GTK
                        Ui.WaitForAllocation(page);
#endif
                        var session = new Session { Viewer = viewer, Page = page };
                        session.Settle();
                        test(session);
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            form.Close();
                        }
                    }
                }
            });
        }

        // What the control shows on screen.
        private static Bitmap Snapshot(Control control)
        {
#if GTK
            return Ui.Capture(control);
#else
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return bitmap;
#endif
        }

        private static int Changed(Bitmap a, Bitmap b, Rectangle area)
        {
            var count = 0;
            for (var y = area.Top; y < area.Bottom; y++)
            {
                for (var x = area.Left; x < area.Right; x++)
                {
                    if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb())
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        [Fact]
        public void ZoomButton_TogglesTheMode_AndTheCrossCursor()
        {
            WithDocument(s =>
            {
                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.False(s.Button.Checked);
                Assert.Equal(PageViewerCursorStatus.Move, s.Page.CursorStatus);

                s.Button.PerformClick();
                Assert.True(s.Button.Checked);
                Assert.True(s.Viewer.ZoomRectangleMode);
                Assert.Equal(PageViewerCursorStatus.Zoom, s.Page.CursorStatus);
                Assert.Equal(Cursors.Cross, s.Page.Cursor);

                s.Button.PerformClick();
                Assert.False(s.Button.Checked);
                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.Equal(PageViewerCursorStatus.Move, s.Page.CursorStatus);
                Assert.NotEqual(Cursors.Cross, s.Page.Cursor);

                // The property drives the button too.
                s.Viewer.ZoomRectangleMode = true;
                Assert.True(s.Button.Checked);
                s.Viewer.ZoomRectangleMode = false;
                Assert.False(s.Button.Checked);
            });
        }

        [Fact]
        public void ZoomButton_WithoutADocument_DoesNotStayChecked()
        {
            Ui.Run(() =>
            {
                var viewer = new PdfViewerControl();
                var form = Ui.Host(viewer);
                try
                {
                    viewer.OpenVisible = false;
                    viewer.ZoomRectangleButton.PerformClick();
                    Assert.False(viewer.ZoomRectangleMode);
                    Assert.False(viewer.ZoomRectangleButton.Checked);
                }
                finally
                {
                    form.Close();
                }
            });
        }

        [Fact]
        public void DraggingARectangle_ZoomsSoThatItFillsTheView_AndReturnsToMoveMode()
        {
            WithDocument(s =>
            {
                var area = s.Selection;
                var before = s.Document.Zoom;
                var availableWidth = s.Page.Width - s.Page.Margin.Size.Width - s.Page.ScrollBarSize.Width;
                var availableHeight = s.Page.Height - s.Page.Margin.Size.Height - s.Page.ScrollBarSize.Height;
                var expected = before * Math.Min(availableWidth / (double)area.Width, availableHeight / (double)area.Height);
                var topLeft = FormHitTester.ClientToDevice(s.Page, area.Location);

                s.Button.PerformClick();
                s.Select(area);

                Assert.Equal(expected, s.Document.Zoom, 1);
                Assert.True(s.Document.Zoom > before * 1.5, "the page was not enlarged");
                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.False(s.Button.Checked);
                Assert.Equal(PageViewerCursorStatus.Move, s.Page.CursorStatus);

                // The selected region is in the view, and is as large as the view allows.
                var ratio = (float)(s.Document.Zoom / before);
                var region = FormHitTester.DeviceToClient(s.Page,
                    new RectangleF(topLeft.X * ratio, topLeft.Y * ratio, area.Width * ratio, area.Height * ratio));
                var view = RectangleF.Inflate(s.Page.ClientBounds, 3, 3);
                Assert.True(view.Contains(region), "the selected region is not in the view: " + region + " in " + s.Page.ClientBounds);
                Assert.True(region.Width >= 0.9f * availableWidth || region.Height >= 0.9f * availableHeight,
                    "the region does not fill the view: " + region);
            });
        }

        [Fact]
        public void DraggingTowardsTheTopLeft_SelectsTheSameRectangle()
        {
            WithDocument(s =>
            {
                var area = s.Selection;
                var before = s.Document.Zoom;

                s.Button.PerformClick();
                Down(s.Page, new Point(area.Right, area.Bottom));
                Drag(s.Page, area.Location);
                Up(s.Page, area.Location);
                s.Settle();

                Assert.True(s.Document.Zoom > before * 1.5);
                Assert.False(s.Viewer.ZoomRectangleMode);
            });
        }

        [Fact]
        public void AClickWithoutADrag_DoesNothing_AndKeepsTheMode()
        {
            WithDocument(s =>
            {
                var before = s.Document.Zoom;
                var start = s.Selection.Location;

                s.Button.PerformClick();
                Down(s.Page, start);
                Up(s.Page, new Point(start.X + 2, start.Y + 2));
                s.Settle();

                Assert.Equal(before, s.Document.Zoom);
                Assert.True(s.Viewer.ZoomRectangleMode);
                Assert.True(s.Button.Checked);
            });
        }

        [Fact]
        public void DraggingInMoveMode_DoesNotZoom()
        {
            WithDocument(s =>
            {
                var before = s.Document.Zoom;

                s.Select(s.Selection);

                Assert.Equal(before, s.Document.Zoom);
                Assert.False(s.Viewer.ZoomRectangleMode);
            });
        }

        [Fact]
        public void TheFrame_IsShownWhileDragging_AndEscapeCancelsTheSelection()
        {
            WithDocument(s =>
            {
                var area = s.Selection;
                var before = s.Document.Zoom;
                var edge = new Rectangle(area.Left + 20, area.Top - 1, area.Width - 40, 4);
                s.Button.PerformClick();
                using (var idle = Snapshot(s.Page))
                {
                    Down(s.Page, area.Location);
                    Drag(s.Page, new Point(area.Right, area.Bottom));
                    Ui.Pump();
                    using (var dragging = Snapshot(s.Page))
                    {
                        Assert.True(Changed(idle, dragging, edge) > 40, "the frame is not drawn over the page");
                    }

                    Raise(s.Page, "OnKeyDown", new KeyEventArgs(Keys.Escape));
                    Ui.Pump();

                    Assert.False(s.Viewer.ZoomRectangleMode);
                    Assert.False(s.Button.Checked);
                    using (var cancelled = Snapshot(s.Page))
                    {
                        Assert.Equal(0, Changed(idle, cancelled, edge));
                    }

                    // Releasing the button after Esc is not a selection.
                    Up(s.Page, new Point(area.Right, area.Bottom));
                    s.Settle();
                    Assert.Equal(before, s.Document.Zoom);
                }
            });
        }

        [Fact]
        public void Escape_WithoutTheMode_DoesNothing()
        {
            WithDocument(s =>
            {
                var before = s.Document.Zoom;

                Raise(s.Page, "OnKeyDown", new KeyEventArgs(Keys.Escape));

                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.Equal(before, s.Document.Zoom);
            });
        }

        // Zooms out until the page is narrower than the view, so it is drawn centred, away from the origin.
        private static void ZoomOutUntilCentred(Session s)
        {
            var zoomOut = typeof(PdfViewerControl).GetMethod("tsbZoomOut_Click", NonPublic);
            for (var i = 0; i < 8 && s.Page.PageBounds.X <= 40; i++)
            {
                zoomOut.Invoke(s.Viewer, new object[] { null, EventArgs.Empty });
                s.Settle();
            }

            Assert.True(s.Page.PageBounds.X > 0, "the page is not narrower than the view: " + s.Page.PageBounds);
        }

        [Fact]
        public void SelectingOnTheRightOfAPageNarrowerThanTheView_ZoomsToTheWholeRectangle()
        {
            WithDocument(s =>
            {
                ZoomOutUntilCentred(s);
                var bounds = s.Page.PageBounds;
                var area = new Rectangle(bounds.Right - 70, bounds.Top + 20, 60, 60);
                var before = s.Document.Zoom;
                var availableWidth = s.Page.Width - s.Page.Margin.Size.Width - s.Page.ScrollBarSize.Width;
                var availableHeight = s.Page.Height - s.Page.Margin.Size.Height - s.Page.ScrollBarSize.Height;
                var expected = before * Math.Min(availableWidth / (double)area.Width, availableHeight / (double)area.Height);

                s.Button.PerformClick();
                s.Select(area);

                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.Equal(Math.Min(expected, Math.Max(600, before)), s.Document.Zoom, 1);
            });
        }

        [Fact]
        public void Escape_ThroughTheKeyMessagePath_LeavesTheMode_WhateverHasTheFocus()
        {
            WithDocument(s =>
            {
                s.Button.PerformClick();
                Assert.True(s.Viewer.ZoomRectangleMode);

                var key = new Message { Msg = 0x100, WParam = (IntPtr)(int)Keys.Escape };
                typeof(PdfViewerControl).GetMethod("ProcessCmdKey", NonPublic)
                    .Invoke(s.Viewer, new object[] { key, Keys.Escape });

                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.False(s.Button.Checked);
            });
        }

        [Fact]
        public void LoadingAnotherDocument_LeavesTheMode()
        {
            WithDocument(s =>
            {
                s.Button.PerformClick();
                Assert.True(s.Viewer.ZoomRectangleMode);

                using (var files = new TestFiles())
                {
                    var result = false;
                    s.Viewer.LoadPdf(files.PdfPath, true, ref result);
                    Assert.True(result);
                }

                Assert.False(s.Viewer.ZoomRectangleMode);
                Assert.False(s.Button.Checked);
            });
        }
    }
}
