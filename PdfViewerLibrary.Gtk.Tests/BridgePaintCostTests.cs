using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Platform;
using PdfViewerLibrary.Platform.Gtk;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The cost of painting a rendered page (A4 at 200%, 1587x2245) into an 800x1000 viewport through the layer's
    /// <see cref="Graphics" />. A measurement, not a gate: the bound is generous and only catches a pathological regression.
    /// </summary>
    public class BridgePaintCostTests
    {
        private const int PageWidth = 1587;
        private const int PageHeight = 2245;
        private const int ViewWidth = 800;
        private const int ViewHeight = 1000;
        private const int Repeats = 15;

        private readonly ITestOutputHelper _output;

        public BridgePaintCostTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void PaintingTheRenderedPageThroughTheGraphics_IsMeasuredAtOneToOneAndScaled()
        {
            using (var page = CreatePage())
            using (var target = new Bitmap(ViewWidth, ViewHeight))
            {
                var services = new GtkPlatformServices();
                var oneToOne = new Rectangle(0, 0, ViewWidth, ViewHeight);
                var source = new Rectangle(300, 400, ViewWidth, ViewHeight);
                var fit = new Rectangle(0, 0, ViewWidth, (int)(ViewWidth * (double)PageHeight / PageWidth));
                var all = new Rectangle(0, 0, PageWidth, PageHeight);

                // The first paint after a render pays for the layer's encoding of the page; later ones do not.
                double first;
                using (var g = Graphics.FromImage(target))
                {
                    first = Time(() => services.DrawImageSection(g, page, oneToOne, source));
                }

                var inLoop1 = Measure(target, g => services.DrawImageSection(g, page, oneToOne, source));
                var inLoopScaled = Measure(target, g => g.DrawImage(page, fit, all, GraphicsUnit.Pixel));

                var line = $"{Environment.OSVersion.Platform}: page {PageWidth}x{PageHeight} into {ViewWidth}x{ViewHeight}: first paint {first:F1} ms; "
                    + $"1:1 DrawImageSection median {inLoop1.Median:F1} ms (min {inLoop1.Min:F1}, max {inLoop1.Max:F1}); "
                    + $"scaled to fit width median {inLoopScaled.Median:F1} ms (min {inLoopScaled.Min:F1}, max {inLoopScaled.Max:F1})";
                _output.WriteLine(line);
                Console.WriteLine(line);

                Assert.True(inLoop1.Median < 2000, line);
                Assert.True(inLoopScaled.Median < 2000, line);
            }
        }

        private static (double Median, double Min, double Max) Measure(Bitmap target, Action<Graphics> paint)
        {
            var times = new double[Repeats];
            using (var g = Graphics.FromImage(target))
            {
                for (var i = 0; i < Repeats; i++)
                {
                    times[i] = Time(() => paint(g));
                }
            }

            return (times.OrderBy(t => t).ElementAt(Repeats / 2), times.Min(), times.Max());
        }

        private static double Time(Action action)
        {
            var watch = Stopwatch.StartNew();
            action();
            return watch.Elapsed.TotalMilliseconds;
        }

        // An opaque BGRA page with text-like detail, converted the way the viewer converts the engine's output.
        private static Bitmap CreatePage()
        {
            var dib = new DibBitmap();
            Assert.True(dib.Create(PageWidth, PageHeight, FxDibFormat.Bgra));
            var buffer = dib.GetBuffer();
            var pitch = (int)dib.Pitch;
            for (var y = 0; y < PageHeight; y++)
            {
                for (var x = 0; x < PageWidth; x++)
                {
                    var o = y * pitch + x * 4;
                    var ink = (x / 6 + y / 11) % 5 == 0 ? (byte)30 : (byte)255;
                    buffer[o] = ink;
                    buffer[o + 1] = ink;
                    buffer[o + 2] = ink;
                    buffer[o + 3] = 255;
                }
            }

            return EngineBitmaps.ToBitmap(dib);
        }
    }
}
