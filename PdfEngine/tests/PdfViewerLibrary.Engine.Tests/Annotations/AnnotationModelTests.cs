// Original tests (Apache-2.0) porting the expectations of pdf.js test/unit/annotation_spec.js: AnnotationFactory ids,
// Annotation flags / rectangle / colours / contents, AnnotationBorderStyle, and the appearance selection.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Annotations
{
    public class AnnotationModelTests
    {
        private static Page MakePage(FakeXRef xref, params object[] annots)
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            var catalog = new Catalog(xref.D("Type", N("Catalog"), "Pages", pagesRef), xref);
            return new Page(catalog, xref.D("Type", N("Page"), "Annots", new List<object>(annots)), null, 0);
        }

        private static Annotation Make(FakeXRef xref, params object[] kv)
        {
            Dict d = xref.D("Type", N("Annot"), "Subtype", N("Square"), "Rect", L(10, 20, 110, 40));
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            IList<Annotation> annots = MakePage(xref, d).GetAnnotations();
            Assert.Single(annots);
            return annots[0];
        }

        private static Annotation Make(params object[] kv)
        {
            return Make(new FakeXRef(), kv);
        }

        [Fact]
        public void NonViewablePopupInheritsFlagsFromViewableParent()
        {
            var xref = new FakeXRef();
            Dict parent = xref.D("Type", N("Annot"), "Subtype", N("Text"), "Rect", L(0, 0, 10, 10), "F", 4);
            Annotation popup = Make(xref, "Subtype", N("Popup"), "F", 32, "Parent", parent);
            Assert.Equal(4, popup.Flags);
            Assert.True(popup.Viewable);
            Assert.True(popup.Printable);
        }

        [Fact]
        public void PopupKeepsItsFlagsWhenParentIsNotViewable()
        {
            var xref = new FakeXRef();
            Dict parent = xref.D("Type", N("Annot"), "Subtype", N("Text"), "Rect", L(0, 0, 10, 10), "F", 32);
            Annotation popup = Make(xref, "Subtype", N("Popup"), "F", 32, "Parent", parent);
            Assert.Equal(32, popup.Flags);
            Assert.False(popup.Viewable);
        }

        [Fact]
        public void FlagsAbove32BitsAreNotTreatedAsAbsent()
        {
            Annotation a = Make("F", 4294967296.0);
            Assert.Equal(0, a.Flags);
            Assert.True(a.Viewable);
            Assert.False(a.Printable);
        }

        // ---- AnnotationFactory ----

        [Fact]
        public void IdIsTheReferenceString()
        {
            var xref = new FakeXRef();
            Ref r = xref.Add(10, xref.D("Type", N("Annot"), "Subtype", N("Link")));
            Annotation a = MakePage(xref, r).GetAnnotations()[0];
            Assert.Equal("Link", a.Subtype);
            Assert.Equal("10R", a.Id);
            Assert.Same(r, a.Ref);
        }

        [Fact]
        public void InlinedDictionariesGetFallbackIds()
        {
            var xref = new FakeXRef();
            Dict inline1 = xref.D("Type", N("Annot"), "Subtype", N("Link"));
            Dict inline2 = xref.D("Type", N("Annot"), "Subtype", N("Link"));
            Ref r = xref.Add(30, xref.D("Type", N("Annot"), "Subtype", N("Link")));
            IList<Annotation> annots = MakePage(xref, inline1, r, inline2).GetAnnotations();
            Assert.Equal(new[] { "annot_p0_1", "30R", "annot_p0_2" }, new[] { annots[0].Id, annots[1].Id, annots[2].Id });
            Assert.Null(annots[0].Ref);
        }

        [Fact]
        public void MissingSubtypeGivesABaseAnnotationWithoutSubtype()
        {
            var xref = new FakeXRef();
            Ref r = xref.Add(1, xref.D("Type", N("Annot")));
            Annotation a = MakePage(xref, r).GetAnnotations()[0];
            Assert.Null(a.Subtype);
        }

        [Fact]
        public void EntriesThatAreNotDictionariesAreSkippedAndTheListIsCached()
        {
            var xref = new FakeXRef();
            Ref good = xref.Add(5, xref.D("Subtype", N("Square")));
            Page page = MakePage(xref, 42, Ref.Get(7, 0), "text", good);
            IList<Annotation> first = page.GetAnnotations();
            Assert.Single(first);
            Assert.Equal("5R", first[0].Id);
            Assert.Same(first, page.GetAnnotations());
        }

        [Fact]
        public void GetLinksStillOnlyReturnsLinks()
        {
            var xref = new FakeXRef();
            Page page = MakePage(xref, xref.D("Subtype", N("Link"), "Rect", L(1, 2, 3, 4), "Dest", N("d")), xref.D("Subtype", N("Square")));
            Assert.Single(page.GetLinks());
            Assert.Equal(2, page.GetAnnotations().Count);
        }

        // ---- Annotation ----

        [Fact]
        public void ContentsTitleNameAndModificationDate()
        {
            Annotation a = Make("Contents", "Foo bar baz", "T", "Title", "NM", "id-1", "M", "D:20190422");
            Assert.Equal("Foo bar baz", a.Contents);
            Assert.Equal("Title", a.Title);
            Assert.Equal("id-1", a.AnnotationName);
            Assert.Equal("D:20190422", a.ModificationDate);
        }

        [Fact]
        public void InvalidContentsAndDateAreEmptyAndNull()
        {
            Annotation a = Make("Contents", 5, "M", 7);
            Assert.Equal("", a.Contents);
            Assert.Equal("", a.Title);
            Assert.Null(a.ModificationDate);
            Assert.Null(a.AnnotationName);
        }

        [Fact]
        public void ContentsAreDecodedAsPdfDocEncodingOrUtf16()
        {
            Assert.Equal("\u00e9", Make("Contents", "\u00fe\u00ff\u0000\u00e9").Contents);
        }

        [Fact]
        public void FlagsAreReadFromF()
        {
            Annotation a = Make("Subtype", N("Foo"), "F", 13);
            Assert.True(a.HasFlag(AnnotationFlag.Invisible));
            Assert.True(a.HasFlag(AnnotationFlag.NoZoom));
            Assert.True(a.HasFlag(AnnotationFlag.Print));
            Assert.False(a.HasFlag(AnnotationFlag.ReadOnly));
            Assert.False(a.HasFlag(AnnotationFlag.Hidden));
            Assert.True(a.NoZoom);
            Assert.False(a.NoRotate);
        }

        [Fact]
        public void InvisibleFlagIsDroppedOnlyForKnownSubtypes()
        {
            Assert.Equal(12, Make("Subtype", N("Square"), "F", 13).Flags);
            Assert.Equal(13, Make("Subtype", N("Mystery"), "F", 13).Flags);
        }

        [Theory]
        [InlineData(-3)]
        [InlineData(0)]
        public void NonPositiveFlagsAreZero(int f)
        {
            Assert.Equal(0, Make("F", f).Flags);
        }

        [Fact]
        public void NonIntegerFlagsAreZero()
        {
            Assert.Equal(0, Make("F", 2.5).Flags);
            Assert.Equal(0, Make("F", N("x")).Flags);
        }

        [Fact]
        public void IsViewableAndNotPrintableByDefault()
        {
            Annotation a = Make();
            Assert.True(a.Viewable);
            Assert.False(a.Printable);
            Assert.True(a.MustBeViewed());
            Assert.False(a.MustBePrinted());
        }

        [Fact]
        public void FlagsDecideViewableAndPrintable()
        {
            // Invisible on an unknown type, NoView, Hidden: not viewed. Hidden cancels Print.
            Assert.False(Make("Subtype", N("Mystery"), "F", 1).MustBeViewed());
            Assert.False(Make("F", 32).MustBeViewed());
            Assert.False(Make("F", 2).MustBeViewed());
            Assert.True(Make("F", 4).MustBePrinted());
            Assert.False(Make("F", 6).MustBePrinted());
            Assert.False(Make("Subtype", N("Mystery"), "F", 5).MustBePrinted());
            Assert.True(Make("F", 4).MustBeViewed());
        }

        [Fact]
        public void WidgetsAreViewableUnlessHiddenOrNoView()
        {
            Assert.True(Make("Subtype", N("Widget"), "F", 1).MustBeViewed());
            Assert.False(Make("Subtype", N("Widget"), "F", 2).MustBeViewed());
            Assert.False(Make("Subtype", N("Widget"), "F", 32).MustBeViewed());
            Assert.True(Make("Subtype", N("Widget"), "F", 4).MustBePrinted());
        }

        [Fact]
        public void MarkupWithoutValidQuadPointsIsNeitherViewableNorPrintable()
        {
            Annotation none = Make("Subtype", N("Highlight"), "F", 4);
            Assert.False(none.Viewable);
            Assert.False(none.Printable);
            Annotation bad = Make("Subtype", N("Underline"), "QuadPoints", L(1, 2, 3));
            Assert.False(bad.Viewable);
            Annotation good = Make("Subtype", N("StrikeOut"), "F", 4, "QuadPoints", L(0, 1, 2, 1, 0, 0, 2, 0));
            Assert.True(good.Viewable);
            Assert.True(good.Printable);
        }

        [Fact]
        public void RectangleIsNormalisedAndInvalidBecomesZero()
        {
            Assert.Equal(new[] { 117, 694, 164.298, 720 }, Make("Rect", L(164.298, 720, 117, 694)).Rect);
            Assert.Equal(new double[] { 0, 0, 0, 0 }, Make("Rect", L(117, 694, 164.298)).Rect);
            Annotation a = Make("Rect", L(10, 20, 40, 60));
            Assert.Equal(30, a.Width);
            Assert.Equal(40, a.Height);
        }

        [Fact]
        public void ColorIsBlackWhenNotAnArray()
        {
            Assert.Equal(new byte[] { 0, 0, 0 }, Make("C", "red").Color);
            Assert.Equal(new byte[] { 0, 0, 0 }, Make().Color);
        }

        [Fact]
        public void EmptyColorArrayIsTransparent()
        {
            Assert.Null(Make("C", L()).Color);
        }

        [Fact]
        public void GrayRgbAndCmykColors()
        {
            Assert.Equal(new byte[] { 102, 102, 102 }, Make("C", L(0.4)).Color);
            Assert.Equal(new byte[] { 0, 0, 255 }, Make("C", L(0, 0, 1)).Color);
            Assert.Equal(new byte[] { 234, 59, 48 }, Make("C", L(0.1, 0.92, 0.84, 0.02)).Color);
        }

        [Fact]
        public void InvalidColorLengthIsBlack()
        {
            Assert.Equal(new byte[] { 0, 0, 0 }, Make("C", L(0.4, 0.6)).Color);
        }

        [Fact]
        public void MkGivesBorderBackgroundAndRotation()
        {
            var xref = new FakeXRef();
            Annotation a = Make(xref, "MK", xref.D("BC", L(1, 0, 0), "BG", L(0.5), "R", 450));
            Assert.Equal(new byte[] { 255, 0, 0 }, a.BorderColor);
            Assert.Equal(new byte[] { 128, 128, 128 }, a.BackgroundColor);
            Assert.Equal(90, a.Rotation);
        }

        [Fact]
        public void WithoutMkColorsAreNullAndRotationComesFromRotate()
        {
            Annotation a = Make("Rotate", -90);
            Assert.Null(a.BorderColor);
            Assert.Null(a.BackgroundColor);
            Assert.Equal(270, a.Rotation);
            Assert.Equal(0, Make("Rotate", 45).Rotation);
        }

        // ---- Border ----

        [Fact]
        public void NoBorderEntriesMeansNoBorder()
        {
            Assert.Equal(0, Make().BorderStyle.Width);
            Assert.True(NoBorderEntries(Make()));
            Assert.False(NoBorderEntries(Make("Border", L(0, 0, 1))));
            Assert.False(NoBorderEntries(Make("BS", new FakeXRef().D("W", 1))));
        }

        private static bool NoBorderEntries(Annotation a)
        {
            return (bool)typeof(Annotation).GetProperty("NoBorderEntries", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(a, null);
        }

        [Fact]
        public void BsDictionaryGivesWidthStyleAndDashes()
        {
            var xref = new FakeXRef();
            Annotation a = Make(xref, "BS", xref.D("W", 3, "S", N("D"), "D", L(2, 4)));
            Assert.Equal(3, a.BorderStyle.Width);
            Assert.Equal(AnnotationBorderStyleType.Dashed, a.BorderStyle.Style);
            Assert.Equal(new object[] { 2, 4 }, a.BorderStyle.DashArray);
        }

        [Fact]
        public void BorderArrayGivesRadiiAndWidth()
        {
            Annotation a = Make("Border", L(4, 5, 2));
            Assert.Equal(4, a.BorderStyle.HorizontalCornerRadius);
            Assert.Equal(5, a.BorderStyle.VerticalCornerRadius);
            Assert.Equal(2, a.BorderStyle.Width);
            Assert.Equal(0, Make("Border", L()).BorderStyle.Width);
            Annotation dashed = Make("Border", L(0, 0, 1, L(3, 1)));
            Assert.Equal(AnnotationBorderStyleType.Dashed, dashed.BorderStyle.Style);
        }

        [Fact]
        public void BorderWidthLargerThanHalfTheRectIsIgnored()
        {
            Assert.Equal(1, Make("Border", L(0, 0, 30)).BorderStyle.Width);
        }

        [Fact]
        public void BorderStyleSetters()
        {
            var w = new AnnotationBorderStyle();
            w.SetWidth(3, null);
            Assert.Equal(3, w.Width);
            w.SetWidth(2.5, null);
            Assert.Equal(2.5, w.Width);
            var bad = new AnnotationBorderStyle();
            bad.SetWidth("three", null);
            Assert.Equal(1, bad.Width);
            foreach (string n in new[] { "0", "5" })
            {
                var z = new AnnotationBorderStyle();
                z.SetWidth(N(n), null);
                Assert.Equal(0, z.Width);
            }
            var s = new AnnotationBorderStyle();
            s.SetStyle(N("D"));
            Assert.Equal(AnnotationBorderStyleType.Dashed, s.Style);
            var s2 = new AnnotationBorderStyle();
            s2.SetStyle("Dashed");
            Assert.Equal(AnnotationBorderStyleType.Solid, s2.Style);
            var d = new AnnotationBorderStyle();
            d.SetDashArray(L(1, 2, 3), false);
            Assert.Equal(new object[] { 1, 2, 3 }, d.DashArray);
            var allZero = new AnnotationBorderStyle();
            allZero.SetDashArray(L(0, 0), false);
            Assert.Equal(new object[] { 3 }, allZero.DashArray);
            Assert.Equal(0, allZero.Width);
            var empty = new AnnotationBorderStyle();
            empty.SetWidth(3, null);
            empty.SetDashArray(L(), false);
            Assert.Equal(3, empty.Width);
            Assert.Empty(empty.DashArray);
            var r = new AnnotationBorderStyle();
            r.SetHorizontalCornerRadius(3);
            r.SetVerticalCornerRadius("three");
            Assert.Equal(3, r.HorizontalCornerRadius);
            Assert.Equal(0, r.VerticalCornerRadius);
        }

        // ---- Appearance selection ----

        [Fact]
        public void NoAppearanceWithoutAp()
        {
            Assert.Null(Make().Appearance);
            Assert.False(Make().HasAppearance);
        }

        [Fact]
        public void AppearanceStateDictionaryIsSelectedWithAs()
        {
            // Dict-backed fake streams are not BaseStreams, so use real parsed documents.
            byte[] pdf = AnnotationTestPdf.Build("", "", new[]
            {
                "/Subtype /Widget /Rect [0 0 10 10] /AP << /N << /On 10 0 R /Off 11 0 R >> >> /AS /On",
                "/Subtype /Widget /Rect [0 0 10 10] /AP << /N << /On 10 0 R /Off 11 0 R >> >> /AS /Off",
                "/Subtype /Widget /Rect [0 0 10 10] /AP << /N << /On 10 0 R /Off 11 0 R >> >>",
                "/Subtype /Widget /Rect [0 0 10 10] /AP << /N << /On 10 0 R /Off 11 0 R >> >> /AS /Missing",
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >> /AS /Off",
                "/Subtype /Square /Rect [0 0 10 10] /AP << /D 10 0 R >>",
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 5 >>",
            }, AnnotationTestPdf.Form("/BBox [0 0 1 1]", "0 g"), AnnotationTestPdf.Form("/BBox [0 0 2 2]", "1 g"));
            IList<Annotation> a = PdfFile.Open(pdf).Catalog.GetPage(0).GetAnnotations();
            Assert.Equal(7, a.Count);
            // Widgets (the first four) are ordered after the other annotations.
            Assert.Equal("10R", a[3].Appearance.Dict.ObjId);
            Assert.Equal("11R", a[4].Appearance.Dict.ObjId);
            Assert.Null(a[5].Appearance);
            Assert.Null(a[6].Appearance);
            Assert.Equal("10R", a[0].Appearance.Dict.ObjId);
            Assert.Null(a[1].Appearance);
            Assert.Null(a[2].Appearance);
        }

        // ---- getTransformMatrix ----

        [Fact]
        public void TransformMapsTheTransformedBBoxOntoTheRect()
        {
            Assert.Equal(new double[] { 2, 0, 0, 3, 100, 200 },
                Annotation.GetTransformMatrix(new double[] { 100, 200, 120, 230 }, new double[] { 0, 0, 10, 10 }, new double[] { 1, 0, 0, 1, 0, 0 }));
            // The matrix [2 0 0 1 5 5] turns the bbox [0 0 10 10] into [5 5 25 15].
            Assert.Equal(new double[] { 2, 0, 0, 2, 30, 30 },
                Annotation.GetTransformMatrix(new double[] { 40, 40, 80, 60 }, new double[] { 0, 0, 10, 10 }, new double[] { 2, 0, 0, 1, 5, 5 }));
            // A quarter turn: bbox [0 0 10 20] becomes [-20 0 0 10].
            Assert.Equal(new double[] { 1, 0, 0, 2, 40, 5 },
                Annotation.GetTransformMatrix(new double[] { 20, 5, 40, 25 }, new double[] { 0, 0, 10, 20 }, new double[] { 0, 1, -1, 0, 0, 0 }));
        }

        [Fact]
        public void EmptyBBoxJustTranslatesToTheRect()
        {
            Assert.Equal(new double[] { 1, 0, 0, 1, 7, 9 },
                Annotation.GetTransformMatrix(new double[] { 7, 9, 50, 60 }, new double[] { 0, 0, 0, 0 }, new double[] { 1, 0, 0, 1, 0, 0 }));
        }
    }
}
