// Renders the first page of every corpus PDF through the whole pipeline (evaluator, canvas, painters). Original tests.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Tests.Evaluator;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class PageRendererCorpusTests
    {
        private readonly ITestOutputHelper _output;

        public PageRendererCorpusTests(ITestOutputHelper output)
        {
            _output = output;
        }

        // Documents that cannot be rendered, with the reason. Everything else must render without an exception and
        // without an operator error.
        private static readonly Dictionary<string, string> AllowedFailures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
        };

        [Fact]
        public void EveryCorpusFirstPageRendersWithoutExceptions()
        {
            var failures = new List<string>();
            var operatorErrors = new List<string>();
            int rendered = 0;
            foreach (CorpusManifest.Entry entry in CorpusManifest.Entries())
            {
                string allowed;
                AllowedFailures.TryGetValue(entry.File, out allowed);
                try
                {
                    PdfFile file = CorpusManifest.Open(entry);
                    var errors = new List<string>();
                    Stopwatch sw = Stopwatch.StartNew();
                    DibBitmap bmp = PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = 72 }, errors);
                    sw.Stop();
                    Assert.True(bmp.Width > 0 && bmp.Height > 0);
                    rendered++;
                    _output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-55} {1}x{2} {3} ms{4}", entry.File, bmp.Width,
                        bmp.Height, sw.ElapsedMilliseconds, errors.Count > 0 ? " errors " + errors.Count : ""));
                    foreach (string e in errors.Take(3)) operatorErrors.Add(entry.File + ": " + e);
                    if (allowed != null) failures.Add(entry.File + " is allowed to fail (" + allowed + ") but rendered");
                }
                catch (Exception ex)
                {
                    if (allowed == null) failures.Add(entry.File + ": " + ex.GetType().Name + " " + ex.Message);
                    else _output.WriteLine(entry.File + " fails as allowed: " + allowed);
                }
            }
            foreach (string e in operatorErrors) _output.WriteLine("OPERATOR ERROR " + e);
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.True(operatorErrors.Count == 0, string.Join("\n", operatorErrors));
            Assert.True(rendered >= 85, "too few documents rendered: " + rendered);
        }
    }
}
