using System;
using System.Reflection;
using System.Windows.Forms;
using NSubstitute;
using PdfViewerLibrary.Controls;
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
        public void PageViewer_DrawsTheRubberLineThroughThePlatformServices()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var pageViewer = new PageViewer();
                    var form = Ui.Host(pageViewer);
                    try
                    {
                        var method = typeof(PageViewer).GetMethod("DrawRubberFrame", BindingFlags.Instance | BindingFlags.NonPublic);
                        Assert.NotNull(method);

                        method.Invoke(pageViewer, null);

                        substitute.Received(1).DrawRubberLine(pageViewer, System.Drawing.Color.Gray,
                            Arg.Any<System.Drawing.Point>(), Arg.Any<System.Drawing.Point>());
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
        }

        [Fact]
        public void PageViewer_PaintsTheOverlayAndEndsTheRubberLineThroughThePlatformServices()
        {
            WithServices(substitute =>
            {
                Ui.Run(() =>
                {
                    var pageViewer = new PageViewer();
                    var form = Ui.Host(pageViewer);
                    try
                    {
                        pageViewer.Invalidate();
                        pageViewer.Update();
                        substitute.Received().PaintOverlay(pageViewer, Arg.Any<System.Drawing.Graphics>());

                        var captured = typeof(PageViewer).GetField("_bMouseCaptured", BindingFlags.Instance | BindingFlags.NonPublic);
                        Assert.NotNull(captured);
                        captured.SetValue(pageViewer, true);
                        var onMouseUp = typeof(PageViewer).GetMethod("OnMouseUp", BindingFlags.Instance | BindingFlags.NonPublic);
                        onMouseUp.Invoke(pageViewer, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 0, 0, 0) });

                        substitute.Received(1).EndRubberLine(pageViewer);
                    }
                    finally
                    {
                        form.Close();
                    }
                });
            });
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
