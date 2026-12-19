using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Gtk.Windows.Forms.Automation;
using PdfViewerLibrary.Controls;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// What the page view puts on screen on GTK: a screenshot gate per operating system and the cost of a paint.
    /// </summary>
    public class PageViewerPaintTests
    {
        private readonly ITestOutputHelper _output;

        public PageViewerPaintTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static readonly Size BaselineArea = new Size(654, 584);

        private static void ResizeFormUntil(Control control, Size area)
        {
            var form = control.FindForm();
            var watch = Stopwatch.StartNew();
            while (control.Size != area && watch.Elapsed < TimeSpan.FromSeconds(10))
            {
                form.Size += area - control.Size;
                for (var i = 0; i < 10; i++)
                {
                    Ui.Pump();
                }
            }

            Assert.Equal(area, control.Size);
        }

        private static string Os => RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "linux";

        private static void WithPageView(Action<PdfViewerControl, PageViewer> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer, new Size(1000, 700));
                    viewer.OpenVisible = false;
                    var result = false;
                    viewer.LoadPdf(files.PdfPath, true, ref result);
                    Assert.True(result);
                    Ui.PumpUntil(() => !viewer.PdfDocument.IsBusy);
                    for (var i = 0; i < 15; i++)
                    {
                        Ui.Pump();
                    }

                    try
                    {
                        test(viewer, Ui.Find<PageViewer>(viewer, "pageViewControl1"));
                    }
                    finally
                    {
                        form.Close();
                    }
                }
            });
        }

        [Fact]
        public void TheRenderedPage_MatchesTheBaselineOfThisOperatingSystem()
        {
            WithPageView((viewer, pageView) =>
            {
                // The window the form is given is a few pixels off its client size on some display servers (X11 without a
                // window manager, xvfb), which changes the width of the page view. Size the form until the page view
                // has the area of the baselines, so the capture is the same on every backend.
                ResizeFormUntil(pageView, BaselineArea);
                Ui.PumpUntil(() => !viewer.PdfDocument.IsBusy);
                for (int i = 0; i < 10; i++) Ui.Pump();
                BaselineStore.InProjectDirectory().Verify(pageView, "page-view-" + Os);
            });
        }

        [Fact]
        public void OnPaint_IsFastAtTheFitZoomAndAtAboutFourHundredPercent()
        {
            WithPageView((viewer, pageView) =>
            {
                foreach (var target in new[] { 100.0, 400.0 })
                {
                    var zoom = target;
                    while (Math.Abs(viewer.PdfDocument.Zoom - zoom) > 30 && (viewer.PdfDocument.Zoom < zoom))
                    {
                        viewer.PdfDocument.ZoomIn();
                        Ui.PumpUntil(() => !viewer.PdfDocument.IsBusy);
                    }

                    for (var i = 0; i < 10; i++)
                    {
                        Ui.Pump();
                    }

                    var onPaint = typeof(PageViewer).GetMethod("OnPaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var times = new double[15];
                    using (var bitmap = new Bitmap(pageView.Width, pageView.Height))
                    {
                        using (var graphics = Graphics.FromImage(bitmap))
                        {
                            for (var i = 0; i < times.Length; i++)
                            {
                                var args = new PaintEventArgs(graphics, new Rectangle(Point.Empty, bitmap.Size));
                                var watch = Stopwatch.StartNew();
                                onPaint.Invoke(pageView, new object[] { args });
                                times[i] = watch.Elapsed.TotalMilliseconds;
                            }
                        }

                        // A paint that draws nothing is fast too: the page text must be there (read after the graphics is disposed, which flushes it).
                        var dark = 0;
                        for (var y = 0; y < bitmap.Height; y += 2)
                        {
                            for (var x = 0; x < bitmap.Width; x += 2)
                            {
                                var pixel = bitmap.GetPixel(x, y);
                                if (pixel.A > 200 && pixel.R < 100 && pixel.G < 100 && pixel.B < 100)
                                {
                                    dark++;
                                }
                            }
                        }

                        Assert.True(dark > 0, $"OnPaint drew no dark (text) pixel at zoom {viewer.PdfDocument.Zoom:F0}");
                    }

                    var median = times.OrderBy(t => t).ElementAt(times.Length / 2);
                    var line = $"zoom {viewer.PdfDocument.Zoom:F0}: page {pageView.PageBounds.Size}, view {pageView.Size}, median OnPaint {median:F1} ms (min {times.Min():F1}, max {times.Max():F1})";
                    _output.WriteLine(line);
                    Console.WriteLine(line);
                    Assert.True(median < 60, $"OnPaint takes {median:F1} ms at zoom {viewer.PdfDocument.Zoom:F0}");
                }
            });
        }
    }
}
