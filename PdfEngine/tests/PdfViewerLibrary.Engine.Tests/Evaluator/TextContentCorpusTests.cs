// Compares the text extracted by Page.GetTextContent with the reference text of the corpus (_PortCorpus/reference/<file>/page-NNN.txt)
// by a normalised character overlap. Original tests.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    public class TextContentCorpusTests
    {
        private readonly ITestOutputHelper _output;

        public TextContentCorpusTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string Clip(string s)
        {
            s = s.Replace("\n", "\\n");
            return s.Length > 80 ? s.Substring(0, 80) : s;
        }

        internal static string PageText(TextContent tc)
        {
            var sb = new StringBuilder();
            foreach (object o in tc.Items)
            {
                var item = o as TextItem;
                if (item == null) continue;
                sb.Append(item.Str);
                if (item.HasEOL) sb.Append('\n');
            }
            return sb.ToString();
        }

        // Letters and digits only, lower case, compatibility normalised: layout, spacing and ordering marks do not count.
        internal static Dictionary<char, int> Histogram(string text)
        {
            var h = new Dictionary<char, int>();
            string n;
            try { n = text.Normalize(NormalizationForm.FormKC); } catch (ArgumentException) { n = text; }
            foreach (char c in n)
            {
                if (!char.IsLetterOrDigit(c)) continue;
                char k = char.ToLowerInvariant(c);
                int v;
                h.TryGetValue(k, out v);
                h[k] = v + 1;
            }
            return h;
        }

        internal static double Overlap(string expected, string actual)
        {
            Dictionary<char, int> a = Histogram(expected), b = Histogram(actual);
            int total = a.Values.Sum() + b.Values.Sum();
            if (total == 0) return 1;
            int common = 0;
            foreach (var kv in a)
            {
                int v;
                if (b.TryGetValue(kv.Key, out v)) common += Math.Min(kv.Value, v);
            }
            return 2.0 * common / total;
        }

        [Fact]
        public void ExtractedTextOverlapsTheReferenceText()
        {
            string refDir = @"C:\CommonLibrary\_PortCorpus\reference";
            if (!Directory.Exists(refDir))
            {
                _output.WriteLine("reference directory not found; skipped");
                return;
            }
            var failures = new List<string>();
            double sum = 0;
            int count = 0;
            foreach (CorpusManifest.Entry entry in CorpusManifest.Entries())
            {
                string name = Path.GetFileNameWithoutExtension(entry.File);
                string dir = Path.Combine(refDir, name);
                if (!Directory.Exists(dir)) continue;
                try
                {
                    PdfFile file = CorpusManifest.Open(entry);
                    int pages = Math.Min(3, file.Catalog.NumPages);
                    double fileSum = 0;
                    int fileCount = 0;
                    for (int i = 0; i < pages; i++)
                    {
                        string refFile = Path.Combine(dir, "page-" + (i + 1).ToString("000", CultureInfo.InvariantCulture) + ".txt");
                        if (!File.Exists(refFile)) continue;
                        string expected = File.ReadAllText(refFile);
                        string actual = PageText(file.Catalog.GetPage(i).GetTextContent());
                        double ov = Overlap(expected, actual);
                        if (ov < 0.9)
                        {
                            _output.WriteLine("  expected(" + expected.Length + "): " + Clip(expected) + " | actual(" + actual.Length + "): " + Clip(actual));
                        }
                        fileSum += ov;
                        fileCount++;
                    }
                    if (fileCount > 0)
                    {
                        _output.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-60} pages {1} overlap {2:F3}",
                            entry.File, fileCount, fileSum / fileCount));
                        sum += fileSum / fileCount;
                        count++;
                    }
                }
                catch (Exception ex)
                {
                    failures.Add(entry.File + ": " + ex.GetType().Name + " " + ex.Message);
                }
            }
            _output.WriteLine(string.Format(CultureInfo.InvariantCulture, "files {0}, mean overlap {1:F3}", count, count == 0 ? 0 : sum / count));
            foreach (string f in failures) _output.WriteLine("FAIL " + f);
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.True(count == 0 || sum / count >= 0.5, "mean overlap too low");
        }

        [Fact]
        public void OverlapOfIdenticalAndDisjointTexts()
        {
            Assert.Equal(1.0, Overlap("Hello, World 1", "hello world 1"), 6);
            Assert.Equal(0.0, Overlap("abc", "xyz"), 6);
            Assert.Equal(2.0 / 3, Overlap("abcd", "ab"), 6);
        }
    }
}
