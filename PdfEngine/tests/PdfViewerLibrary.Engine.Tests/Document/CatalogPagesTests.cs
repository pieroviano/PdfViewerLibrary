using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class CatalogPagesTests
    {
        private static Catalog MakeCatalog(FakeXRef xref, object pages, params object[] extra)
        {
            var cat = xref.D("Type", N("Catalog"), "Pages", pages);
            for (int i = 0; i < extra.Length; i += 2) cat.Set((string)extra[i], extra[i + 1]);
            return new Catalog(cat, xref);
        }

        private static Ref PageLeaf(FakeXRef xref, int num, Ref parent, string label)
        {
            return xref.Add(num, xref.D("Type", N("Page"), "Parent", parent, "Label", label));
        }

        // Pages(1) -> [Pages(2) -> [P3, P4], P5, Pages(6) -> [Pages(7) -> [P8]]]
        private static Catalog NestedTree(FakeXRef xref, out Ref[] pages)
        {
            Ref root = Ref.Get(1, 0), n2 = Ref.Get(2, 0), n6 = Ref.Get(6, 0), n7 = Ref.Get(7, 0);
            Ref p3 = Ref.Get(3, 0), p4 = Ref.Get(4, 0), p5 = Ref.Get(5, 0), p8 = Ref.Get(8, 0);
            xref.Add(1, xref.D("Type", N("Pages"), "Count", 4, "Kids", L(n2, p5, n6)));
            xref.Add(2, xref.D("Type", N("Pages"), "Parent", root, "Count", 2, "Kids", L(p3, p4)));
            xref.Add(3, xref.D("Type", N("Page"), "Parent", n2, "Label", "A"));
            xref.Add(4, xref.D("Type", N("Page"), "Parent", n2, "Label", "B"));
            xref.Add(5, xref.D("Type", N("Page"), "Parent", root, "Label", "C"));
            xref.Add(6, xref.D("Type", N("Pages"), "Parent", root, "Count", 1, "Kids", L(n7)));
            xref.Add(7, xref.D("Type", N("Pages"), "Parent", n6, "Count", 1, "Kids", L(p8)));
            xref.Add(8, xref.D("Type", N("Page"), "Parent", n7, "Label", "D"));
            pages = new[] { p3, p4, p5, p8 };
            return MakeCatalog(xref, root);
        }

        [Fact]
        public void NumPagesFromTopLevelCount()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            Assert.Equal(4, catalog.NumPages);
            catalog.SetActualNumPages(7);
            Assert.True(catalog.HasActualNumPages);
            Assert.Equal(7, catalog.NumPages);
        }

        [Fact]
        public void ConstructorRejectsBadCatalogAndPages()
        {
            var xref = new FakeXRef();
            Assert.Throws<FormatError>(() => new Catalog(null, xref));
            Assert.Throws<FormatError>(() => new Catalog(xref.D("Type", N("Catalog")), xref));
            Assert.Throws<FormatError>(() => new Catalog(xref.D("Pages", 5), xref));
        }

        [Fact]
        public void NonIntegerCountThrows()
        {
            var xref = new FakeXRef();
            var catalog = MakeCatalog(xref, xref.D("Type", N("Pages"), "Count", "x", "Kids", L()));
            Assert.Throws<FormatError>(() => catalog.NumPages);
        }

        [Fact]
        public void GetPageDictTraversesNestedKids()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            string[] labels = { "A", "B", "C", "D" };
            for (int i = 0; i < 4; i++)
            {
                PageDictResult r = catalog.GetPageDict(i);
                Assert.Equal(labels[i], r.Dict.Get("Label"));
                Assert.Same(pages[i], r.Ref);
            }
        }

        [Fact]
        public void GetPageDictInAnyOrderAndRepeatedly()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            Assert.Equal("D", catalog.GetPageDict(3).Dict.Get("Label"));
            Assert.Equal("A", catalog.GetPageDict(0).Dict.Get("Label"));
            Assert.Equal("C", catalog.GetPageDict(2).Dict.Get("Label"));
            Assert.Equal("D", catalog.GetPageDict(3).Dict.Get("Label"));
            Assert.Equal("B", catalog.GetPageDict(1).Dict.Get("Label"));
        }

        [Fact]
        public void GetPageDictOutOfRangeThrows()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            // PageIndexNotFoundException (a PdfException) tells the form scans that /Count claims pages the tree lacks.
            Assert.Throws<PageIndexNotFoundException>(() => catalog.GetPageDict(4));
            Assert.Throws<PageIndexNotFoundException>(() => catalog.GetPageDict(-1));
        }

        [Fact]
        public void SubtreesAreSkippedUsingCountCache()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            catalog.GetPageDict(3);
            int before = xref.FetchCount;
            // Page 0 lives in the first kid; nothing after it should be fetched again beyond that subtree.
            Assert.Equal("A", catalog.GetPageDict(0).Dict.Get("Label"));
            Assert.True(xref.FetchCount - before < 10);
        }

        [Fact]
        public void CircularReferenceThrows()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0), child = Ref.Get(2, 0);
            xref.Add(1, xref.D("Type", N("Pages"), "Count", 5, "Kids", L(child)));
            xref.Add(2, xref.D("Type", N("Pages"), "Parent", root, "Kids", L(root)));
            Catalog catalog = MakeCatalog(xref, root);
            var ex = Assert.Throws<FormatError>(() => catalog.GetPageDict(0));
            Assert.Equal("Pages tree contains circular reference.", ex.Message);
        }

        [Fact]
        public void NodeVisitedTwiceThrows()
        {
            var xref = new FakeXRef();
            Ref root = Ref.Get(1, 0);
            Ref leaf = xref.Add(3, xref.D("Type", N("Page")));
            Ref mid = xref.Add(2, xref.D("Type", N("Pages"), "Kids", L(Ref.Get(2, 0))));
            xref.Add(1, xref.D("Type", N("Pages"), "Kids", L(mid, leaf)));
            Catalog catalog = MakeCatalog(xref, root);
            Assert.Throws<FormatError>(() => catalog.GetPageDict(1));
        }

        [Fact]
        public void KidPointingToNonDictionaryThrows()
        {
            var xref = new FakeXRef();
            Ref bad = xref.Add(2, 42);
            Ref root = xref.Add(1, xref.D("Type", N("Pages"), "Count", 1, "Kids", L(bad)));
            Catalog catalog = MakeCatalog(xref, root);
            Assert.Throws<FormatError>(() => catalog.GetPageDict(0));
        }

        [Fact]
        public void KidsThatIsNotAnArrayThrows()
        {
            var xref = new FakeXRef();
            Ref root = xref.Add(1, xref.D("Type", N("Pages"), "Kids", 5));
            Catalog catalog = MakeCatalog(xref, root);
            Assert.Throws<FormatError>(() => catalog.GetPageDict(0));
        }

        [Fact]
        public void InlinedPageDictionaryInKids()
        {
            var xref = new FakeXRef();
            var inline = xref.D("Type", N("Page"), "Label", "inline");
            Ref root = xref.Add(1, xref.D("Type", N("Pages"), "Count", 1, "Kids", L(inline)));
            Catalog catalog = MakeCatalog(xref, root);
            PageDictResult r = catalog.GetPageDict(0);
            Assert.Equal("inline", r.Dict.Get("Label"));
            Assert.Null(r.Ref);
        }

        [Fact]
        public void LeafWithoutKidsOrTypeIsAPage()
        {
            var xref = new FakeXRef();
            Ref leaf = xref.Add(2, xref.D("MediaBox", L(0, 0, 10, 10)));
            Ref root = xref.Add(1, xref.D("Type", N("Pages"), "Count", 1, "Kids", L(leaf)));
            Catalog catalog = MakeCatalog(xref, root);
            Assert.Same(leaf, catalog.GetPageDict(0).Ref);
        }

        [Fact]
        public void EmptyIntermediateNodeDoesNotHidePages()
        {
            var xref = new FakeXRef();
            Ref empty = xref.Add(2, xref.D("Type", N("Pages"), "Count", 0, "Kids", L()));
            Ref leaf = xref.Add(3, xref.D("Type", N("Page"), "Label", "x"));
            Ref root = xref.Add(1, xref.D("Type", N("Pages"), "Count", 1, "Kids", L(empty, leaf)));
            Catalog catalog = MakeCatalog(xref, root);
            Assert.Equal("x", catalog.GetPageDict(0).Dict.Get("Label"));
        }

        [Fact]
        public void GetPageIndexWalksUpTheTree()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            Assert.Equal(0, catalog.GetPageIndex(pages[0]));
            Assert.Equal(1, catalog.GetPageIndex(pages[1]));
            Assert.Equal(2, catalog.GetPageIndex(pages[2]));
            Assert.Equal(3, catalog.GetPageIndex(pages[3]));
        }

        [Fact]
        public void GetPageIndexUsesCacheFilledByGetPageDict()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            catalog.GetPageDict(3);
            int before = xref.FetchCount;
            Assert.Equal(3, catalog.GetPageIndex(pages[3]));
            Assert.Equal(before, xref.FetchCount);
        }

        [Fact]
        public void GetPageIndexRejectsNonPage()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            Assert.Throws<FormatError>(() => catalog.GetPageIndex(Ref.Get(2, 0)));
        }

        [Fact]
        public void GetPageIndexDetectsParentCycle()
        {
            var xref = new FakeXRef();
            Ref a = Ref.Get(1, 0), b = Ref.Get(2, 0), page = Ref.Get(3, 0);
            xref.Add(1, xref.D("Type", N("Pages"), "Parent", b, "Kids", L(b)));
            xref.Add(2, xref.D("Type", N("Pages"), "Parent", a, "Kids", L(a, page)));
            xref.Add(3, xref.D("Type", N("Page"), "Parent", b));
            Catalog catalog = MakeCatalog(xref, xref.D("Type", N("Pages"), "Count", 1, "Kids", L(page)));
            Assert.Throws<FormatError>(() => catalog.GetPageIndex(page));
        }

        [Fact]
        public void GetPageIndexKidNotFoundThrows()
        {
            var xref = new FakeXRef();
            Ref parent = Ref.Get(1, 0), page = Ref.Get(2, 0);
            xref.Add(1, xref.D("Type", N("Pages"), "Kids", L()));
            xref.Add(2, xref.D("Type", N("Page"), "Parent", parent));
            Catalog catalog = MakeCatalog(xref, parent);
            Assert.Throws<FormatError>(() => catalog.GetPageIndex(page));
        }

        [Fact]
        public void GetPageIndexRequiresValidCountOnSiblings()
        {
            var xref = new FakeXRef();
            Ref parent = Ref.Get(1, 0), sib = Ref.Get(2, 0), page = Ref.Get(3, 0);
            xref.Add(1, xref.D("Type", N("Pages"), "Kids", L(sib, page)));
            xref.Add(2, xref.D("Type", N("Pages"), "Parent", parent, "Count", -3));
            xref.Add(3, xref.D("Type", N("Page"), "Parent", parent));
            Catalog catalog = MakeCatalog(xref, parent);
            Assert.Throws<FormatError>(() => catalog.GetPageIndex(page));
        }

        [Fact]
        public void GetPageReturnsPageWithItsIndex()
        {
            var xref = new FakeXRef();
            Ref[] pages;
            Catalog catalog = NestedTree(xref, out pages);
            Page page = catalog.GetPage(2);
            Assert.Equal(2, page.PageIndex);
            Assert.Same(pages[2], page.Ref);
        }

        [Fact]
        public void MetadataIsRawXmlStreamBytes()
        {
            var xref = new FakeXRef();
            Ref pages = xref.Add(1, xref.D("Type", N("Pages"), "Count", 0, "Kids", L()));
            byte[] xml = System.Text.Encoding.UTF8.GetBytes("<?xpacket?><x:xmpmeta>\u00E9</x:xmpmeta>");
            var stream = new Stream(xml, 0, -1, xref.D("Type", N("Metadata"), "Subtype", N("XML")));
            Ref meta = xref.Add(2, stream);
            Catalog catalog = MakeCatalog(xref, pages, "Metadata", meta);
            Assert.Equal(xml, catalog.Metadata);
        }

        [Fact]
        public void MetadataWithWrongSubtypeOrDirectValueIsNull()
        {
            var xref = new FakeXRef();
            Ref pages = xref.Add(1, xref.D("Type", N("Pages"), "Count", 0, "Kids", L()));
            Ref meta = xref.Add(2, new Stream(new byte[] { 1 }, 0, -1, xref.D("Type", N("Metadata"), "Subtype", N("Other"))));
            Assert.Null(MakeCatalog(xref, pages, "Metadata", meta).Metadata);
            Assert.Null(MakeCatalog(xref, pages).Metadata);
        }
    }
}
