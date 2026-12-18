using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class CatalogDestinationsTests
    {
        private static Dict Cat(FakeXRef xref, params object[] kv)
        {
            Ref pages = xref.Add(900, xref.D("Type", N("Pages"), "Count", 3, "Kids", L()));
            var cat = xref.D("Type", N("Catalog"), "Pages", pages);
            for (int i = 0; i < kv.Length; i += 2) cat.Set((string)kv[i], kv[i + 1]);
            return cat;
        }

        private static List<object> Xyz(int page) { return L(Ref.Get(page, 0), N("XYZ"), 0, 100, null); }

        [Fact]
        public void DestsDictionaryOfCatalog()
        {
            var xref = new FakeXRef();
            var dests = xref.D("one", Xyz(1), "two", xref.D("D", L(Ref.Get(2, 0), N("Fit"))), "bad", L(1));
            var catalog = new Catalog(Cat(xref, "Dests", dests), xref);
            Assert.Equal(2, catalog.Destinations.Count);
            Assert.Same(Ref.Get(1, 0), ((List<object>)catalog.GetDestination("one"))[0]);
            Assert.Same(Ref.Get(2, 0), ((List<object>)catalog.GetDestination("two"))[0]);
            Assert.Null(catalog.GetDestination("bad"));
            Assert.Null(catalog.GetDestination("missing"));
        }

        [Fact]
        public void NamesDestsNameTree()
        {
            var xref = new FakeXRef();
            Ref leaf1 = xref.Add(10, xref.D("Limits", L("a", "b"), "Names", L("a", Xyz(1), "b", Xyz(2))));
            Ref leaf2 = xref.Add(11, xref.D("Limits", L("c", "c"), "Names", L("c", xref.D("D", Xyz(3)))));
            var names = xref.D("Dests", xref.D("Kids", L(leaf1, leaf2)));
            var catalog = new Catalog(Cat(xref, "Names", names), xref);
            Assert.Same(Ref.Get(2, 0), ((List<object>)catalog.GetDestination("b"))[0]);
            Assert.Same(Ref.Get(3, 0), ((List<object>)catalog.GetDestination("c"))[0]);
            Assert.Equal(3, catalog.Destinations.Count);
        }

        [Fact]
        public void NameTreeTakesPrecedenceOverDestsDictionary()
        {
            var xref = new FakeXRef();
            var names = xref.D("Dests", xref.D("Names", L("x", Xyz(1))));
            var dests = xref.D("x", Xyz(2), "y", Xyz(3));
            var catalog = new Catalog(Cat(xref, "Names", names, "Dests", dests), xref);
            Assert.Same(Ref.Get(1, 0), ((List<object>)catalog.GetDestination("x"))[0]);
            Assert.Same(Ref.Get(1, 0), ((List<object>)catalog.Destinations["x"])[0]);
            Assert.Same(Ref.Get(3, 0), ((List<object>)catalog.GetDestination("y"))[0]);
        }

        [Fact]
        public void OutOfOrderNameTreeStillFoundByFullScan()
        {
            var xref = new FakeXRef();
            // Keys are not sorted, so the binary search misses "a"; the full scan finds it.
            var names = xref.D("Dests", xref.D("Names", L("z", Xyz(1), "a", Xyz(2))));
            var catalog = new Catalog(Cat(xref, "Names", names), xref);
            Assert.Same(Ref.Get(2, 0), ((List<object>)catalog.GetDestination("a"))[0]);
        }

        [Fact]
        public void KeysAreDecodedWithPdfDocEncoding()
        {
            var xref = new FakeXRef();
            var names = xref.D("Dests", xref.D("Names", L("\u00FE\u00FF\u0000\u00E9", Xyz(1))));
            var catalog = new Catalog(Cat(xref, "Names", names), xref);
            Assert.NotNull(catalog.GetDestination("\u00E9"));
        }

        [Fact]
        public void NoDestinations()
        {
            var xref = new FakeXRef();
            var catalog = new Catalog(Cat(xref), xref);
            Assert.Empty(catalog.Destinations);
            Assert.Null(catalog.GetDestination("a"));
        }

        [Theory]
        [InlineData("XYZ", 2, true)]
        [InlineData("XYZ", 3, true)]
        [InlineData("XYZ", 1, false)]
        [InlineData("XYZ", 4, false)]
        [InlineData("Fit", 0, true)]
        [InlineData("Fit", 1, false)]
        [InlineData("FitH", 1, true)]
        [InlineData("FitH", 2, false)]
        [InlineData("FitR", 4, true)]
        [InlineData("FitR", 3, false)]
        [InlineData("Bogus", 0, false)]
        public void ExplicitDestValidation(string type, int argCount, bool valid)
        {
            var dest = L(0, N(type));
            for (int i = 0; i < argCount; i++) dest.Add(i);
            Assert.Equal(valid, DocumentUtils.IsValidExplicitDest(dest));
        }

        [Fact]
        public void ExplicitDestEdgeCases()
        {
            Assert.False(DocumentUtils.IsValidExplicitDest(null));
            Assert.False(DocumentUtils.IsValidExplicitDest(L(0)));
            Assert.False(DocumentUtils.IsValidExplicitDest(L("p", N("Fit"))));
            Assert.False(DocumentUtils.IsValidExplicitDest(L(0.5, N("Fit"))));
            Assert.True(DocumentUtils.IsValidExplicitDest(L(Ref.Get(5, 0), N("FitH"), null)));
            Assert.False(DocumentUtils.IsValidExplicitDest(L(0, N("FitR"), 1, 2, 3, null)));
            Assert.False(DocumentUtils.IsValidExplicitDest(L(0, N("XYZ"), "a", 1)));
        }
    }
}
