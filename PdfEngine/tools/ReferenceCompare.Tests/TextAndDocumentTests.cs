// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PdfEngine.ReferenceCompare.Tests
{
    public class TextComparerTests
    {
        [Fact]
        public void EqualTextHasEmptyDiff()
        {
            var r = TextComparer.Compare("a\nb\n", "a\nb\n");
            Assert.True(r.Equal);
            Assert.Equal(string.Empty, r.UnifiedDiff);
        }

        [Fact]
        public void LineEndingsAreNormalised()
        {
            Assert.True(TextComparer.Compare("a\r\nb\rc\n", "a\nb\nc\n").Equal);
        }

        [Fact]
        public void ExactModeSeesWhitespaceDifferences()
        {
            Assert.False(TextComparer.Compare("a b", "a  b").Equal);
            Assert.False(TextComparer.Compare("a\n", "a").Equal);
            Assert.False(TextComparer.Compare("a", "a ").Equal);
        }

        [Fact]
        public void NormalisedModeCollapsesWhitespaceAndBlankLines()
        {
            Assert.True(TextComparer.Compare("a  b\t c\n\n\n d \n", "a b c\nd", true).Equal);
            Assert.False(TextComparer.Compare("a b", "ab", true).Equal);
            Assert.Equal("a b\nc", TextComparer.NormalizeWhitespace("  a \t b \r\n\r\n c  "));
        }

        [Fact]
        public void UnifiedDiffOfOneChangedLine()
        {
            var r = TextComparer.Compare("one\ntwo\nthree\n", "one\n2\nthree\n", false, "ref", "new");
            Assert.False(r.Equal);
            Assert.Equal(1, r.RemovedLines);
            Assert.Equal(1, r.AddedLines);
            Assert.Equal("--- ref\n+++ new\n@@ -1,3 +1,3 @@\n one\n-two\n+2\n three\n", r.UnifiedDiff);
        }

        [Fact]
        public void UnifiedDiffAddedAndRemovedLinesWithContext()
        {
            string a = string.Join("\n", Enumerable.Range(1, 20).Select(i => "l" + i)) + "\n";
            var lines = Enumerable.Range(1, 20).Select(i => "l" + i).ToList();
            lines.RemoveAt(4);                 // delete l5
            lines.Insert(15, "extra");         // insert after l16 (index shifted by the deletion)
            string b = string.Join("\n", lines) + "\n";
            var r = TextComparer.Compare(a, b, false, "x", "y", 1);
            Assert.Equal(1, r.RemovedLines);
            Assert.Equal(1, r.AddedLines);
            Assert.Equal("--- x\n+++ y\n@@ -4,3 +4,2 @@\n l4\n-l5\n l6\n@@ -16,2 +15,3 @@\n l16\n+extra\n l17\n", r.UnifiedDiff);
        }

        [Fact]
        public void EmptyAgainstText()
        {
            var r = TextComparer.Compare("", "x\n", false, "a", "b");
            Assert.False(r.Equal);
            Assert.Equal("--- a\n+++ b\n@@ -0,0 +1,1 @@\n+x\n", r.UnifiedDiff);
        }

        [Fact]
        public void FinalNewlineOnlyDifferenceIsReported()
        {
            var r = TextComparer.Compare("a\nb", "a\nb\n");
            Assert.False(r.Equal);
            Assert.Contains("final newline", r.UnifiedDiff);
        }

        [Fact]
        public void NullIsTreatedAsEmpty()
        {
            Assert.True(TextComparer.Compare(null, "").Equal);
        }
    }

    public class DocumentComparerTests
    {
        static DocumentData Doc(int pages)
        {
            var d = new DocumentData { Loaded = true, PageCount = pages };
            foreach (string k in DocumentData.MetadataKeys) d.Metadata[k] = k.EndsWith("Date") ? null : "";
            for (int i = 1; i <= pages; i++)
                d.Pages.Add(new PageData { Index = i, WidthPoints = 612, HeightPoints = 792 });
            return d;
        }

        static DocumentData Clone(DocumentData s)
        {
            var d = new DocumentData { Loaded = s.Loaded, PageCount = s.PageCount };
            foreach (var kv in s.Metadata) d.Metadata[kv.Key] = kv.Value;
            foreach (var p in s.Pages)
            {
                var np = new PageData { Index = p.Index, WidthPoints = p.WidthPoints, HeightPoints = p.HeightPoints, Rotation = p.Rotation };
                np.Links.AddRange(p.Links);
                d.Pages.Add(np);
            }
            return d;
        }

        [Fact]
        public void IdenticalDocumentsHaveNoDifferences()
        {
            var d = Doc(2);
            Assert.Empty(DocumentComparer.Compare(d, Clone(d), new ComparisonOptions()));
        }

        [Fact]
        public void PageCountAndSizeAndRotation()
        {
            var r = Doc(2);
            var a = Clone(r);
            a.PageCount = 3;
            a.Pages[0].WidthPoints = 612.5;  // exactly at the tolerance: accepted
            a.Pages[1].HeightPoints = 792.6; // beyond
            a.Pages[1].Rotation = 90;
            var diffs = DocumentComparer.Compare(r, a, new ComparisonOptions());
            Assert.Equal(new[] { "pageCount", "pages[2].size", "pages[2].rotation" }, diffs.Select(x => x.Path).ToArray());
        }

        [Fact]
        public void RotationIsComparedModulo360()
        {
            var r = Doc(1); r.Pages[0].Rotation = 270;
            var a = Clone(r); a.Pages[0].Rotation = -90;
            Assert.Empty(DocumentComparer.Compare(r, a, new ComparisonOptions()));
        }

        [Fact]
        public void MetadataBomOfTheReferenceIsStripped()
        {
            var r = Doc(1); r.Metadata["title"] = "\uFEFFHello";
            var a = Clone(r); a.Metadata["title"] = "Hello";
            Assert.Empty(DocumentComparer.Compare(r, a, new ComparisonOptions()));
            a.Metadata["title"] = "\uFEFFHello"; // the new engine must not return the BOM
            var d = DocumentComparer.Compare(r, a, new ComparisonOptions());
            Assert.Single(d);
            Assert.Null(d[0].KnownDefectId);
        }

        [Fact]
        public void MetadataDatesAreExact()
        {
            var r = Doc(1); r.Metadata["creationDate"] = "2011-10-28T13:47:14";
            var a = Clone(r); a.Metadata["creationDate"] = "2011-10-28T13:47:15";
            Assert.Single(DocumentComparer.Compare(r, a, new ComparisonOptions()));
            a.Metadata["creationDate"] = null;
            Assert.Single(DocumentComparer.Compare(r, a, new ComparisonOptions()));
        }

        [Fact]
        public void CrashedMetadataDifferencesAreKnownDefects()
        {
            var r = Doc(1);
            var a = Clone(r); a.Metadata["author"] = "Someone";
            var opts = new ComparisonOptions();
            var d = DocumentComparer.Compare(r, a, opts, true);
            Assert.Single(d);
            Assert.Equal(KnownDefects.MetadataCrash, d[0].KnownDefectId);
            Assert.Empty(Difference.Failures(d, opts));
            Assert.Single(DocumentComparer.Compare(r, a, opts, false), x => x.IsFailure(opts));
        }

        [Fact]
        public void LinksOnTheLastPageAreNotCompared()
        {
            var r = Doc(2);
            r.Pages[0].Links.Add(new LinkData { Kind = "ActionGoTo" });
            var a = Clone(r);
            a.Pages[1].Links.Add(new LinkData { Kind = "ActionUri", Url = "http://x" }); // reference returns none for the last page
            var opts = new ComparisonOptions();
            var diffs = DocumentComparer.Compare(r, a, opts);
            Assert.Single(diffs);
            Assert.Equal(KnownDefects.LinksLastPage, diffs[0].KnownDefectId);
            Assert.Empty(Difference.Failures(diffs, opts));

            // Disabling the known defect turns it back into a failure.
            opts.EnabledKnownDefects.Remove(KnownDefects.LinksLastPage);
            Assert.Single(Difference.Failures(diffs, opts));

            // The same count mismatch on a page that is not the last one is a genuine failure.
            a.Pages[1].Links.Clear();
            a.Pages[0].Links.Clear();
            var d2 = DocumentComparer.Compare(r, a, new ComparisonOptions());
            Assert.Single(d2);
            Assert.Null(d2[0].KnownDefectId);
        }

        [Fact]
        public void LinkKindsAndUrlsAreCompared()
        {
            var r = Doc(2);
            r.Pages[0].Links.Add(new LinkData { Kind = "ActionUri", Url = "http://a" });
            r.Pages[0].Links.Add(new LinkData { Kind = "ActionGoTo" });
            var a = Clone(r);
            a.Pages[0].Links.Clear();
            a.Pages[0].Links.Add(new LinkData { Kind = "ActionUri", Url = "http://b" });
            a.Pages[0].Links.Add(new LinkData { Kind = "ActionUri" });
            var diffs = DocumentComparer.Compare(r, a, new ComparisonOptions());
            Assert.Equal(new[] { "pages[1].links[0].url", "pages[1].links[1].kind" }, diffs.Select(x => x.Path).ToArray());
        }

        [Fact]
        public void OutlineWithoutActionIsAKnownDefect()
        {
            var r = Doc(1);
            r.Outline.Add(new OutlineData { Title = "A", Kind = "-1", Page = 1 });
            r.Outline.Add(new OutlineData { Title = "B", Kind = "ActionGoTo", Page = 1 });
            var a = Clone(r);
            a.Outline.Add(new OutlineData { Title = "A", Kind = "ActionUnknown", Page = 0 });
            a.Outline.Add(new OutlineData { Title = "B", Kind = "ActionGoTo", Page = 1 });
            Assert.Empty(DocumentComparer.Compare(r, a, new ComparisonOptions()));

            a.Outline[0].Kind = "ActionGoTo"; a.Outline[0].Page = 1; // does not follow the managed rule: still explained, not a failure
            var opts = new ComparisonOptions();
            var d = DocumentComparer.Compare(r, a, opts);
            Assert.Single(d);
            Assert.Equal(KnownDefects.OutlineNoAction, d[0].KnownDefectId);
            Assert.Empty(Difference.Failures(d, opts));

            a.Outline[1].Page = 2; // a real difference
            a.Outline[1].Title = "C";
            Assert.Equal(2, Difference.Failures(DocumentComparer.Compare(r, a, opts), opts).Count);
        }

        [Fact]
        public void OutlineChildrenAreCompared()
        {
            var r = Doc(1);
            r.Outline.Add(new OutlineData { Title = "A", Kind = "ActionGoTo", Page = 1 });
            r.Outline[0].Children.Add(new OutlineData { Title = "A1", Kind = "ActionGoTo", Page = 1 });
            var a = Clone(r);
            a.Outline.Add(new OutlineData { Title = "A", Kind = "ActionGoTo", Page = 1 });
            var d = DocumentComparer.Compare(r, a, new ComparisonOptions());
            Assert.Single(d);
            Assert.Equal("outline[0].children", d[0].Path);
        }

        [Fact]
        public void ParsingKeepsDatesAsStringsAndReadsTheReferenceShape()
        {
            string json = @"{ ""loaded"": true, ""pageCount"": 2,
              ""metadata"": { ""title"": ""\uFEFFT"", ""creationDate"": ""2011-10-28T13:47:14"", ""lastModifiedDate"": null },
              ""outline"": [ { ""title"": ""X"", ""kind"": ""-1"", ""destination"": { ""page"": 1 }, ""children"": [ { ""title"": ""Y"", ""kind"": ""ActionGoTo"", ""destination"": { ""page"": 2 }, ""children"": [] } ] } ],
              ""pages"": [ { ""index"": 1, ""widthPoints"": 595.28, ""heightPoints"": 841.89, ""rotation"": 90,
                 ""links"": [ { ""bounds"": { ""x"": 1, ""y"": 2, ""width"": 3, ""height"": 4 }, ""kind"": ""ActionUri"" } ] } ] }";
            var d = DocumentData.Parse(json);
            Assert.Equal("2011-10-28T13:47:14", d.Metadata["creationDate"]);
            Assert.Null(d.Metadata["lastModifiedDate"]);
            Assert.Equal("\uFEFFT", d.Metadata["title"]);
            Assert.Equal(2, d.PageCount);
            Assert.Equal(90, d.Pages[0].Rotation);
            Assert.Equal(595.28, d.Pages[0].WidthPoints);
            Assert.Equal("ActionUri", d.Pages[0].Links[0].Kind);
            Assert.True(d.Pages[0].Links[0].HasBounds);
            Assert.Equal(4, d.Pages[0].Links[0].Height);
            Assert.Equal("-1", d.Outline[0].Kind);
            Assert.Equal(2, d.Outline[0].Children[0].Page);
        }
    }

    public class KnownDefectsTests
    {
        [Fact]
        public void TableIsCompleteAndIdsAreUnique()
        {
            Assert.Equal(11, KnownDefects.All.Length);
            Assert.Equal(KnownDefects.All.Length, KnownDefects.All.Select(d => d.Id).Distinct().Count());
            foreach (var d in KnownDefects.All)
            {
                Assert.False(string.IsNullOrEmpty(d.Area));
                Assert.False(string.IsNullOrEmpty(d.Rule));
                Assert.Same(d, KnownDefects.Get(d.Id));
            }
            Assert.Null(KnownDefects.Get("nope"));
        }

        [Fact]
        public void FilteringKeepsOnlyGenuineAndDisabledDefects()
        {
            var diffs = new List<Difference>
            {
                new Difference("a", "known", KnownDefects.LinksLastPage),
                new Difference("b", "genuine"),
                new Difference("c", "known 2", KnownDefects.MetadataBom)
            };
            var opts = new ComparisonOptions();
            Assert.Equal(new[] { "b" }, Difference.Failures(diffs, opts).Select(d => d.Path).ToArray());
            opts.EnabledKnownDefects.Remove(KnownDefects.MetadataBom);
            Assert.Equal(new[] { "b", "c" }, Difference.Failures(diffs, opts).Select(d => d.Path).ToArray());
            Assert.Contains("known defect links-last-page", diffs[0].ToString());
        }

        [Fact]
        public void CloneDoesNotShareTheEnabledSet()
        {
            var o = new ComparisonOptions();
            var c = o.Clone();
            c.EnabledKnownDefects.Clear();
            Assert.NotEmpty(o.EnabledKnownDefects);
        }
    }

    public class DistributionTests
    {
        [Fact]
        public void QuantilesInterpolate()
        {
            var d = new Distribution("x");
            foreach (double v in new[] { 4.0, 1.0, 3.0, 2.0, double.NaN }) d.Add(v);
            Assert.Equal(4, d.Count);
            Assert.Equal(1, d.Min);
            Assert.Equal(4, d.Max);
            Assert.Equal(2.5, d.Quantile(0.5), 9);
            Assert.Equal(3.7, d.Quantile(0.9), 9);
            Assert.Contains("n=4", d.ToString());
            Assert.Contains("no values", new Distribution("y").ToString());
        }
    }
}
