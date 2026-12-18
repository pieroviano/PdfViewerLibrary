using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Enums;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Test
{
    /// <summary>A fact that only runs when the environment variable <c>PDFVIEWER_BENCHMARK</c> is set to 1.</summary>
    public sealed class BenchmarkFactAttribute : FactAttribute
    {
        /// <summary>Skips the test unless the benchmark was asked for.</summary>
        public BenchmarkFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("PDFVIEWER_BENCHMARK") != "1")
            {
                Skip = "Benchmark: set PDFVIEWER_BENCHMARK=1 to run it.";
            }
        }
    }

    /// <summary>
    /// Renders page 1 of a set of corpus files at 150 dpi on both engines and prints the median times. Run with
    /// <c>PDFVIEWER_BENCHMARK=1 dotnet test --filter Category=Benchmark</c>. The corpus folder is the pdf.js test PDFs
    /// (override with <c>PDFVIEWER_BENCHMARK_DIR</c>); the table also goes to <c>PDFVIEWER_BENCHMARK_OUT</c> when set.
    /// </summary>
    [Trait("Category", "Benchmark")]
    public class RenderBenchmark
    {
        private const double Dpi = 150;
        private const int Iterations = 5;

        private static readonly string[] Files =
        {
            "tracemonkey.pdf", "TAMReview.pdf", "alphatrans.pdf", "rotation.pdf", "helloworld-bad.pdf",
            "simpletype3font.pdf", "gradientfill.pdf", "blendmode.pdf", "smaskdim.pdf", "clippath.pdf", "cmykjpeg.pdf",
            "devicen.pdf", "extgstate.pdf", "tiling-pattern-box.pdf", "shading_extend.pdf", "arial_unicode_en_cidfont.pdf",
            "ZapfDingbats.pdf", "glyph_accent.pdf", "pdfjs_wikipedia.pdf", "S2.pdf", "issue1002.pdf", "asciihexdecode.pdf",
            "colorspace_cos.pdf", "TrueType_without_cmap.pdf"
        };

        private readonly ITestOutputHelper _output;

        /// <summary>Creates the test.</summary>
        public RenderBenchmark(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>Measures both engines.</summary>
        [BenchmarkFact]
        public void RenderPageAt150Dpi_ManagedVersusNative()
        {
            var directory = Environment.GetEnvironmentVariable("PDFVIEWER_BENCHMARK_DIR") ?? @"C:\CommonLibrary\_PortSources\pdf.js\test\pdfs";
            var table = new StringBuilder();
            table.AppendLine("file | native ms | managed ms | managed/native");
            var ratios = new List<double>();
            foreach (var name in Files)
            {
                var path = Path.Combine(directory, name);
                if (!File.Exists(path))
                {
                    continue;
                }

                var native = Measure(path, PdfEngineKind.Native);
                var managed = Measure(path, PdfEngineKind.Managed);
                var ratio = native > 0 && managed > 0 ? managed / native : double.NaN;
                if (!double.IsNaN(ratio))
                {
                    ratios.Add(ratio);
                }

                table.AppendLine(string.Format("{0} | {1:F1} | {2:F1} | {3:F2}", name, native, managed, ratio));
            }

            if (ratios.Count > 0)
            {
                var sorted = ratios.OrderBy(r => r).ToList();
                table.AppendLine(string.Format("files {0}, median ratio {1:F2}, geometric mean {2:F2}, worst {3:F2}", ratios.Count,
                    sorted[sorted.Count / 2], Math.Exp(ratios.Average(r => Math.Log(r))), sorted.Last()));
            }

            _output.WriteLine(table.ToString());
            var target = Environment.GetEnvironmentVariable("PDFVIEWER_BENCHMARK_OUT");
            if (!string.IsNullOrEmpty(target))
            {
                File.WriteAllText(target, table.ToString());
            }
        }

        // Median of the timed renders after one warm-up; -1 when the engine cannot open or render the file.
        private static double Measure(string path, PdfEngineKind engine)
        {
            try
            {
                using (var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine))
                {
                    wrapper.LoadPdf(path);
                    wrapper.Zoom = Dpi;
                    if (!wrapper.RenderPage(IntPtr.Zero, true))
                    {
                        return -1;
                    }

                    var times = new List<double>();
                    for (var i = 0; i < Iterations; i++)
                    {
                        var watch = Stopwatch.StartNew();
                        wrapper.RenderPage(IntPtr.Zero, true);
                        times.Add(watch.Elapsed.TotalMilliseconds);
                    }

                    times.Sort();
                    return times[times.Count / 2];
                }
            }
            catch (Exception)
            {
                return -1;
            }
        }
    }
}
