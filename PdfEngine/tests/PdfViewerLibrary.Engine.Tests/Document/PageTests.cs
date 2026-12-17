using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class PageTests
    {
        private static Page MakePage(FakeXRef xref, Dict pageDict, Dict parent = null)
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            var catalog = new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef), xref);
            if (parent != null) pageDict.Set("Parent", xref.Add(901, parent));
            return new Page(catalog, pageDict, null, 0);
        }

        [Fact]
        public void DefaultsWhenNothingIsSpecified()
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("Type", N("Page")));
            Assert.Equal(new double[] { 0, 0, 612, 792 }, page.MediaBox);
            Assert.Same(page.MediaBox, page.CropBox);
            Assert.Equal(page.MediaBox, page.View);
            Assert.Equal(0, page.Rotate);
            Assert.Equal(1.0, page.UserUnit);
            Assert.Empty(page.Annotations);
            Assert.Same(Dict.Empty, page.Resources);
        }

        [Fact]
        public void MediaBoxIsNormalised()
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("MediaBox", L(500, 700, 10, 20.5)));
            Assert.Equal(new[] { 10, 20.5, 500, 700 }, page.MediaBox);
        }

        [Fact]
        public void MediaBoxInheritedFromParent()
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("Type", N("Page")), xref.D("MediaBox", L(0, 0, 100, 200), "Rotate", 90));
            Assert.Equal(new double[] { 0, 0, 100, 200 }, page.MediaBox);
            Assert.Equal(90, page.Rotate);
        }

        [Fact]
        public void ChildOverridesParent()
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("MediaBox", L(0, 0, 50, 60), "Rotate", 180), xref.D("MediaBox", L(0, 0, 100, 200), "Rotate", 90));
            Assert.Equal(new double[] { 0, 0, 50, 60 }, page.MediaBox);
            Assert.Equal(180, page.Rotate);
        }

        [Fact]
        public void BoxArrayElementsAreResolved()
        {
            var xref = new FakeXRef();
            Ref w = xref.Add(50, 300);
            Page page = MakePage(xref, xref.D("MediaBox", L(0, 0, w, 400)));
            Assert.Equal(new double[] { 0, 0, 300, 400 }, page.MediaBox);
        }

        [Theory]
        [InlineData(0, 0, 0, 100)]       // empty width
        [InlineData(0, 0, 100, 0)]       // empty height
        [InlineData(5, 5, 5, 5)]
        public void EmptyMediaBoxFallsBackToLetter(double a, double b, double c, double d)
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("MediaBox", L(a == 0 ? 0 : (object)(int)a, (int)b, (int)c, (int)d)));
            Assert.Equal(new double[] { 0, 0, 612, 792 }, page.MediaBox);
        }

        [Fact]
        public void InvalidMediaBoxesFallBackToLetter()
        {
            var xref = new FakeXRef();
            Assert.Equal(612, MakePage(xref, xref.D("MediaBox", L(0, 0, 10))).MediaBox[2]);
            Assert.Equal(612, MakePage(xref, xref.D("MediaBox", L(0, 0, "a", 10))).MediaBox[2]);
            Assert.Equal(612, MakePage(xref, xref.D("MediaBox", 5)).MediaBox[2]);
        }

        [Fact]
        public void CropBoxFallsBackToMediaBox()
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("MediaBox", L(0, 0, 100, 100), "CropBox", L(0, 0, 0, 0)));
            Assert.Same(page.MediaBox, page.CropBox);
        }

        [Fact]
        public void ViewIsCropBoxClippedToMediaBox()
        {
            var xref = new FakeXRef();
            Page inside = MakePage(xref, xref.D("MediaBox", L(0, 0, 100, 100), "CropBox", L(10, 10, 50, 60)));
            Assert.Equal(new double[] { 10, 10, 50, 60 }, inside.View);

            Page overlapping = MakePage(xref, xref.D("MediaBox", L(0, 0, 100, 100), "CropBox", L(-20, 50, 40, 150)));
            Assert.Equal(new double[] { 0, 50, 40, 100 }, overlapping.View);

            Page disjoint = MakePage(xref, xref.D("MediaBox", L(0, 0, 100, 100), "CropBox", L(200, 200, 300, 300)));
            Assert.Equal(new double[] { 0, 0, 100, 100 }, disjoint.View);

            // Touching boxes intersect in a line, which is empty: media box again.
            Page touching = MakePage(xref, xref.D("MediaBox", L(0, 0, 100, 100), "CropBox", L(100, 0, 200, 100)));
            Assert.Equal(new double[] { 0, 0, 100, 100 }, touching.View);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(90, 90)]
        [InlineData(270, 270)]
        [InlineData(360, 0)]
        [InlineData(450, 90)]
        [InlineData(720, 0)]
        [InlineData(-90, 270)]
        [InlineData(-360, 0)]
        [InlineData(-450, 270)]
        [InlineData(45, 0)]
        [InlineData(100, 0)]
        public void RotateIsNormalised(int rotate, int expected)
        {
            var xref = new FakeXRef();
            Assert.Equal(expected, MakePage(xref, xref.D("Rotate", rotate)).Rotate);
        }

        [Fact]
        public void RotateEdgeCases()
        {
            var xref = new FakeXRef();
            Assert.Equal(90, MakePage(xref, xref.D("Rotate", 90.0)).Rotate);
            Assert.Equal(0, MakePage(xref, xref.D("Rotate", 90.5)).Rotate);
            Assert.Equal(0, MakePage(xref, xref.D("Rotate", N("x"))).Rotate);
        }

        [Fact]
        public void UserUnit()
        {
            var xref = new FakeXRef();
            Assert.Equal(2.5, MakePage(xref, xref.D("UserUnit", 2.5)).UserUnit);
            Assert.Equal(3.0, MakePage(xref, xref.D("UserUnit", 3)).UserUnit);
            Assert.Equal(1.0, MakePage(xref, xref.D("UserUnit", 0)).UserUnit);
            Assert.Equal(1.0, MakePage(xref, xref.D("UserUnit", -2)).UserUnit);
            Assert.Equal(1.0, MakePage(xref, xref.D("UserUnit", "2")).UserUnit);
        }

        [Fact]
        public void ResourcesAreInheritedAndMerged()
        {
            var xref = new FakeXRef();
            var parent = xref.D("Resources", xref.D("Font", xref.D("F1", 1), "ProcSet", L(1)));
            var page = MakePage(xref, xref.D("Resources", xref.D("Font", xref.D("F2", 2))), parent);
            Dict res = page.Resources;
            Assert.NotNull(res.Get("ProcSet"));
            var font = (Dict)res.Get("Font");
            // Only top-level keys are merged (pdf.js Dict.merge without mergeSubDicts): the child's /Font wins.
            Assert.Null(font.Get("F1"));
            Assert.Equal(2, font.Get("F2"));
        }

        [Fact]
        public void InheritedPropertyStopsOnParentCycle()
        {
            var xref = new FakeXRef();
            Ref a = Ref.Get(1, 0), b = Ref.Get(2, 0);
            xref.Add(1, xref.D("Parent", b));
            xref.Add(2, xref.D("Parent", a));
            var dict = (Dict)xref.Fetch(a);
            Assert.Null(DocumentUtils.GetInheritableProperty(dict, "Missing"));
            Assert.Null(DocumentUtils.GetInheritableProperty(dict, "Missing", false, false));
        }

        [Fact]
        public void GetInheritablePropertyCollectsAllValues()
        {
            var xref = new FakeXRef();
            Ref parent = xref.Add(1, xref.D("K", "parent"));
            Dict child = xref.D("K", "child", "Parent", parent);
            xref.Add(2, child);
            var all = (List<object>)DocumentUtils.GetInheritableProperty(child, "K", false, false);
            Assert.Equal(new object[] { "child", "parent" }, all);
            Assert.Equal("child", DocumentUtils.GetInheritableProperty(child, "K"));
        }
    }
}
