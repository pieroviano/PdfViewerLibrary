using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class CatalogOutlineTests
    {
        private static Catalog MakeCatalog(FakeXRef xref, Ref outlines)
        {
            Ref pages = xref.Add(900, xref.D("Type", N("Pages"), "Count", 0, "Kids", L()));
            var cat = xref.D("Type", N("Catalog"), "Pages", pages);
            if (outlines != null) cat.Set("Outlines", outlines);
            return new Catalog(cat, xref);
        }

        private static string Utf16(string s)
        {
            var sb = new System.Text.StringBuilder("\u00FE\u00FF");
            foreach (char c in s) sb.Append((char)(c >> 8)).Append((char)(c & 0xff));
            return sb.ToString();
        }

        [Fact]
        public void NoOutlinesGivesNull()
        {
            var xref = new FakeXRef();
            Assert.Null(MakeCatalog(xref, null).DocumentOutline);
            Ref empty = xref.Add(1, xref.D("Type", N("Outlines"), "Count", 0));
            Assert.Null(MakeCatalog(xref, empty).DocumentOutline);
        }

        [Fact]
        public void NestedItemsKeepTheirStructure()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0), ch1 = Ref.Get(2, 0), ch2 = Ref.Get(3, 0), sub1 = Ref.Get(4, 0), sub2 = Ref.Get(5, 0), top2 = Ref.Get(6, 0);
            xref.Add(1, xref.D("Type", N("Outlines"), "First", ch1, "Last", top2, "Count", 5));
            xref.Add(2, xref.D("Title", "Chapter 1", "Parent", root, "Next", top2, "First", sub1, "Count", 2,
                "Dest", L(Ref.Get(10, 0), N("XYZ"), 0, 700, null)));
            xref.Add(4, xref.D("Title", "Section 1.1", "Parent", ch1, "Next", sub2, "Dest", N("named")));
            xref.Add(5, xref.D("Title", "Section 1.2", "Parent", ch1, "Dest", L(Ref.Get(11, 0), N("Fit"))));
            xref.Add(6, xref.D("Title", "Chapter 2", "Parent", root, "Count", -3, "F", 3,
                "C", L(1, 0, 0.5), "A", xref.D("S", N("Named"), "N", N("NextPage"))));
            xref.Add(3, xref.D("Title", "unused"));

            List<OutlineItem> items = MakeCatalog(xref, root).DocumentOutline;
            Assert.Equal(2, items.Count);

            OutlineItem c1 = items[0];
            Assert.Equal("Chapter 1", c1.Title);
            Assert.Equal(2, c1.Count);
            Assert.False(c1.Bold);
            Assert.False(c1.Italic);
            Assert.Equal(new byte[] { 0, 0, 0 }, c1.Color);
            var dest = Assert.IsType<List<object>>(c1.Dest);
            Assert.Same(Ref.Get(10, 0), dest[0]);
            Assert.Equal(2, c1.Items.Count);
            Assert.Equal("Section 1.1", c1.Items[0].Title);
            Assert.Equal("named", c1.Items[0].Dest);
            Assert.Equal("Section 1.2", c1.Items[1].Title);
            Assert.Empty(c1.Items[1].Items);

            OutlineItem c2 = items[1];
            Assert.Equal("Chapter 2", c2.Title);
            Assert.Equal(-3, c2.Count);
            Assert.True(c2.Bold);
            Assert.True(c2.Italic);
            Assert.Equal(new byte[] { 255, 0, 128 }, c2.Color); // 0.5 * 255 = 127.5 rounds half to even
            Assert.Equal("NextPage", c2.Action);
            Assert.Null(c2.Dest);
        }

        [Fact]
        public void TitlesAreDecoded()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0), a = Ref.Get(2, 0), b = Ref.Get(3, 0);
            xref.Add(1, xref.D("First", a));
            xref.Add(2, xref.D("Title", Utf16("Caf\u00E9 \u65E5\u672C"), "Next", b));
            xref.Add(3, xref.D("Title", "\u008Dquoted\u008E"));
            List<OutlineItem> items = MakeCatalog(xref, root).DocumentOutline;
            Assert.Equal("Caf\u00E9 \u65E5\u672C", items[0].Title);
            Assert.Equal("\u201Cquoted\u201D", items[1].Title);
        }

        [Fact]
        public void MissingTitleGivesEmptyString()
        {
            var xref = new FakeXRef();
            Ref root = xref.Add(1, xref.D("First", Ref.Get(2, 0)));
            xref.Add(2, xref.D("Dest", N("d")));
            Assert.Equal("", MakeCatalog(xref, root).DocumentOutline[0].Title);
        }

        [Fact]
        public void CyclicNextAndFirstLinksTerminate()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0), a = Ref.Get(2, 0), b = Ref.Get(3, 0);
            xref.Add(1, xref.D("First", a));
            xref.Add(2, xref.D("Title", "a", "Next", b, "First", a));
            xref.Add(3, xref.D("Title", "b", "Next", a, "First", a));
            List<OutlineItem> items = MakeCatalog(xref, root).DocumentOutline;
            Assert.Equal(2, items.Count);
            Assert.Empty(items[0].Items);
            Assert.Empty(items[1].Items);
        }

        [Fact]
        public void ColorOnlyWhenNonDefaultAndValid()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0), a = Ref.Get(2, 0), b = Ref.Get(3, 0), c = Ref.Get(4, 0);
            xref.Add(1, xref.D("First", a));
            xref.Add(2, xref.D("Title", "a", "Next", b, "C", L(0, 0, 0)));
            xref.Add(3, xref.D("Title", "b", "Next", c, "C", L(2, -1, 0.2)));
            xref.Add(4, xref.D("Title", "c", "C", L(1, 1)));
            List<OutlineItem> items = MakeCatalog(xref, root).DocumentOutline;
            Assert.Equal(new byte[] { 0, 0, 0 }, items[0].Color);
            Assert.Equal(new byte[] { 255, 0, 51 }, items[1].Color);
            Assert.Equal(new byte[] { 0, 0, 0 }, items[2].Color);
        }

        [Fact]
        public void LinkActionsOnOutlineItems()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0);
            xref.Add(1, xref.D("First", Ref.Get(2, 0)));
            xref.Add(2, xref.D("Title", "web", "Next", Ref.Get(3, 0),
                "A", xref.D("S", N("URI"), "URI", "http://example.com/a")));
            xref.Add(3, xref.D("Title", "bad", "Next", Ref.Get(4, 0),
                "A", xref.D("S", N("URI"), "URI", "javascript:alert(1)")));
            xref.Add(4, xref.D("Title", "remote", "A", xref.D("S", N("GoToR"), "F", "other.pdf", "D", L(2, N("Fit")), "NewWindow", true)));
            List<OutlineItem> items = MakeCatalog(xref, root).DocumentOutline;
            Assert.Equal("http://example.com/a", items[0].Url);
            Assert.Equal("http://example.com/a", items[0].UnsafeUrl);
            Assert.Null(items[1].Url);
            Assert.Equal("javascript:alert(1)", items[1].UnsafeUrl);
            Assert.Equal("other.pdf#[2,{\"name\":\"Fit\"}]", items[2].UnsafeUrl);
            Assert.True(items[2].NewWindow);
        }

        [Fact]
        public void NonDictionaryItemMakesTheOutlineNull()
        {
            var xref = new FakeXRef();
            Ref root = xref.Add(1, xref.D("First", Ref.Get(2, 0)));
            xref.Add(2, 5);
            Assert.Null(MakeCatalog(xref, root).DocumentOutline);
        }

        [Fact]
        public void DanglingFirstReferenceGivesNull()
        {
            var xref = new FakeXRef();
            Ref root = xref.Add(1, xref.D("First", Ref.Get(77, 0)));
            Assert.Null(MakeCatalog(xref, root).DocumentOutline);
        }
    }
}
