using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class LinkAnnotationTests
    {
        private static Dict Link(FakeXRef xref, params object[] kv)
        {
            var d = xref.D("Type", N("Annot"), "Subtype", N("Link"), "Rect", L(10, 20, 110, 40));
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        private static List<LinkAnnotation> LinksOf(FakeXRef xref, string baseUrl, params object[] annots)
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            var catDict = xref.D("Type", N("Catalog"), "Pages", pagesRef);
            var catalog = new Catalog(catDict, xref, true, baseUrl);
            var pageDict = xref.D("Type", N("Page"), "Annots", new List<object>(annots));
            return new Page(catalog, pageDict, null, 0).GetLinks();
        }

        private static LinkTarget Single(FakeXRef xref, params object[] kv)
        {
            List<LinkAnnotation> links = LinksOf(xref, null, Link(xref, kv));
            Assert.Single(links);
            return links[0].Target;
        }

        [Fact]
        public void NoAnnotationsGivesNoLinks()
        {
            Assert.Empty(LinksOf(new FakeXRef(), null));
        }

        [Fact]
        public void RectIsNormalisedAndRefKept()
        {
            var xref = new FakeXRef();
            Ref r = xref.Add(20, Link(xref, "Rect", L(110, 40, 10, 20), "Dest", N("x")));
            List<LinkAnnotation> links = LinksOf(xref, null, r);
            Assert.Equal(new double[] { 10, 20, 110, 40 }, links[0].Rect);
            Assert.Same(r, links[0].Ref);
        }

        [Fact]
        public void InvalidRectBecomesZero()
        {
            var xref = new FakeXRef();
            Assert.Equal(new double[] { 0, 0, 0, 0 }, LinksOf(xref, null, Link(xref, "Rect", L(1, 2, 3)))[0].Rect);
        }

        [Fact]
        public void OnlyLinksAreReturned()
        {
            var xref = new FakeXRef();
            var text = xref.D("Subtype", N("Text"), "Rect", L(0, 0, 1, 1));
            var nosub = xref.D("Rect", L(0, 0, 1, 1));
            List<LinkAnnotation> links = LinksOf(xref, null, text, 7, nosub, Ref.Get(404, 0), Link(xref, "Dest", N("d")));
            Assert.Single(links);
            Assert.Equal("d", links[0].Target.Dest);
        }

        [Fact]
        public void NamedDestination()
        {
            Assert.Equal("chapter1", Single(new FakeXRef(), "Dest", Name.Get("chapter1")).Dest);
            var xref = new FakeXRef();
            Assert.Equal("chap\u00E9", Single(xref, "Dest", "chap\u00E9").Dest);
        }

        [Fact]
        public void ExplicitDestinationArray()
        {
            var xref = new FakeXRef();
            Ref page = Ref.Get(3, 0);
            LinkTarget t = Single(xref, "Dest", L(page, N("FitH"), 500));
            var dest = Assert.IsType<List<object>>(t.Dest);
            Assert.Same(page, dest[0]);
            Assert.Equal(500, dest[2]);
        }

        [Fact]
        public void InvalidExplicitDestinationIsDropped()
        {
            Assert.Null(Single(new FakeXRef(), "Dest", L(1, 2)).Dest);
        }

        [Fact]
        public void GoToAction()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoTo"), "D", L(0, N("XYZ"), 1, 2, 3)));
            Assert.NotNull(t.Dest);
            Assert.Null(t.Url);
            Assert.Null(t.Action);
        }

        [Fact]
        public void GoToActionWithNamedDest()
        {
            var xref = new FakeXRef();
            Assert.Equal("target", Single(xref, "A", xref.D("S", N("GoTo"), "D", "target")).Dest);
        }

        [Fact]
        public void UriAction()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("URI"), "URI", "https://example.org/path?q=1"));
            Assert.Equal("https://example.org/path?q=1", t.Url);
            Assert.Equal("https://example.org/path?q=1", t.UnsafeUrl);
        }

        [Fact]
        public void UriActionMailto()
        {
            var xref = new FakeXRef();
            Assert.Equal("mailto:someone@example.org", Single(xref, "A", xref.D("S", N("URI"), "URI", "mailto:someone@example.org")).Url);
        }

        [Fact]
        public void UriActionWithWwwGetsDefaultProtocol()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("URI"), "URI", "www.example.org/x"));
            Assert.Equal("http://www.example.org/x", t.Url);
            Assert.Equal("www.example.org/x", t.UnsafeUrl);
        }

        [Fact]
        public void UriActionWithDisallowedProtocolKeepsOnlyUnsafeUrl()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("URI"), "URI", "javascript:alert(1)"));
            Assert.Null(t.Url);
            Assert.Equal("javascript:alert(1)", t.UnsafeUrl);
        }

        [Fact]
        public void UriActionWithUtf8EncodedUrl()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("URI"), "URI", "http://example.org/\u00C3\u00A9"));
            Assert.NotNull(t.Url);
            Assert.Contains("%C3%A9", t.Url.ToUpperInvariant());
        }

        [Fact]
        public void UriActionRelativeUsesBaseUrl()
        {
            var xref = new FakeXRef();
            List<LinkAnnotation> links = LinksOf(xref, "http://example.org/docs/", Link(xref, "A", xref.D("S", N("URI"), "URI", "other/page.html")));
            Assert.Equal("http://example.org/docs/other/page.html", links[0].Target.Url);
            Assert.Equal("other/page.html", links[0].Target.UnsafeUrl);
        }

        [Fact]
        public void UriActionRelativeWithoutBaseHasNoUrl()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("URI"), "URI", "other/page.html"));
            Assert.Null(t.Url);
            Assert.Equal("other/page.html", t.UnsafeUrl);
        }

        [Fact]
        public void UriActionWithNameValue()
        {
            var xref = new FakeXRef();
            Assert.Equal("/relative", Single(xref, "A", xref.D("S", N("URI"), "URI", N("relative"))).UnsafeUrl);
        }

        [Fact]
        public void CatalogUriBaseIsUsed()
        {
            var xref = new FakeXRef();
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            var catDict = xref.D("Pages", pagesRef, "URI", xref.D("Base", "http://base.example/dir/"));
            var catalog = new Catalog(catDict, xref);
            Assert.Equal("http://base.example/dir/", catalog.BaseUrl);
            var pageDict = xref.D("Annots", L(Link(xref, "A", xref.D("S", N("URI"), "URI", "x.html"))));
            Assert.Equal("http://base.example/dir/x.html", new Page(catalog, pageDict, null, 0).GetLinks()[0].Target.Url);
        }

        [Fact]
        public void GoToRAction()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoToR"), "F", "http://example.org/other.pdf", "D", "chapter2", "NewWindow", true));
            Assert.Equal("http://example.org/other.pdf#chapter2", t.Url);
            Assert.Equal("http://example.org/other.pdf#chapter2", t.UnsafeUrl);
            Assert.True(t.NewWindow);
            Assert.Null(t.Dest);
        }

        [Fact]
        public void GoToRWithExplicitDestAndFileSpecDictionary()
        {
            var xref = new FakeXRef();
            var fileSpec = xref.D("Type", N("Filespec"), "F", "plain.pdf", "UF", "dir\\\\sub\\/file.pdf");
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoToR"), "F", fileSpec, "D", L(3, N("XYZ"), null, 20, null)));
            Assert.Equal("dir/sub/file.pdf#[3,{\"name\":\"XYZ\"},null,20,null]", t.UnsafeUrl);
            Assert.Null(t.NewWindow);
        }

        [Fact]
        public void GoToRReplacesExistingFragment()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoToR"), "F", "a.pdf#old", "D", "new"));
            Assert.Equal("a.pdf#new", t.UnsafeUrl);
        }

        [Fact]
        public void GoToRWithoutFileHasNothing()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoToR"), "D", "x"));
            Assert.Null(t.UnsafeUrl);
            Assert.Null(t.Dest);
        }

        [Fact]
        public void LaunchAction()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("Launch"), "F", "ftp://example.org/readme.txt", "NewWindow", false));
            Assert.Equal("ftp://example.org/readme.txt", t.Url);
            Assert.False(t.NewWindow.Value);
        }

        [Fact]
        public void NamedAction()
        {
            var xref = new FakeXRef();
            Assert.Equal("NextPage", Single(xref, "A", xref.D("S", N("Named"), "N", N("NextPage"))).Action);
            Assert.Null(Single(xref, "A", xref.D("S", N("Named"), "N", "NextPage")).Action);
        }

        [Fact]
        public void JavaScriptActionRecoversWhitelistedUrls()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("JavaScript"), "JS", "app.launchURL('http://example.org/x', true)"));
            Assert.Equal("http://example.org/x", t.Url);
            Assert.True(t.NewWindow.Value);

            t = Single(xref, "A", xref.D("S", N("JavaScript"), "JS", "window.open(\"http://example.org/y\")"));
            Assert.Equal("http://example.org/y", t.Url);
            Assert.False(t.NewWindow.Value);

            var stream = new StringStream("xfa.host.gotoURL('http://example.org/z')");
            t = Single(xref, "A", xref.D("S", N("JavaScript"), "JS", stream));
            Assert.Equal("http://example.org/z", t.Url);
        }

        [Fact]
        public void JavaScriptActionOtherwiseIgnored()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("JavaScript"), "JS", "app.alert('hi')"));
            Assert.Null(t.Url);
            Assert.Null(t.UnsafeUrl);
            Assert.Null(t.Dest);
        }

        [Fact]
        public void RecoverJsUrlFormats()
        {
            Assert.Equal("http://a/b", DocumentUtils.RecoverJsUrl("  window.open('http://a/b')").Url);
            Assert.Null(DocumentUtils.RecoverJsUrl("window.open('')"));
            Assert.Null(DocumentUtils.RecoverJsUrl("eval('http://a')"));
            Assert.False(DocumentUtils.RecoverJsUrl("window.open('http://a', true)").NewWindow);
            Assert.False(DocumentUtils.RecoverJsUrl("app.launchURL('http://a', false)").NewWindow);
            Assert.True(DocumentUtils.RecoverJsUrl("app.launchURL('http://a', true)").NewWindow);
            // The method name matches case-insensitively, but newWindow compares the exact spelling (as pdf.js).
            Assert.False(DocumentUtils.RecoverJsUrl("APP.LAUNCHURL('http://a', true)").NewWindow);
        }

        [Fact]
        public void SetOcgStateAndResetFormActions()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("SetOCGState"), "State", L(N("ON"), Ref.Get(5, 0), N("Toggle")), "PreserveRB", false));
            Assert.Equal(new[] { "ON", "5R", "Toggle" }, t.SetOcgState.State);
            Assert.False(t.SetOcgState.PreserveRB);

            t = Single(xref, "A", xref.D("S", N("SetOCGState"), "State", L(N("ON"), N("Bogus"))));
            Assert.Null(t.SetOcgState);

            t = Single(xref, "A", xref.D("S", N("ResetForm"), "Flags", 1, "Fields", L("f1", Ref.Get(9, 0))));
            Assert.False(t.ResetForm.Include);
            Assert.Equal(new[] { "f1" }, t.ResetForm.Fields);
            Assert.Equal(new[] { "9R" }, t.ResetForm.Refs);
        }

        [Fact]
        public void ActionWithoutTypeOrUnknownTypeYieldsNothing()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", "GoTo", "D", "x"), "Dest", N("ignored"));
            Assert.Null(t.Dest);
            t = Single(xref, "A", xref.D("S", N("Hide")));
            Assert.Null(t.Dest);
            Assert.Null(t.Url);
        }

        [Fact]
        public void ActionTakesPrecedenceOverDest()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoTo"), "D", "fromAction"), "Dest", N("fromDest"));
            Assert.Equal("fromAction", t.Dest);
        }

        [Fact]
        public void DestEntryHoldingAnActionDictionary()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "Dest", xref.D("S", N("URI"), "URI", "http://example.org/"));
            Assert.Equal("http://example.org/", t.Url);
        }

        [Fact]
        public void AdditionalActionsMouseUpAndMouseDown()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "AA", xref.D("U", xref.D("S", N("Named"), "N", N("PrevPage"))));
            Assert.Equal("PrevPage", t.Action);
            t = Single(xref, "AA", xref.D("D", xref.D("S", N("Named"), "N", N("LastPage")), "U", xref.D("S", N("Named"), "N", N("FirstPage"))));
            Assert.Equal("LastPage", t.Action);
        }

        [Fact]
        public void FileSpecFilenameOrder()
        {
            var xref = new FakeXRef();
            LinkTarget t = Single(xref, "A", xref.D("S", N("GoToR"), "F", xref.D("DOS", "dos.pdf", "Mac", "mac.pdf")));
            Assert.Equal("mac.pdf", t.UnsafeUrl);
        }

        [Fact]
        public void ParseDestDictionaryRejectsNull()
        {
            var t = new LinkTarget();
            Catalog.ParseDestDictionary(null, t);
            Assert.Null(t.Url);
        }
    }
}
