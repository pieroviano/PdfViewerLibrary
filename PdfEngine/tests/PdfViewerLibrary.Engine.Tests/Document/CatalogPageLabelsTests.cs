using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class CatalogPageLabelsTests
    {
        private static Catalog Make(FakeXRef xref, int numPages, object pageLabels)
        {
            Ref pages = xref.Add(900, xref.D("Type", N("Pages"), "Count", numPages, "Kids", L()));
            var cat = xref.D("Type", N("Catalog"), "Pages", pages);
            if (pageLabels != null) cat.Set("PageLabels", pageLabels);
            return new Catalog(cat, xref);
        }

        [Fact]
        public void NoPageLabelsGivesNull()
        {
            Assert.Null(Make(new FakeXRef(), 3, null).PageLabels);
        }

        [Fact]
        public void RomanThenDecimalWithPrefixAndStart()
        {
            var xref = new FakeXRef();
            var tree = xref.D("Nums", L(
                0, xref.D("S", N("r")),
                2, xref.D("S", N("D"), "St", 5),
                4, xref.D("S", N("D"), "P", "App-", "St", 1),
                5, xref.D("P", "NoStyle-")));
            string[] labels = Make(xref, 7, tree).PageLabels;
            Assert.Equal(new[] { "i", "ii", "5", "6", "App-1", "NoStyle-", "NoStyle-" }, labels);
        }

        [Fact]
        public void UpperRomanAndLetters()
        {
            var xref = new FakeXRef();
            var tree = xref.D("Nums", L(0, xref.D("S", N("R"), "St", 1994), 3, xref.D("S", N("A")), 30, xref.D("S", N("a"), "St", 27)));
            string[] labels = Make(xref, 33, tree).PageLabels;
            Assert.Equal("MCMXCIV", labels[0]);
            Assert.Equal("MCMXCV", labels[1]);
            Assert.Equal("A", labels[3]);
            Assert.Equal("Z", labels[28]);
            Assert.Equal("AA", labels[29]);
            Assert.Equal("aa", labels[30]);
            Assert.Equal("bb", labels[31]);
        }

        [Fact]
        public void UsesNumberTreeWithKidsAndLimits()
        {
            var xref = new FakeXRef();
            Ref k1 = xref.Add(1, xref.D("Limits", L(0, 1), "Nums", L(0, xref.D("S", N("D"), "P", "a"))));
            Ref k2 = xref.Add(2, xref.D("Limits", L(2, 3), "Nums", L(2, xref.D("S", N("D"), "P", "b"))));
            string[] labels = Make(xref, 4, xref.D("Kids", L(k1, k2))).PageLabels;
            Assert.Equal(new[] { "a1", "a2", "b1", "b2" }, labels);
        }

        [Fact]
        public void PrefixIsDecodedAsTextString()
        {
            var xref = new FakeXRef();
            var tree = xref.D("Nums", L(0, xref.D("S", N("D"), "P", "\u00FE\u00FF\u0000\u00E9\u0000-")));
            Assert.Equal(new[] { "\u00E9-1" }, Make(xref, 1, tree).PageLabels);
        }

        [Fact]
        public void LabelDictionaryResolvedThroughRef()
        {
            var xref = new FakeXRef();
            Ref label = xref.Add(5, xref.D("Type", N("PageLabel"), "S", N("D")));
            var tree = xref.D("Nums", L(0, label));
            Assert.Equal(new[] { "1", "2" }, Make(xref, 2, tree).PageLabels);
        }

        [Theory]
        [InlineData("notdict")]
        [InlineData("badtype")]
        [InlineData("badstyle")]
        [InlineData("unknownstyle")]
        [InlineData("badprefix")]
        [InlineData("badstart")]
        [InlineData("zerostart")]
        public void InvalidLabelDictionariesGiveNull(string kind)
        {
            var xref = new FakeXRef();
            object label;
            switch (kind)
            {
                case "notdict": label = 5; break;
                case "badtype": label = xref.D("Type", N("Other")); break;
                case "badstyle": label = xref.D("S", "D"); break;
                case "unknownstyle": label = xref.D("S", N("Q")); break;
                case "badprefix": label = xref.D("P", N("x")); break;
                case "badstart": label = xref.D("St", 1.5); break;
                default: label = xref.D("St", 0); break;
            }
            Assert.Null(Make(xref, 2, xref.D("Nums", L(0, label))).PageLabels);
        }

        [Fact]
        public void RomanNumerals()
        {
            Assert.Equal("I", DocumentUtils.ToRomanNumerals(1));
            Assert.Equal("IV", DocumentUtils.ToRomanNumerals(4));
            Assert.Equal("xlii", DocumentUtils.ToRomanNumerals(42, true));
            Assert.Equal("MMMCMXCIX", DocumentUtils.ToRomanNumerals(3999));
            Assert.Equal("MMMMM", DocumentUtils.ToRomanNumerals(5000));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => DocumentUtils.ToRomanNumerals(0));
        }
    }
}
