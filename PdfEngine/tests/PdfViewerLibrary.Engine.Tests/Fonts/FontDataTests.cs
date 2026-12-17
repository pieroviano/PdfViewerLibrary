// Test cases ported from pdf.js test/unit/encodings_spec.js (commit 79cabe36), Apache-2.0, Copyright Mozilla
// Foundation, plus spot checks of the generated tables (values taken from the pdf.js tables).
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class FontDataTests
    {
        [Theory]
        [InlineData("ExpertEncoding", 165)]
        [InlineData("MacExpertEncoding", 165)]
        [InlineData("MacRomanEncoding", 223)]
        [InlineData("StandardEncoding", 149)]
        [InlineData("SymbolSetEncoding", 189)]
        [InlineData("WinAnsiEncoding", 224)]
        [InlineData("ZapfDingbatsEncoding", 202)]
        public void GetEncoding_KnownNames_Return256Strings(string name, int assigned)
        {
            var encoding = Encodings.GetEncoding(name);
            Assert.NotNull(encoding);
            Assert.Equal(256, encoding.Length);
            Assert.All(encoding, Assert.NotNull);
            Assert.Equal(assigned, encoding.Count(s => s.Length > 0));
        }

        [Fact]
        public void GetEncoding_UnknownName_ReturnsNull()
        {
            Assert.Null(Encodings.GetEncoding("FooBarEncoding"));
            Assert.Null(Encodings.GetEncoding(null));
        }

        [Fact]
        public void Encodings_KnownEntries()
        {
            Assert.Equal("A", Encodings.StandardEncoding[65]);
            Assert.Equal("quoteright", Encodings.StandardEncoding[39]);
            Assert.Equal("quotesingle", Encodings.WinAnsiEncoding[39]);
            Assert.Equal("Euro", Encodings.WinAnsiEncoding[128]);
            Assert.Equal("bullet", Encodings.WinAnsiEncoding[149]);
            Assert.Equal("Adieresis", Encodings.MacRomanEncoding[128]);
            Assert.Equal("a1", Encodings.ZapfDingbatsEncoding[33]);
            Assert.Equal("alpha", Encodings.SymbolSetEncoding[97]);
            Assert.Equal("space", Encodings.ExpertEncoding[32]);
            Assert.Equal("", Encodings.ExpertEncoding[0]);
            Assert.Same(Encodings.WinAnsiEncoding, Encodings.GetEncoding("WinAnsiEncoding"));
        }

        [Fact]
        public void GlyphList_GeneratedTable_CountsAndEntries()
        {
            var g = GlyphList.GetGlyphsUnicode();
            Assert.Equal(4380, g.Count);
            Assert.Equal("A", g.Keys.First());
            Assert.Equal(0x41, g["A"]);
            Assert.Equal("wreathproduct", g.Keys.Last());
            Assert.Equal(8768, g["wreathproduct"]);
            Assert.Equal(0x410, g["afii10017"]);
            Assert.Equal(0x20ac, g["Euro"]);
            Assert.Equal(0xfb01, g["fi"]);
            Assert.False(g.ContainsKey("uni20AC"));
            Assert.Same(g, GlyphList.GetGlyphsUnicode());
        }

        [Fact]
        public void GlyphList_Dingbats_CountsAndEntries()
        {
            var d = GlyphList.GetDingbatsGlyphsUnicode();
            Assert.Equal(203, d.Count);
            Assert.Equal("space", d.Keys.First());
            Assert.Equal(32, d["space"]);
            Assert.Equal(".notdef", d.Keys.Last());
            Assert.Equal(0, d[".notdef"]);
            Assert.Equal(0x2701, d["a1"]);
            Assert.Equal(10174, d["a191"]);
        }

        [Fact]
        public void Metrics_StandardFontWidths()
        {
            int w;
            Assert.True(FontMetrics.TryGetGlyphWidth("Helvetica", "space", out w)); Assert.Equal(278, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Helvetica", "A", out w)); Assert.Equal(667, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Helvetica-Bold", "A", out w)); Assert.Equal(722, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Times-Roman", "A", out w)); Assert.Equal(722, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Times-Roman", "space", out w)); Assert.Equal(250, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Times-Bold", "W", out w)); Assert.Equal(1000, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Symbol", "alpha", out w)); Assert.Equal(631, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("ZapfDingbats", "a1", out w)); Assert.Equal(974, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Courier", "anything", out w)); Assert.Equal(600, w);
            Assert.True(FontMetrics.TryGetGlyphWidth("Courier-BoldOblique", null, out w)); Assert.Equal(600, w);
            Assert.False(FontMetrics.TryGetGlyphWidth("Helvetica", "nosuchglyph", out w));
            Assert.False(FontMetrics.TryGetGlyphWidth("Arial", "A", out w));
        }

        [Theory]
        [InlineData("Helvetica", 315, "space", 278, "Euro", 556)]
        [InlineData("Times-Roman", 315, "space", 250, "Euro", 500)]
        [InlineData("Symbol", 190, "space", 250, "apple", 790)]
        [InlineData("ZapfDingbats", 202, "space", 278, "a191", 918)]
        public void Metrics_TableShape(string font, int count, string first, int firstWidth, string last, int lastWidth)
        {
            var m = (Dictionary<string, int>)FontMetrics.GetMetrics()[font];
            Assert.Equal(count, m.Count);
            Assert.Equal(first, m.Keys.First());
            Assert.Equal(firstWidth, m[first]);
            Assert.Equal(last, m.Keys.Last());
            Assert.Equal(lastWidth, m[last]);
        }

        [Fact]
        public void Metrics_FixedPitchAndBasicMetrics()
        {
            var all = FontMetrics.GetMetrics();
            Assert.Equal(14, all.Count);
            foreach (var f in new[] { "Courier", "Courier-Bold", "Courier-Oblique", "Courier-BoldOblique" })
            {
                Assert.Equal(600, all[f]);
            }
            var basic = FontMetrics.GetFontBasicMetrics();
            Assert.Equal(14, basic.Count);
            Assert.Equal(718, basic["Helvetica"].Ascent);
            Assert.Equal(-207, basic["Helvetica"].Descent);
            Assert.Equal(718, basic["Helvetica"].CapHeight);
            Assert.Equal(523, basic["Helvetica"].XHeight);
            Assert.True(double.IsNaN(basic["Symbol"].Ascent));
            Assert.True(double.IsNaN(basic["ZapfDingbats"].XHeight));
        }

        [Fact]
        public void StandardFonts_Names()
        {
            Assert.Equal("Helvetica", StandardFonts.GetStandardFontName("Arial"));
            Assert.Equal("Helvetica-Bold", StandardFonts.GetStandardFontName("Arial,Bold"));
            Assert.Equal("Helvetica-Bold", StandardFonts.GetStandardFontName("Arial-BoldMT"));
            Assert.Equal("Times-BoldItalic", StandardFonts.GetStandardFontName("Times New Roman,BoldItalic"));
            Assert.Equal("Courier-Oblique", StandardFonts.GetStandardFontName("Courier_Italic"));
            Assert.Equal("Symbol", StandardFonts.GetStandardFontName("Symbol"));
            Assert.Null(StandardFonts.GetStandardFontName("Calibri"));
            Assert.Null(StandardFonts.GetStandardFontName("NoSuchFont"));
            Assert.Equal(72, StandardFonts.GetStdFontMap().Count);
            Assert.Equal(50, StandardFonts.GetNonStdFontMap().Count);
            Assert.Equal(134, StandardFonts.GetSerifFonts().Count);
            Assert.Equal(6, StandardFonts.GetSymbolsFonts().Count);
        }

        [Fact]
        public void StandardFonts_IsKnownFontName()
        {
            Assert.True(StandardFonts.IsKnownFontName("Arial"));
            Assert.True(StandardFonts.IsKnownFontName("Calibri-Bold"));       // non-standard map
            Assert.True(StandardFonts.IsKnownFontName("Baskerville"));       // serif list
            Assert.True(StandardFonts.IsKnownFontName("Wingdings-Regular"));  // symbols list
            Assert.False(StandardFonts.IsKnownFontName("NoSuchFont"));
        }

        [Fact]
        public void StandardFonts_GlyphMaps()
        {
            var std = StandardFonts.GetGlyphMapForStandardFonts();
            Assert.Equal(496, std.Count);
            Assert.Equal(10, std[2]);
            Assert.Equal(32, std[3]);
            Assert.Equal(894, std[30]);
            Assert.Equal(1103, std[633]);
            Assert.False(std.ContainsKey(155));
            Assert.Equal(75, StandardFonts.GetSupplementalGlyphMapForTrebuchetMS().Count);
            Assert.Equal(956, StandardFonts.GetSupplementalGlyphMapForTrebuchetMS()[151]);
            Assert.Equal(3, StandardFonts.GetSupplementalGlyphMapForArialBlack().Count);
            Assert.Equal(322, StandardFonts.GetSupplementalGlyphMapForArialBlack()[227]);
            Assert.Equal(117, StandardFonts.GetSupplementalGlyphMapForCalibri().Count);
            Assert.Equal(32, StandardFonts.GetSupplementalGlyphMapForCalibri()[1]);
            Assert.Equal(45, StandardFonts.GetSupplementalGlyphMapForCalibri()[1086]);
        }

        [Fact]
        public void StandardFonts_MacOrderedGlyphMap_FollowsGlyphOrdering()
        {
            var map = StandardFonts.GetGlyphMapForMacOrderedFonts();
            Assert.Equal(10, map[2]);
            Assert.Equal(0x20, map[3]);       // space
            Assert.Equal(0x41, map[36]);      // A
            Assert.Equal(0xc4, map[98]);      // Adieresis
            Assert.False(map.ContainsKey(0)); // .notdef is not mapped
            Assert.False(map.ContainsKey(1));
        }
    }
}
