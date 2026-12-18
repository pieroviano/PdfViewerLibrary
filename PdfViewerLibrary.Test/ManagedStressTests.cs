using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Stress tests of the managed adapter: open, render, zoom and close in loops, renders and thumbnails racing
    /// with dispose and reload, and many viewers one after the other. A failure shows as an exception, a hang or
    /// an unhandled exception on a worker thread.
    /// </summary>
    public class ManagedStressTests : IDisposable
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

        /// <summary>Lets the finalizers of what a test left behind run before the next test starts.</summary>
        public void Dispose()
        {
            Thread.Sleep(100);
            ManagedEngineScope.Quiesce();
        }

        /// <summary>Collects the exceptions that reach no handler on any thread while it is alive.</summary>
        private sealed class UnhandledWatch : IDisposable
        {
            private readonly ConcurrentQueue<Exception> _failures = new ConcurrentQueue<Exception>();
            private readonly UnhandledExceptionEventHandler _handler;

            public UnhandledWatch()
            {
                _handler = (s, e) => _failures.Enqueue(e.ExceptionObject as Exception ?? new Exception("unhandled"));
                AppDomain.CurrentDomain.UnhandledException += _handler;
            }

            public void AssertNone()
            {
                Assert.Empty(_failures);
            }

            public void Dispose()
            {
                AppDomain.CurrentDomain.UnhandledException -= _handler;
            }
        }

        /// <summary>Opens, zooms, renders (both ways) and disposes in a loop.</summary>
        [Fact]
        public void OpenRenderZoomClose_InALoop()
        {
            using (var watch = new UnhandledWatch())
            using (var files = new TestFiles())
            {
                for (var i = 0; i < 25; i++)
                {
                    using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
                    using (var finished = new CountdownEvent(1))
                    {
                        wrapper.RenderFinished += (s, e) => finished.Signal();
                        wrapper.Zoom = 60 + (i % 5) * 30;
                        Assert.True(wrapper.RenderPage(IntPtr.Zero));
                        wrapper.ZoomIn();
                        wrapper.NextPage();
                        Assert.True(wrapper.RenderPageThread(IntPtr.Zero, i % 2 == 0));
                        Assert.True(finished.Wait(Timeout));
                        Assert.True(wrapper.PageWidth > 0);
                        Assert.True(SpinWait(() => !wrapper.IsBusy));
                    }
                }

                Thread.Sleep(200);
                watch.AssertNone();
            }
        }

        /// <summary>Threaded renders that are still queued or running when the wrapper is disposed.</summary>
        [Fact]
        public void RenderDuringDispose_DoesNotFailOrHang()
        {
            using (var watch = new UnhandledWatch())
            using (var files = new TestFiles())
            {
                for (var i = 0; i < 30; i++)
                {
                    var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed);
                    wrapper.Zoom = 150;
                    for (var k = 0; k < 4; k++)
                    {
                        wrapper.RenderPageThread(IntPtr.Zero, true);
                        wrapper.RenderPage(IntPtr.Zero, true, true);
                    }

                    if (i % 3 == 0)
                    {
                        Thread.Sleep(i % 7);
                    }

                    wrapper.Dispose();
                    Assert.False(wrapper.RenderPage(IntPtr.Zero));
                    Assert.Equal(0, wrapper.PageCount);
                }

                Thread.Sleep(300);
                watch.AssertNone();
            }
        }

        /// <summary>Requests made while a render waits to start join it, and the busy flag ends clear.</summary>
        [Fact]
        public void ManyRenderRequests_AreCoalescedAndEndNotBusy()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                var finished = 0;
                wrapper.RenderFinished += (s, e) => Interlocked.Increment(ref finished);
                wrapper.Zoom = 200;

                for (var i = 0; i < 200; i++)
                {
                    Assert.True(wrapper.RenderPageThread(IntPtr.Zero, false));
                }

                Assert.True(SpinWait(() => !wrapper.IsBusy));
                Thread.Sleep(100);
                Assert.InRange(finished, 1, 200);
                Assert.True(wrapper.DrawPageHdc(IntPtr.Zero));
            }
        }

        /// <summary>The managed counterpart of the native thumbnails-during-reload regression.</summary>
        [Fact]
        public void ThumbnailsDuringReload_AreSafeAndStopAfterDispose()
        {
            using (var watch = new UnhandledWatch())
            using (var files = new TestFiles())
            {
                var late = 0;
                for (var i = 0; i < 20; i++)
                {
                    var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed);
                    var pages = wrapper.Pages.Values.ToList();
                    var disposed = false;
                    foreach (var page in pages)
                    {
                        page.RenderThumbnailFinished += (s, e) =>
                        {
                            if (Volatile.Read(ref disposed))
                            {
                                Interlocked.Increment(ref late);
                            }
                        };
                        page.LoadThumbnail(400 + i, 520).Dispose();
                    }

                    Assert.True(wrapper.LoadPdf(files.PdfPath));
                    foreach (var page in wrapper.Pages.Values)
                    {
                        page.LoadThumbnail(300, 400).Dispose();
                    }

                    wrapper.Dispose();
                    Volatile.Write(ref disposed, true);
                }

                Thread.Sleep(500);
                Assert.Equal(0, late);
                watch.AssertNone();
            }
        }

        /// <summary>The page owns its cached thumbnail, as the native engine does: repeated loads return the same bitmap.</summary>
        [Theory]
        [RenderingEngines]
        public void Thumbnail_IsCachedAndOwnedByThePage(PdfEngineKind engine)
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, engine))
            using (var finished = new ManualResetEventSlim())
            {
                var page = wrapper.Pages[1];
                page.RenderThumbnailFinished += (s, e) => finished.Set();
                page.LoadThumbnail(100, 130);
                Assert.True(finished.Wait(Timeout));

                var first = page.LoadThumbnail(100, 130);
                Assert.True(ReferenceEquals(first, page.LoadThumbnail(100, 130)));
                Assert.Equal(new Size(100, 130), first.Size);
                Assert.True(ImageAssert.CountDarkPixels(first, new Rectangle(0, 0, 100, 130)) > 0);
            }
        }

        /// <summary>Loading another document while threaded renders and an export run.</summary>
        [Fact]
        public void ReloadWhileRenderingAndExporting_DoesNotFail()
        {
            using (var watch = new UnhandledWatch())
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath, PdfEngineKind.Managed))
            {
                wrapper.ExportJpgProgress += (s, e) => e.ReturnValue = true;
                for (var i = 0; i < 15; i++)
                {
                    wrapper.RenderPageThread(IntPtr.Zero, true);
                    wrapper.ExportJpg(files.PathFor("e%d.jpg"), 1, 2, 72, 50);
                    Assert.True(wrapper.LoadPdf(files.PdfPath));
                    Assert.Equal(2, wrapper.PageCount);
                }

                wrapper.CancelJpgExport();
                Assert.True(SpinWait(() => !wrapper.IsBusy && !wrapper.IsJpgBusy));
                Thread.Sleep(200);
                watch.AssertNone();
            }
        }

        /// <summary>Many viewers one after the other, some closed while their renders are still running.</summary>
        [Fact]
        public void ManyViewers_OneAfterTheOther()
        {
            var previous = PdfWrapperCreator.Engine;
            PdfWrapperCreator.Engine = PdfEngineKind.Managed;
            try
            {
                using (var watch = new UnhandledWatch())
                {
                    Ui.Run(() =>
                    {
                        using (var files = new TestFiles())
                        {
                            for (var i = 0; i < 25; i++)
                            {
                                var viewer = new PdfViewerControl();
                                var form = Ui.Host(viewer);
                                viewer.OpenVisible = false;
                                var result = false;
                                viewer.LoadPdf(files.PdfPath, true, ref result);
                                Assert.True(result);
                                Ui.Pump();
                                Ui.FindItem(viewer.ToolStrip, "toolStripButton1").PerformClick();
                                if (i % 2 == 0)
                                {
                                    Ui.Pump();
                                }

                                // Every other viewer is closed while its render is still running.
                                form.Close();
                                Ui.Pump();
                            }
                        }
                    });

                    Thread.Sleep(300);
                    watch.AssertNone();
                }
            }
            finally
            {
                PdfWrapperCreator.Engine = previous;
                PdfWrapperCreator.ResetEngine();
            }
        }

        private static bool SpinWait(Func<bool> condition)
        {
            var until = DateTime.UtcNow + Timeout;
            while (DateTime.UtcNow < until)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(10);
            }

            return false;
        }
    }
}
