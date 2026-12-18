using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Text;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    /// <summary>
    /// Measures the text pipeline against the recorded output of the engine being replaced. The input is rebuilt from the
    /// recorded words (integer bounds, first word of each page missing and put back from the page text), so the match
    /// rates are a lower bound of what exact input gives; the floors below are the rates recorded in ACCEPTANCE.md (empty pages always match, so non-empty pages are also counted).
    /// Set TEXT_DEBUG=doc/page to see the differences of the pages starting with that name.
    /// </summary>
    public class TextCorpusTests
    {
        private readonly ITestOutputHelper _out;

        public TextCorpusTests(ITestOutputHelper output)
        {
            _out = output;
        }

        private sealed class PageResult
        {
            public string Name;
            public RefPage Page;
            public TextPageLayout Layout;
            public bool TextOk;
            public bool WordsOk;
        }

        private static List<PageResult> _results;
        private static List<string> _exportReport;
        private static int _exportPhysOk, _exportPhysTotal, _exportReadOk, _exportReadTotal;

        private static List<PageResult> Results()
        {
            if (_results != null) return _results;
            List<PageResult> list = new List<PageResult>();
            _exportReport = new List<string>();
            foreach (string doc in ReferenceText.Documents())
            {
                List<RefPage> pages = ReferenceText.Pages(doc);
                List<TextPageLayout> layouts = new List<TextPageLayout>();
                bool complete = true;
                foreach (RefPage p in pages)
                {
                    if (p.Words.Count == 0 && p.Text != "\f") { complete = false; layouts.Add(null); continue; }
                    ReferenceText.RepairFirstWord(p);
                    TextPageLayout l = new TextPageLayout(ReferenceText.ToChars(p), p.Geometry);
                    layouts.Add(l);
                    PageResult r = new PageResult();
                    r.Name = doc + "/" + p.Number;
                    r.Page = p;
                    r.Layout = l;
                    r.TextOk = l.Text == p.Text;
                    r.WordsOk = WordsMatch(l, p);
                    list.Add(r);
                }
                CompareExports(doc, pages, layouts, complete);
            }
            _results = list;
            return list;
        }

        // Same words in the same order, boxes within 1 unit (the repaired first word only by text).
        private static bool WordsMatch(TextPageLayout l, RefPage p)
        {
            if (l.Words.Count != p.Words.Count) return false;
            for (int i = 0; i < p.Words.Count; i++)
            {
                TextWord a = l.Words[i];
                RefWord b = p.Words[i];
                if (a.Text != b.Text) return false;
                if (p.FirstWordRepaired && i == 0) continue;
                if (Math.Abs(a.BoundsX - b.X) > 1 || Math.Abs(a.BoundsY - b.Y) > 1 || Math.Abs(a.BoundsWidth - b.Width) > 1 || Math.Abs(a.BoundsHeight - b.Height) > 1) return false;
            }
            return true;
        }

        private static void CompareExports(string doc, List<RefPage> pages, List<TextPageLayout> layouts, bool complete)
        {
            string phys = ReferenceText.ReadExport(doc, true), read = ReferenceText.ReadExport(doc, false);
            if (phys == null || read == null || !complete) return;
            int formFeeds = 0;
            foreach (char c in phys) if (c == '\f') formFeeds++;
            if (formFeeds != pages.Count) return;
            string gotPhys = TextPageLayout.ExportText(layouts, true), gotRead = TextPageLayout.ExportText(layouts, false);
            _exportPhysTotal++;
            if (gotPhys == phys) _exportPhysOk++; else _exportReport.Add("export physlayout " + doc);
            _exportReadTotal++;
            if (gotRead == read) _exportReadOk++;
            else
            {
                _exportReport.Add("export reading order " + doc);
                string dbg = Environment.GetEnvironmentVariable("TEXT_DEBUG");
                if (dbg != null && doc.StartsWith(dbg, StringComparison.Ordinal))
                {
                    int at = 0;
                    while (at < gotRead.Length && at < read.Length && gotRead[at] == read[at]) at++;
                    int from = Math.Max(0, at - 60);
                    _exportReport.Add("   differs at " + at + " got : " + Escape(gotRead.Substring(from, Math.Min(200, gotRead.Length - from))));
                    _exportReport.Add("   differs at " + at + " want: " + Escape(read.Substring(from, Math.Min(200, read.Length - from))));
                }
            }
        }

        private static string Escape(string s)
        {
            string r = s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\f", "\\f");
            return r.Length > 700 ? r.Substring(0, 700) : r;
        }

        private void Dump(string got, string want, int max)
        {
            string[] g = got.Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] w = want.Split(new[] { "\r\n" }, StringSplitOptions.None);
            int shown = 0;
            for (int i = 0; i < Math.Max(g.Length, w.Length) && shown < max; i++)
            {
                string a = i < g.Length ? g[i] : "<none>", b = i < w.Length ? w[i] : "<none>";
                if (a != b)
                {
                    _out.WriteLine("  line " + i + "\n    got : " + a.Replace("\f", "<FF>") + "\n    want: " + b.Replace("\f", "<FF>"));
                    shown++;
                }
            }
        }

        [Fact]
        public void PageText_MatchRate()
        {
            List<PageResult> all = Results();
            int ok = 0, nonEmpty = 0, nonEmptyOk = 0;
            List<string> failed = new List<string>();
            string dbg = Environment.GetEnvironmentVariable("TEXT_DEBUG");
            foreach (PageResult r in all)
            {
                if (r.Page.Text != "\f") { nonEmpty++; if (r.TextOk) nonEmptyOk++; }
                if (r.TextOk) { ok++; continue; }
                failed.Add(r.Name);
                if (dbg != null && r.Name.StartsWith(dbg, StringComparison.Ordinal))
                {
                    _out.WriteLine("TEXT FAIL " + r.Name + " pitch=" + r.Layout.Pitch.ToString("0.000", CultureInfo.InvariantCulture) + " repaired=" + r.Page.FirstWordRepaired);
                    Dump(r.Layout.Text, r.Page.Text, 14);
                }
            }
            _out.WriteLine("page text exact: " + ok + "/" + all.Count + "; failed: " + string.Join(", ", failed.ToArray()));
            _out.WriteLine("non-empty pages exact: " + nonEmptyOk + "/" + nonEmpty);
            Assert.True(ok >= 84, "page text exact matches fell to " + ok + " of " + all.Count);
            Assert.True(nonEmptyOk >= 25, "non-empty page text exact matches fell to " + nonEmptyOk + " of " + nonEmpty);
        }

        [Fact]
        public void WordList_MatchRate()
        {
            List<PageResult> all = Results();
            int ok = 0, nonEmpty = 0, nonEmptyOk = 0;
            List<string> failed = new List<string>();
            foreach (PageResult r in all)
            {
                if (r.Page.Text != "\f") { nonEmpty++; if (r.WordsOk) nonEmptyOk++; }
                if (r.WordsOk) ok++; else failed.Add(r.Name);
            }
            _out.WriteLine("word lists: " + ok + "/" + all.Count + "; failed: " + string.Join(", ", failed.ToArray()));
            _out.WriteLine("non-empty word lists: " + nonEmptyOk + "/" + nonEmpty);
            Assert.True(ok >= 88, "word lists matching fell to " + ok + " of " + all.Count);
            Assert.True(nonEmptyOk >= 24, "non-empty word lists matching fell to " + nonEmptyOk + " of " + nonEmpty);
        }

        [Fact]
        public void ExportText_MatchRates()
        {
            Results();
            _out.WriteLine("export physical layout: " + _exportPhysOk + "/" + _exportPhysTotal);
            _out.WriteLine("export reading order: " + _exportReadOk + "/" + _exportReadTotal);
            foreach (string s in _exportReport) _out.WriteLine("  failed: " + s);
            Assert.True(_exportPhysOk >= 61, "physical layout exports: " + _exportPhysOk);
            Assert.True(_exportReadOk >= 58, "reading order exports: " + _exportReadOk);
        }

        [Fact(Skip = "diagnostic: set TEXT_SCAN")]
        public void ScanPitch()
        {
            string dbg = Environment.GetEnvironmentVariable("TEXT_SCAN");
            if (dbg == null) return;
            foreach (string doc in ReferenceText.Documents())
            {
                foreach (RefPage p in ReferenceText.Pages(doc))
                {
                    if (p.Words.Count == 0 || !(doc + "/" + p.Number).StartsWith(dbg, StringComparison.Ordinal)) continue;
                    ReferenceText.RepairFirstWord(p);
                    List<TextChar> chars = ReferenceText.ToChars(p);
                    string[] want = p.Text.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    int best = -1; double lo = 0, hi = 0;
                    for (double pitch = 2.0; pitch < 12.0; pitch += 0.02)
                    {
                        TextLayoutOptions o = new TextLayoutOptions();
                        o.PitchOverride = pitch;
                        string[] got = new TextPageLayout(chars, p.Geometry, o).Text.Split(new[] { "\r\n" }, StringSplitOptions.None);
                        int sc = 0;
                        for (int i = 0; i < Math.Min(got.Length, want.Length); i++) if (got[i] == want[i]) sc++;
                        if (sc > best) { best = sc; lo = hi = pitch; }
                        else if (sc == best) hi = pitch;
                    }
                    double def = new TextPageLayout(chars, p.Geometry).Pitch;
                    _out.WriteLine(doc + "/" + p.Number + " lines=" + want.Length + " best=" + best + " pitch=[" + lo.ToString("0.00", CultureInfo.InvariantCulture) + "," + hi.ToString("0.00", CultureInfo.InvariantCulture) + "] ours=" + def.ToString("0.000", CultureInfo.InvariantCulture));
                }
            }
        }
    }
}
