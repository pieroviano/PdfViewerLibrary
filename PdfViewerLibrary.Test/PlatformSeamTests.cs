using System;
using System.Reflection;
using System.Windows.Forms;
using NSubstitute;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Platform;
using PdfViewerLibrary.Platform.Windows;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests of the platform seam: the default services and the controls calling them.
    /// </summary>
    public class PlatformSeamTests
    {
        [Fact]
        public void Current_DefaultsToTheWindowsServices_AndCanBeReplacedAndRestored()
        {
            var original = PlatformServices.Current;
            try
            {
                Assert.IsType<WindowsPlatformServices>(original);

                var substitute = Substitute.For<IPlatformServices>();
                PlatformServices.Current = substitute;
                Assert.Same(substitute, PlatformServices.Current);

                PlatformServices.Current = null;
                Assert.IsType<WindowsPlatformServices>(PlatformServices.Current);
            }
            finally
            {
                PlatformServices.Current = original;
            }
        }

        [Fact]
        public void WindowsServices_KeepTheHookModuleSettings()
        {
            var services = new WindowsPlatformServices();
            var hinstance = services.Hinstance;
            var entry = services.EntryAssembly;
            try
            {
                services.Hinstance = new IntPtr(1234);
                services.EntryAssembly = typeof(PlatformSeamTests).Assembly;

                Assert.Equal(new IntPtr(1234), services.Hinstance);
                Assert.Same(typeof(PlatformSeamTests).Assembly, services.EntryAssembly);
            }
            finally
            {
                services.Hinstance = hinstance;
                services.EntryAssembly = entry;
            }
        }

        [Fact]
        public void PdfViewerControl_HinstanceAndEntryAssembly_GoThroughThePlatformServices()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer);
                    try
                    {
                        viewer.OpenVisible = false;
                        viewer.Hinstance = new IntPtr(77);
                        viewer.EntryAssembly = typeof(PlatformSeamTests).Assembly;

                        Assert.Equal(new IntPtr(77), substitute.Hinstance);
                        Assert.Same(typeof(PlatformSeamTests).Assembly, substitute.EntryAssembly);
                        Assert.Equal(new IntPtr(77), viewer.Hinstance);
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
        }

        [Fact]
        public void PdfViewerControl_SubscribesTheMouseEventsAfterLoadingAndUnsubscribesOnClose()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    using (var files = new TestFiles())
                    {
                        var viewer = new PdfViewerControl();
                        var form = Ui.Host(viewer);
                        var result = false;

                        MouseEventHandler down = null, up = null, move = null;
                        substitute
                            .When(x => x.SubscribeMouseEvents(Arg.Any<Control>(), Arg.Any<MouseEventHandler>(),
                                Arg.Any<MouseEventHandler>(), Arg.Any<MouseEventHandler>()))
                            .Do(c =>
                            {
                                down = c.ArgAt<MouseEventHandler>(1);
                                up = c.ArgAt<MouseEventHandler>(2);
                                move = c.ArgAt<MouseEventHandler>(3);
                            });

                        viewer.LoadPdf(files.PdfPath, true, ref result);

                        Assert.True(result);
                        Assert.NotNull(down);
                        substitute.Received().SubscribeMouseEvents(viewer, down, up, move);

                        Ui.Pump();
                        form.Close();

                        substitute.Received().UnsubscribeMouseEvents(viewer, down, up, move);
                    }
                });
            });
        }

        [Fact]
        public void PageViewer_DraggingInZoomMode_ShowsTheFrameThroughThePlatformServices()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var pageViewer = new PageViewer { Size = new System.Drawing.Size(300, 300) };
                    var form = Ui.Host(pageViewer);
                    try
                    {
                        pageViewer.PageSize = new System.Drawing.Size(250, 250);
                        pageViewer.CursorStatus = PageViewerCursorStatus.Zoom;
                        substitute.ClearReceivedCalls();
                        var start = new System.Drawing.Point(40, 50);
                        var end = new System.Drawing.Point(120, 140);

                        Raise(pageViewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, start.X, start.Y, 0));
                        Raise(pageViewer, "OnMouseMove", new MouseEventArgs(MouseButtons.Left, 0, end.X, end.Y, 0));

                        substitute.Received(1).DrawRubberLine(pageViewer, System.Drawing.Color.Gray, start, end);
                        substitute.DidNotReceive().EndRubberLine(pageViewer);
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
        }

        [Fact]
        public void PageViewer_ReleasingInZoomMode_EndsTheFrameAndReportsTheRectangle()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var pageViewer = new PageViewer { Size = new System.Drawing.Size(300, 300) };
                    var form = Ui.Host(pageViewer);
                    try
                    {
                        pageViewer.PageSize = new System.Drawing.Size(250, 250);
                        pageViewer.CursorStatus = PageViewerCursorStatus.Zoom;
                        substitute.ClearReceivedCalls();
                        pageViewer.Invalidate();
                        pageViewer.Update();
                        substitute.Received().PaintOverlay(pageViewer, Arg.Any<System.Drawing.Graphics>());

                        System.Drawing.Rectangle? selected = null;
                        pageViewer.ZoomRectangleSelected += (s, e) => selected = e.Area;
                        Raise(pageViewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 120, 140, 0));
                        Raise(pageViewer, "OnMouseMove", new MouseEventArgs(MouseButtons.Left, 0, 40, 50, 0));
                        Raise(pageViewer, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 40, 50, 0));

                        substitute.Received(1).EndRubberLine(pageViewer);
                        Assert.Equal(System.Drawing.Rectangle.FromLTRB(40, 50, 120, 140), selected);

                        // The selection is over: a second release reports nothing.
                        selected = null;
                        Raise(pageViewer, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 40, 50, 0));
                        Assert.Null(selected);
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
        }

        [Fact]
        public void PageViewer_ChangingTheModeDuringADrag_CancelsTheFrame()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var pageViewer = new PageViewer { Size = new System.Drawing.Size(300, 300) };
                    var form = Ui.Host(pageViewer);
                    try
                    {
                        pageViewer.PageSize = new System.Drawing.Size(250, 250);
                        pageViewer.CursorStatus = PageViewerCursorStatus.Zoom;
                        substitute.ClearReceivedCalls();
                        var selections = 0;
                        pageViewer.ZoomRectangleSelected += (s, e) => selections++;
                        Raise(pageViewer, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 120, 140, 0));
                        substitute.ClearReceivedCalls();

                        pageViewer.CursorStatus = PageViewerCursorStatus.Move;
                        Raise(pageViewer, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 40, 50, 0));

                        substitute.Received(1).EndRubberLine(pageViewer);
                        Assert.Equal(0, selections);
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
        }

        [Fact]
        public void WindowsServices_RubberFrame_IsPaintedAsAnOverlay_UntilItEnds()
        {
            var services = new WindowsPlatformServices();
            using (var control = new Panel { Size = new System.Drawing.Size(80, 60) })
            using (var bitmap = new System.Drawing.Bitmap(80, 60))
            {
                services.DrawRubberLine(control, System.Drawing.Color.Red, new System.Drawing.Point(60, 40), new System.Drawing.Point(10, 10));
                using (var g = System.Drawing.Graphics.FromImage(bitmap))
                {
                    g.Clear(System.Drawing.Color.White);
                    services.PaintOverlay(control, g);
                }

                var red = System.Drawing.Color.FromArgb(255, 255, 0, 0);
                Assert.Equal(red, bitmap.GetPixel(30, 10));
                Assert.Equal(red, bitmap.GetPixel(30, 40));
                Assert.Equal(red, bitmap.GetPixel(10, 25));
                Assert.Equal(red, bitmap.GetPixel(60, 25));
                Assert.Equal(System.Drawing.Color.FromArgb(255, 255, 255, 255), bitmap.GetPixel(35, 25));

                services.EndRubberLine(control);
                using (var g = System.Drawing.Graphics.FromImage(bitmap))
                {
                    g.Clear(System.Drawing.Color.White);
                    services.PaintOverlay(control, g);
                }

                Assert.Equal(System.Drawing.Color.FromArgb(255, 255, 255, 255), bitmap.GetPixel(30, 10));
            }
        }

        private static void Raise(Control control, string method, MouseEventArgs args)
        {
            typeof(Control).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(control, new object[] { args });
        }


        [Fact]
        public void WindowsServices_SupportWindowHandles()
        {
            Assert.True(new WindowsPlatformServices().SupportsWindowHandles);
        }

        [Fact]
        public void WrapperHandleMembers_ThrowPlatformNotSupported_WhenTheServicesDoNotSupportHandles()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                WithServices(services =>
                {
                    services.SupportsWindowHandles.Returns(false);

                    Assert.Throws<PlatformNotSupportedException>(() => wrapper.FitToWidth(new IntPtr(1)));
                    Assert.Throws<PlatformNotSupportedException>(() => wrapper.FitToHeight(new IntPtr(1)));
                    Assert.Throws<PlatformNotSupportedException>(() => wrapper.DrawPageHdc(new IntPtr(1)));
                });
            }
        }

        [Fact]
        public void WindowsServices_MaskPasswordsAndAcceptReturn()
        {
            var services = new WindowsPlatformServices();
            using (var box = new TextBox { Multiline = true })
            {
                Assert.False(box.UseSystemPasswordChar);
                Assert.False(box.AcceptsReturn);

                services.MaskPassword(box);
                services.AcceptReturnInMultiline(box);

                Assert.True(box.UseSystemPasswordChar);
                Assert.True(box.AcceptsReturn);
            }
        }

        [Fact]
        public void WindowsServices_SubscribeSelectionCommitted_AndIsDroppedDown()
        {
            var services = new WindowsPlatformServices();
            using (var combo = new ComboBox())
            {
                Assert.Equal(combo.DroppedDown, services.IsDroppedDown(combo));
                Assert.False(services.IsDroppedDown(combo));

                var calls = 0;
                services.SubscribeSelectionCommitted(combo, (s, e) => calls++);
                var raise = typeof(ComboBox).GetMethod("OnSelectionChangeCommitted", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(raise);
                raise.Invoke(combo, new object[] { EventArgs.Empty });

                Assert.Equal(1, calls);
            }
        }

        [Fact]
        public void WindowsServices_ResizeSourceIsTheViewer_AndFormsCanBeShownOnWorkerThreads()
        {
            var services = new WindowsPlatformServices();
            using (var viewer = new Panel())
            using (var page = new Panel())
            {
                Assert.Same(viewer, services.GetResizeSource(viewer, page));
            }

            Assert.True(services.CanShowFormsOnWorkerThreads);
        }

        [Fact]
        public void WindowsServices_DrawImageSection_PaintsTheFullSection()
        {
            var services = new WindowsPlatformServices();
            using (var image = new System.Drawing.Bitmap(10, 10))
            using (var target = new System.Drawing.Bitmap(20, 20))
            using (var graphics = System.Drawing.Graphics.FromImage(target))
            {
                using (var g = System.Drawing.Graphics.FromImage(image))
                {
                    g.Clear(System.Drawing.Color.Red);
                }

                graphics.Clear(System.Drawing.Color.White);
                services.DrawImageSection(graphics, image, new System.Drawing.Rectangle(5, 5, 10, 10), new System.Drawing.Rectangle(0, 0, 10, 10));

                Assert.Equal(System.Drawing.Color.Red.ToArgb(), target.GetPixel(5, 5).ToArgb());
                Assert.Equal(System.Drawing.Color.Red.ToArgb(), target.GetPixel(14, 14).ToArgb());
                Assert.Equal(System.Drawing.Color.White.ToArgb(), target.GetPixel(4, 4).ToArgb());
                Assert.Equal(System.Drawing.Color.White.ToArgb(), target.GetPixel(15, 15).ToArgb());
            }
        }

        [Fact]
        public void PdfViewerControl_ResizeSource_GoesThroughThePlatformServices()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer);
                    try
                    {
                        var property = typeof(PdfViewerControl).GetProperty("ResizeSource", BindingFlags.Instance | BindingFlags.NonPublic);
                        Assert.NotNull(property);
                        // The substitute returns null: the viewer falls back to itself.
                        Assert.Same(viewer, property.GetValue(viewer));
                        substitute.Received(1).GetResizeSource(viewer, Arg.Any<Control>());

                        // A non-null source is used as returned.
                        var other = new Panel();
                        substitute.GetResizeSource(Arg.Any<Control>(), Arg.Any<Control>()).Returns(other);
                        var viewer2 = new PdfViewerControl();
                        var form2 = Ui.Host(viewer2);
                        try
                        {
                            Assert.Same(other, property.GetValue(viewer2));
                        }
                        finally
                        {
                            form2.Close();
                            other.Dispose();
                        }
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
        }

        [Fact]
        public void PdfToTextUtility_WithoutFormsOnWorkerThreads_ExtractsTheTextDirectly()
        {
            using (var files = new TestFiles())
            {
                WithServices(substitute =>
                {
                    substitute.CanShowFormsOnWorkerThreads.Returns(false);

                    var text = PdfToTextUtility.CreateInstance().RecognizeFile(files.PdfPath);

                    Assert.Contains(TestPdfBuilder.Page1Line1, text);
                    Assert.Contains(TestPdfBuilder.Page2Line2, text);
                    var unused = substitute.Received().CanShowFormsOnWorkerThreads;
                });
            }
        }

        private static void WithServices(Action<IPlatformServices> test)
        {
            var original = PlatformServices.Current;
            var substitute = Substitute.For<IPlatformServices>();
            PlatformServices.Current = substitute;
            try
            {
                test(substitute);
            }
            finally
            {
                PlatformServices.Current = original;
            }
        }
    }
}
