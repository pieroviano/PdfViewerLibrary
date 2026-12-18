// Tests of FontLoader (the font part of pdf.js' PartialEvaluator, project pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0) on synthetic font dictionaries, including the font case of
// test/unit/evaluator_spec.js.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    /// <summary>An xref that resolves references from a table of objects.</summary>
    internal sealed class TableXRef : IXRef
    {
        public readonly Dictionary<string, object> Objects = new Dictionary<string, object>();

        public object Fetch(Ref r, bool suppressEncryption = false)
        {
            object o;
            return Objects.TryGetValue(r.ToString(), out o) ? o : null;
        }

        public object FetchIfRef(object o)
        {
            var r = o as Ref;
            return r != null ? Fetch(r) : o;
        }

        public object PdfManager { get { return null; } }
    }

    public class FontLoaderTests
    {
        private static List<object> Arr(params object[] items) { return new List<object>(items); }

        private static Dict D(params object[] kv)
        {
            var d = new Dict();
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        private static Name N(string s) { return Name.Get(s); }

        private static Dict Resources(string fontName, Dict font)
        {
            return D("Font", D(fontName, font));
        }

        private static TranslatedFont Load(Dict font, FontLoader loader = null)
        {
            loader = loader ?? new FontLoader();
            return loader.LoadFont("F1", null, Resources("F1", font));
        }

        private static Font LoadFont(Dict font, FontLoader loader = null)
        {
            TranslatedFont t = Load(font, loader);
            var f = t.Font as Font;
            Assert.True(f != null, "expected a Font but got " + t.Font.GetType().Name + (t.Font is ErrorFont ? ": " + ((ErrorFont)t.Font).Error : ""));
            return f;
        }

        private static Dict Type1(string baseFont, params object[] extra)
        {
            Dict d = D("Type", N("Font"), "Subtype", N("Type1"), "BaseFont", N(baseFont));
            for (int i = 0; i < extra.Length; i += 2) d.Set((string)extra[i], extra[i + 1]);
            return d;
        }

        private static int FirstCodePoint(string s) { return char.ConvertToUtf32(s, 0); }

        #region Standard fonts (no descriptor)

        [Fact]
        public void Helvetica_UsesTheStandardFontMetricsAndEncoding()
        {
            Font font = LoadFont(Type1("Helvetica"));
            Assert.True(font.MissingFile);
            Assert.Equal("Helvetica", font.StandardFontName);
            Assert.False(font.IsSerifFont);
            Assert.False(font.IsMonospace);

            List<Glyph> glyphs = font.CharsToGlyphs("A i");
            Assert.Equal(new[] { 667.0, 278, 222 }, glyphs.Select(g => g.Width).ToArray());
            Assert.Equal(new[] { "A", " ", "i" }, glyphs.Select(g => g.Unicode).ToArray());
            Assert.Equal(new[] { "A", " ", "i" }, glyphs.Select(g => g.FontChar).ToArray());
            Assert.All(glyphs, g => Assert.True(g.IsInFont));
            Assert.Equal(new[] { false, true, false }, glyphs.Select(g => g.IsSpace).ToArray());
        }

        [Fact]
        public void TimesRomanIsSerifAndCourierIsMonospaceWithAFixedWidth()
        {
            Font times = LoadFont(Type1("Times-Roman"));
            Assert.True(times.IsSerifFont);
            Assert.Equal(722, times.CharsToGlyphs("A")[0].Width);

            Font courier = LoadFont(Type1("Courier-Bold"));
            Assert.True(courier.IsMonospace);
            Assert.True(courier.Bold);
            Assert.Equal(new[] { 600.0, 600 }, courier.CharsToGlyphs("Wi").Select(g => g.Width).ToArray());
        }

        [Fact]
        public void NameVariantsMapToTheStandardFonts()
        {
            Font font = LoadFont(Type1("Arial,Bold"));
            Assert.Equal("Helvetica-Bold", font.StandardFontName);
            Assert.True(font.Bold);
            Assert.Equal(722, font.CharsToGlyphs("A")[0].Width);

            Font italic = LoadFont(Type1("TimesNewRoman,Italic"));
            Assert.Equal("Times-Italic", italic.StandardFontName);
            Assert.True(italic.Italic);
        }

        [Fact]
        public void SymbolUsesTheSymbolEncodingEvenWithAWrongBaseEncoding()
        {
            Font font = LoadFont(Type1("Symbol", "Encoding", N("WinAnsiEncoding")));
            Assert.Equal(new[] { 0x3b1, 0x3b2 }, font.CharsToGlyphs("ab").Select(g => FirstCodePoint(g.FontChar)).ToArray());
        }

        [Fact]
        public void ZapfDingbatsMapsToTheDingbatsBlock()
        {
            Font font = LoadFont(Type1("ZapfDingbats"));
            Assert.Equal(new[] { 0x2701, 0x2702 }, font.CharsToGlyphs("!\"").Select(g => FirstCodePoint(g.FontChar)).ToArray());
        }

        #endregion

        #region Simple fonts with a descriptor

        private static Dict DescribedType1(string name, int flags, List<object> widths, int firstChar, params object[] extra)
        {
            Dict descriptor = D("Type", N("FontDescriptor"), "FontName", N(name), "Flags", flags, "MissingWidth", 321,
                "FontBBox", Arr(-10, -20, 1000, 900), "Ascent", 800, "Descent", -200, "CapHeight", 700, "ItalicAngle", -12);
            Dict d = D("Type", N("Font"), "Subtype", N("Type1"), "BaseFont", N(name), "FontDescriptor", descriptor,
                "FirstChar", firstChar, "LastChar", firstChar + widths.Count - 1, "Widths", widths);
            for (int i = 0; i < extra.Length; i += 2) d.Set((string)extra[i], extra[i + 1]);
            return d;
        }

        [Fact]
        public void WidthsAreReadFromFirstCharAndMissingWidth()
        {
            Font font = LoadFont(DescribedType1("Foo", 32, Arr(500, 510.5, 520), 65));
            Assert.True(font.MissingFile);
            Assert.Equal(321, font.DefaultWidth);
            Assert.Equal(new[] { 500.0, 510.5, 520, 321 }, font.CharsToGlyphs("ABCD").Select(g => g.Width).ToArray());
            Assert.Equal(0.8, font.Ascent, 10);
            Assert.Equal(-0.2, font.Descent, 10);
            Assert.Equal(new double[] { -10, -20, 1000, 900 }, font.BBox);
        }

        [Fact]
        public void IndirectWidthsAreResolvedThroughTheXRef()
        {
            var xref = new TableXRef();
            xref.Objects["7R"] = 444;
            Font font = LoadFont(DescribedType1("Foo", 32, Arr(Ref.Get(7, 0), 600), 65), new FontLoader(xref));
            Assert.Equal(new[] { 444.0, 600 }, font.CharsToGlyphs("AB").Select(g => g.Width).ToArray());
        }

        [Fact]
        public void DifferencesChangeTheUnicode()
        {
            Dict encoding = D("Type", N("Encoding"), "BaseEncoding", N("WinAnsiEncoding"),
                "Differences", Arr(65, N("B"), N("C"), 97, N("uni0044"), N("fi")));
            Font font = LoadFont(DescribedType1("Foo", 32, Arr(500), 65, "Encoding", encoding));
            Assert.Equal("WinAnsiEncoding", font.BaseEncodingName);
            Assert.Equal(new Dictionary<int, string> { { 65, "B" }, { 66, "C" }, { 97, "uni0044" }, { 98, "fi" } }, font.Differences);
            Assert.Equal(new[] { "B", "C", "D", "\ufb01" }, font.CharsToGlyphs("ABab").Select(g => g.Unicode).ToArray());
        }

        [Fact]
        public void UnknownBaseEncodingNamesAreIgnored()
        {
            Font font = LoadFont(Type1("Helvetica", "Encoding", N("PDFDocEncoding")));
            Assert.Null(font.BaseEncodingName);
        }

        [Fact]
        public void SerifIsDetectedFromTheFontName()
        {
            Assert.True(LoadFont(DescribedType1("ABCDEF+Times-Roman", 32, Arr(500), 65)).IsSerifFont);
            Assert.False(LoadFont(DescribedType1("Arial", 32, Arr(500), 65)).IsSerifFont);
        }

        #endregion

        #region ToUnicode

        private static BaseStream CMapStream(string body)
        {
            string text = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /Adobe-Identity-UCS def /CMapType 2 def\n"
                          + "1 begincodespacerange <00> <FF> endcodespacerange\n" + body + "\nendcmap CMapName currentdict /CMap defineresource pop end end";
            return new StringStream(text);
        }

        [Fact]
        public void ToUnicodeStreamBfCharAndBfRangeAreRead()
        {
            BaseStream cmap = CMapStream("2 beginbfchar <01> <0041> <02> <D83DDE02> endbfchar\n1 beginbfrange <10> <12> <0061> endbfrange");
            Font font = LoadFont(DescribedType1("Foo", 32, Arr(500), 1, "ToUnicode", cmap));
            Assert.Equal("A", font.CharsToGlyphs("\u0001")[0].Unicode);
            Assert.Equal("\U0001F602", font.CharsToGlyphs("\u0002")[0].Unicode);
            Assert.Equal(new[] { "a", "b", "c" }, font.CharsToGlyphs("\u0010\u0011\u0012").Select(g => g.Unicode).ToArray());
        }

        [Fact]
        public void ReadToUnicodeHandlesIdentityNamesAndMissingData()
        {
            var loader = new FontLoader();
            Assert.IsType<IdentityToUnicodeMap>(loader.ReadToUnicode(N("Identity-H")));
            Assert.Null(loader.ReadToUnicode(null));
        }

        #endregion

        #region Composite fonts

        private static Dict Type0(string baseFont, string encoding, Dict cidFont, params object[] extra)
        {
            Dict d = D("Type", N("Font"), "Subtype", N("Type0"), "BaseFont", N(baseFont), "Encoding", N(encoding), "DescendantFonts", Arr(cidFont));
            for (int i = 0; i < extra.Length; i += 2) d.Set((string)extra[i], extra[i + 1]);
            return d;
        }

        private static Dict CidFont(string name, string subtype, params object[] extra)
        {
            Dict descriptor = D("Type", N("FontDescriptor"), "FontName", N(name), "Flags", 4, "FontBBox", Arr(0, 0, 1000, 1000), "Ascent", 900, "Descent", -100);
            Dict d = D("Type", N("Font"), "Subtype", N(subtype), "BaseFont", N(name), "FontDescriptor", descriptor,
                "CIDSystemInfo", D("Registry", "Adobe", "Ordering", "Identity", "Supplement", 0));
            for (int i = 0; i < extra.Length; i += 2) d.Set((string)extra[i], extra[i + 1]);
            return d;
        }

        [Fact]
        public void CompositeWidthsFromWAndDW()
        {
            Dict cid = CidFont("Foo", "CIDFontType2", "DW", 500.2, "W", Arr(1, Arr(100, 200), 5, 7, 300, Ref.Get(9, 0), Arr(111)));
            var xref = new TableXRef();
            xref.Objects["9R"] = 20;
            Font font = LoadFont(Type0("Foo", "Identity-H", cid), new FontLoader(xref));
            Assert.True(font.Composite);
            Assert.Equal("Identity-H", font.CidEncoding);
            Assert.Equal(new Dictionary<int, double> { { 1, 100 }, { 2, 200 }, { 5, 300 }, { 6, 300 }, { 7, 300 }, { 20, 111 } }, font.Widths);
            Assert.Equal(new[] { 100.0, 300, font.DefaultWidth, 111 },
                font.CharsToGlyphs("\0\u0001\0\u0006\0\u0009\0\u0014").Select(g => g.Width).ToArray());
        }

        [Fact]
        public void VerticalFontReadsDW2AndW2()
        {
            Dict cid = CidFont("Foo", "CIDFontType2", "DW", 800, "DW2", Arr(900, -1100),
                "W2", Arr(10, Arr(-900, 450, 800, -950, 460, 810), 20, 22, -700, 350, 600));
            Font font = LoadFont(Type0("Foo", "Identity-V", cid));
            Assert.True(font.Vertical);
            Assert.Equal(new double[] { -1100, 400, 900 }, font.DefaultVMetrics);
            Assert.Equal(new double[] { -900, 450, 800 }, font.VMetrics[10]);
            Assert.Equal(new double[] { -950, 460, 810 }, font.VMetrics[11]);
            Assert.Equal(new double[] { -700, 350, 600 }, font.VMetrics[22]);
            Assert.Equal(new double[] { -700, 350, 600 }, font.CharsToGlyphs("\0\u0015")[0].VMetric);
            Assert.Equal(new double[] { -1100, 400, 900 }, font.CharsToGlyphs("\0\u0063")[0].VMetric);
        }

        [Fact]
        public void IdentityCompositeWithoutToUnicodeUsesAnIdentityMap()
        {
            Font font = LoadFont(Type0("Foo", "Identity-H", CidFont("Foo", "CIDFontType2")));
            Assert.IsType<IdentityToUnicodeMap>(font.ToUnicode);
            Assert.Equal("A", font.CharsToGlyphs("\0A")[0].Unicode);
        }

        [Fact]
        public void NamedCMapCompositeResolvesUnicodeThroughTheUcs2CMap()
        {
            Dict cid = CidFont("HeiseiMin-W3", "CIDFontType0");
            cid.Set("CIDSystemInfo", D("Registry", "Adobe", "Ordering", "Japan1", "Supplement", 2));
            Font font = LoadFont(Type0("HeiseiMin-W3", "90ms-RKSJ-H", cid));
            Assert.True(font.MissingFile);
            Glyph g = font.CharsToGlyphs("\u0082\u00a0")[0];
            Assert.Equal(0x82a0, g.OriginalCharCode);
            Assert.Equal("\u3042", g.Unicode);
        }

        [Fact]
        public void CompositeFontWithoutEncodingIsAnErrorFont()
        {
            Dict d = D("Type", N("Font"), "Subtype", N("Type0"), "BaseFont", N("Foo"), "DescendantFonts", Arr(CidFont("Foo", "CIDFontType2")));
            Assert.IsType<ErrorFont>(Load(d).Font);
        }

        #endregion

        #region preEvaluateFont and the font cache

        [Fact]
        public void PreEvaluateFontRejectsBadDictionaries()
        {
            var loader = new FontLoader();
            Assert.ThrowsAny<Exception>(() => loader.PreEvaluateFont(D("Subtype", N("Type0"))));
            Assert.ThrowsAny<Exception>(() => loader.PreEvaluateFont(D("Subtype", N("Type0"), "DescendantFonts", Arr(5))));
        }

        [Fact]
        public void PreEvaluateFontDefaultsFirstAndLastChar()
        {
            var loader = new FontLoader();
            PreEvaluatedFont simple = loader.PreEvaluateFont(Type1("Helvetica"));
            Assert.Equal(0, simple.FirstChar);
            Assert.Equal(0xff, simple.LastChar);
            Assert.False(simple.Composite);
            PreEvaluatedFont composite = loader.PreEvaluateFont(Type0("Foo", "Identity-H", CidFont("Foo", "CIDFontType2")));
            Assert.Equal(0xffff, composite.LastChar);
            Assert.True(composite.Composite);
            Assert.Equal("CIDFontType2", composite.Type);
        }

        [Fact]
        public void FontCacheReturnsTheSameFontForTheSameRef()
        {
            var xref = new TableXRef();
            xref.Objects["10R"] = Type1("Helvetica");
            var loader = new FontLoader(xref);
            TranslatedFont a = loader.LoadFont("F1", Ref.Get(10, 0), null);
            TranslatedFont b = loader.LoadFont("F9", Ref.Get(10, 0), null);
            Assert.Same(a, b);
            Assert.True(loader.FontCache.Has(Ref.Get(10, 0)));
            Assert.StartsWith("g_d0_f", a.LoadedName);
        }

        [Fact]
        public void FontCacheAliasesFontsWithTheSameDescriptorAndWidths()
        {
            Dict descriptor = D("Type", N("FontDescriptor"), "FontName", N("Foo"), "Flags", 32);
            Func<double, Dict> make = w => D("Type", N("Font"), "Subtype", N("Type1"), "BaseFont", N("Foo"), "FontDescriptor", descriptor,
                "FirstChar", 65, "LastChar", 65, "Widths", Arr(w));
            var xref = new TableXRef();
            xref.Objects["1R"] = make(500);
            xref.Objects["2R"] = make(500);
            xref.Objects["3R"] = make(600);
            var loader = new FontLoader(xref);
            TranslatedFont a = loader.LoadFont("F1", Ref.Get(1, 0), null);
            TranslatedFont b = loader.LoadFont("F2", Ref.Get(2, 0), null);
            TranslatedFont c = loader.LoadFont("F3", Ref.Get(3, 0), null);
            Assert.Same(a, b);
            Assert.NotSame(a, c);
            Assert.NotEqual(a.LoadedName, c.LoadedName);
        }

        [Fact]
        public void DictionaryFontsAreCachedByTheDictionary()
        {
            var loader = new FontLoader();
            Dict font = Type1("Helvetica");
            Assert.Same(loader.LoadFont("A", font, null), loader.LoadFont("B", font, null));
        }

        [Fact]
        public void MissingFontsShareTheFallbackDictionaryButNotTheLoadedName()
        {
            // pdf.js evaluator_spec: "should use distinct names for concurrently loaded fallback fonts".
            var loader = new FontLoader(new TableXRef());
            TranslatedFont font1 = loader.LoadFont(null, Ref.Get(10, 0), Dict.Empty);
            TranslatedFont font2 = loader.LoadFont(null, Ref.Get(11, 0), Dict.Empty);

            Assert.Same(font1.Dict, font2.Dict);
            Assert.Same(FontLoader.FallbackFontDict, font1.Dict);
            Assert.NotEqual(font1.LoadedName, font2.LoadedName);
            var f = Assert.IsType<Font>(font1.Font);
            Assert.Equal(667, f.CharsToGlyphs("A")[0].Width);
        }

        [Fact]
        public void MissingFontsAreErrorFontsWhenErrorsAreNotIgnored()
        {
            var loader = new FontLoader(new TableXRef(), new FontLoaderOptions { IgnoreErrors = false });
            TranslatedFont t = loader.LoadFont("F1", null, Resources("F2", Type1("Helvetica")));
            Assert.IsType<ErrorFont>(t.Font);
            Assert.Contains("F1", ((ErrorFont)t.Font).Error);
        }

        #endregion

        #region Type 3

        [Fact]
        public void Type3FontKeepsCharProcsResourcesAndFontMatrixAsData()
        {
            Dict charProcs = D("a", new StringStream("1000 0 0 0 750 750 d1 0 0 750 750 re f"), "b", new StringStream("500 0 d0"));
            Dict resources = D("ProcSet", Arr(N("PDF")));
            Dict font = D("Type", N("Font"), "Subtype", N("Type3"), "FontBBox", Arr(0, 0, 750, 750), "FontMatrix", Arr(0.001, 0, 0, 0.001, 0, 0),
                "CharProcs", charProcs, "Resources", resources,
                "Encoding", D("Type", N("Encoding"), "Differences", Arr(97, N("a"), N("b"))),
                "FirstChar", 97, "LastChar", 98, "Widths", Arr(1000, 500));
            TranslatedFont t = Load(font);
            var f = Assert.IsType<Font>(t.Font);
            Assert.True(f.IsType3Font);
            Assert.False(f.MissingFile);
            Assert.Equal(FontDataFormat.None, f.DataFormat);
            Assert.Same(charProcs, t.Type3Data.CharProcs);
            Assert.Same(resources, t.Type3Data.Resources);
            Assert.Equal(new[] { 0.001, 0, 0, 0.001, 0, 0 }, t.Type3Data.FontMatrix);
            Assert.Equal(new double[] { 0, 0, 750, 750 }, t.Type3Data.FontBBox);

            List<Glyph> glyphs = f.CharsToGlyphs("ab");
            Assert.Equal(new object[] { "a", "b" }, glyphs.Select(g => g.OperatorListId).ToArray());
            Assert.Equal(new[] { 1000.0, 500 }, glyphs.Select(g => g.Width).ToArray());
        }

        [Fact]
        public void Type3FontWithoutCharProcsIsAnErrorFont()
        {
            Dict font = D("Type", N("Font"), "Subtype", N("Type3"), "FontBBox", Arr(0, 0, 1, 1), "Encoding", D("Differences", Arr(1, N("a"))));
            Assert.IsType<ErrorFont>(Load(font).Font);
        }

        #endregion

        #region Base font metrics

        [Fact]
        public void BaseFontMetricsForStandardAndUnknownFonts()
        {
            var loader = new FontLoader();
            FontLoader.BaseFontMetrics courier = loader.GetBaseFontMetrics("Courier-Oblique");
            Assert.True(courier.Monospace);
            Assert.Equal(600, courier.DefaultWidth);

            Assert.False(loader.GetBaseFontMetrics("Arial").Monospace);
            Assert.Equal(667, loader.GetBaseFontMetrics("Arial").Widths["A"]);
        }

        [Fact]
        public void IsSerifFontUsesTheName()
        {
            var loader = new FontLoader();
            Assert.True(loader.IsSerifFont("Times-Bold"));
            Assert.False(loader.IsSerifFont("Helvetica-Bold"));
        }

        [Fact]
        public void BuildCharCodeToWidthUsesDifferencesBeforeTheEncoding()
        {
            var loader = new FontLoader();
            var p = new FontProperties
            {
                DefaultEncoding = Encodings.StandardEncoding,
                Differences = new Dictionary<int, string> { { 65, "i" } },
            };
            Dictionary<int, double> widths = loader.BuildCharCodeToWidth(loader.GetBaseFontMetrics("Helvetica").Widths, p);
            Assert.Equal(222, widths[65]);
            Assert.Equal(667, widths[66]);
            Assert.Equal(278, widths[32]);
        }

        #endregion
    }
}
