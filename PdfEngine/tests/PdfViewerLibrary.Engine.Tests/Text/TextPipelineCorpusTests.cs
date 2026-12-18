using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Text;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    /// <summary>
    /// The real pipeline (PDF -> evaluator glyph items -> layout, through <see cref="DocumentText"/>) against the recorded
    /// output of the engine being replaced: page text, word list and the two export forms. Unlike <see cref="TextCorpusTests"/>
    /// the input is the PDF, not the recorded words. The floors are the rates recorded in ACCEPTANCE.md ("Text fidelity");
    /// raise them when the rates improve. TEXT_DEBUG=name lists the differences of the documents starting with name.
    /// </summary>
    public class TextPipelineCorpusTests
    {
        private readonly ITestOutputHelper _out;

        public TextPipelineCorpusTests(ITestOutputHelper output)
        {
            _out = output;
        }

        private sealed class Tally
        {
            public int PagesTotal, PagesOk, NonEmptyTotal, NonEmptyOk, WordsTotal, WordsOk;
            public int ExportPhysTotal, ExportPhysOk, ExportReadTotal, ExportReadOk;
            public List<string> Failed = new List<string>();
            public List<string> WordsFailed = new List<string>();
            public List<string> ExportsFailed = new List<string>();
        }

        private static Tally _tally;

        private static Dictionary<string, string> Passwords()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "PdfEngine", "corpus", "manifest.json")) &&
                   !File.Exists(Path.Combine(dir, "corpus", "manifest.json")))
            {
                dir = Path.GetDirectoryName(dir);
            }
            if (dir == null) return map;
            string path = File.Exists(Path.Combine(dir, "corpus", "manifest.json"))
                ? Path.Combine(dir, "corpus", "manifest.json")
                : Path.Combine(dir, "PdfEngine", "corpus", "manifest.json");
            JObject manifest = JObject.Parse(File.ReadAllText(path));
            foreach (JToken f in (JArray)manifest["files"])
            {
                string pw = (string)f["password"];
                if (pw != null) map[(string)f["file"]] = pw;
            }
            return map;
        }

        private static Tally Measure()
        {
            if (_tally != null) return _tally;
            Tally t = new Tally();
            Dictionary<string, string> passwords = Passwords();
            foreach (string doc in ReferenceText.Documents())
            {
                string file = doc + ".pdf";
                string pdf = Path.Combine(Corpus.PdfsDir(), file);
                if (!File.Exists(pdf)) pdf = Path.Combine(@"C:\CommonLibrary\_PortCorpus\pdfs", file);
                if (!File.Exists(pdf)) continue;
                string password;
                passwords.TryGetValue(file, out password);
                DocumentText text;
                try
                {
                    text = new DocumentText(PdfFile.Open(File.ReadAllBytes(pdf), password));
                    int unused = text.PageCount;
                }
                catch (Exception ex)
                {
                    t.Failed.Add(doc + ": open failed: " + ex.Message);
                    continue;
                }
                List<RefPage> pages = ReferenceText.Pages(doc);
                bool complete = true;
                foreach (RefPage p in pages)
                {
                    if (p.Number > text.PageCount) { complete = false; continue; }
                    PageText got;
                    try { got = text.GetPage(p.Number - 1); }
                    catch (Exception ex) { t.Failed.Add(doc + "/" + p.Number + ": " + ex.Message); complete = false; continue; }
                    t.PagesTotal++;
                    bool empty = p.Text == "\f";
                    if (!empty) t.NonEmptyTotal++;
                    if (got.Text == p.Text)
                    {
                        t.PagesOk++;
                        if (!empty) t.NonEmptyOk++;
                    }
                    else
                    {
                        t.Failed.Add(doc + "/" + p.Number);
                    }
                    t.WordsTotal++;
                    if (WordsMatch(got, p)) t.WordsOk++;
                    else t.WordsFailed.Add(doc + "/" + p.Number);
                }
                string phys = ReferenceText.ReadExport(doc, true), read = ReferenceText.ReadExport(doc, false);
                int formFeeds = 0;
                if (phys != null) foreach (char c in phys) if (c == '\f') formFeeds++;
                if (phys != null && read != null && complete && formFeeds == pages.Count && pages.Count == text.PageCount)
                {
                    t.ExportPhysTotal++;
                    if (text.ExportText(true) == phys) t.ExportPhysOk++;
                    else t.ExportsFailed.Add("physical " + doc);
                    t.ExportReadTotal++;
                    if (text.ExportText(false) == read) t.ExportReadOk++;
                    else t.ExportsFailed.Add("reading order " + doc);
                }
            }
            _tally = t;
            return t;
        }

        // The recorded lists lack the first word of the page: it is skipped; boxes within 2 units, size within 0.1.
        private static bool WordsMatch(PageText got, RefPage p)
        {
            IList<TextWord> words = got.Words;
            int offset = words.Count - p.Words.Count;
            if (offset < 0 || offset > 1) return false;
            for (int i = 0; i < p.Words.Count; i++)
            {
                TextWord a = words[i + offset];
                RefWord b = p.Words[i];
                if (a.Text != b.Text) return false;
                if (Math.Abs(a.BoundsX - b.X) > 2 || Math.Abs(a.BoundsY - b.Y) > 2 || Math.Abs(a.BoundsWidth - b.Width) > 2 ||
                    Math.Abs(a.BoundsHeight - b.Height) > 2 || Math.Abs(a.FontSize - b.FontSize) > 0.1) return false;
            }
            return true;
        }

        private void Report(Tally t)
        {
            _out.WriteLine("page text exact: " + t.PagesOk + " of " + t.PagesTotal + " (non-empty " + t.NonEmptyOk + " of " + t.NonEmptyTotal + ")");
            _out.WriteLine("word list: " + t.WordsOk + " of " + t.WordsTotal);
            _out.WriteLine("export physical: " + t.ExportPhysOk + " of " + t.ExportPhysTotal + ", reading order: " + t.ExportReadOk + " of " + t.ExportReadTotal);
            foreach (string f in t.Failed) _out.WriteLine("  differs: " + f);
            foreach (string f in t.WordsFailed) _out.WriteLine("  words differ: " + f);
            foreach (string f in t.ExportsFailed) _out.WriteLine("  export differs: " + f);
        }

        [Fact]
        public void PageText_MatchesTheReference()
        {
            Tally t = Measure();
            Report(t);
            Assert.True(t.PagesTotal >= 120, "pages compared: " + t.PagesTotal);
            Assert.True(t.PagesOk >= 100, "page text exact " + t.PagesOk + " of " + t.PagesTotal);
            Assert.True(t.NonEmptyOk >= 59, "non-empty page text exact " + t.NonEmptyOk + " of " + t.NonEmptyTotal);
        }

        [Fact]
        public void WordList_MatchesTheReference()
        {
            Tally t = Measure();
            Assert.True(t.WordsOk >= 102, "word lists " + t.WordsOk + " of " + t.WordsTotal);
        }

        [Fact]
        public void ExportText_MatchesTheReference()
        {
            Tally t = Measure();
            Assert.True(t.ExportPhysTotal >= 60, "documents compared: " + t.ExportPhysTotal);
            Assert.True(t.ExportPhysOk >= 67, "physical layout export " + t.ExportPhysOk + " of " + t.ExportPhysTotal);
            Assert.True(t.ExportReadOk >= 71, "reading order export " + t.ExportReadOk + " of " + t.ExportReadTotal);
        }
    }
}
