// Test cases ported from pdf.js test/unit/unicode_spec.js (commit 79cabe36), Apache-2.0, Copyright Mozilla
// Foundation.
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class UnicodeTests
    {
        [Fact]
        public void MapSpecialUnicodeValues_NormalValuesUnchanged()
        {
            Assert.Equal(0x0041, Unicode.MapSpecialUnicodeValues(0x0041));
            Assert.Equal(0xfb01, Unicode.MapSpecialUnicodeValues(0xfb01));
            Assert.Equal(0xf5ff, Unicode.MapSpecialUnicodeValues(0xf5ff)); // just below the PUA window
        }

        [Fact]
        public void MapSpecialUnicodeValues_RemapsSpecialValues()
        {
            Assert.Equal(0x00a9, Unicode.MapSpecialUnicodeValues(0xf8e9)); // copyrightsans
            Assert.Equal(0x23aa, Unicode.MapSpecialUnicodeValues(0xf8f4)); // braceex
            Assert.Equal(0x0061, Unicode.MapSpecialUnicodeValues(0xf761)); // Asmall
            Assert.Equal(0, Unicode.MapSpecialUnicodeValues(0xffff));      // Specials block
            Assert.Equal(0, Unicode.MapSpecialUnicodeValues(0xfff0));
            Assert.Equal(0xfeff, Unicode.MapSpecialUnicodeValues(0xfeff));
            Assert.Equal(0x002d, Unicode.MapSpecialUnicodeValues(0x00ad)); // soft hyphen
            Assert.Equal(0xf8ff, Unicode.MapSpecialUnicodeValues(0xf8ff)); // PUA without a standard value
        }

        private static void AssertCategory(string s, bool whitespace, bool diacritic, bool format)
        {
            var c = Unicode.GetCharUnicodeCategory(s);
            Assert.Equal(whitespace, c.IsWhitespace);
            Assert.Equal(diacritic, c.IsZeroWidthDiacritic);
            Assert.Equal(format, c.IsInvisibleFormatMark);
        }

        [Fact]
        public void GetCharUnicodeCategory_Whitespace()
        {
            foreach (var s in new[] { " ", "\t", "\u2001", "\uFEFF", " \t", "\u00a0" })
            {
                AssertCategory(s, true, false, false);
            }
        }

        [Fact]
        public void GetCharUnicodeCategory_Diacritics()
        {
            foreach (var s in new[] { "\u0302", "\u0344", "\u0361", "\u094D", "\u0651\u064E" })
            {
                AssertCategory(s, false, true, false);
            }
        }

        [Fact]
        public void GetCharUnicodeCategory_InvisibleFormatMarks()
        {
            foreach (var s in new[] { "\u200B", "\u200D", "\u200B\u200D" })
            {
                AssertCategory(s, false, false, true);
            }
        }

        [Fact]
        public void GetCharUnicodeCategory_MixedOrOrdinaryText_HasNoCategory()
        {
            foreach (var s in new[] { "\u092A\u094D\u0930", "a\u0301", " a", "a\u200B", "a", "1", "", "\u200B\u0302" })
            {
                AssertCategory(s, false, false, false);
            }
        }

        [Fact]
        public void GetCharUnicodeCategory_IsCached()
        {
            Unicode.ClearUnicodeCaches();
            var a = Unicode.GetCharUnicodeCategory("\u200B");
            Assert.Same(a, Unicode.GetCharUnicodeCategory("\u200B"));
            Unicode.ClearUnicodeCaches();
            Assert.NotSame(a, Unicode.GetCharUnicodeCategory("\u200B"));
        }

        [Fact]
        public void GetUnicodeForGlyph_ValidNames()
        {
            var standard = GlyphList.GetGlyphsUnicode();
            var dingbats = GlyphList.GetDingbatsGlyphsUnicode();
            Assert.Equal(0x0041, Unicode.GetUnicodeForGlyph("A", standard));
            Assert.Equal(0x2701, Unicode.GetUnicodeForGlyph("a1", dingbats));
        }

        [Fact]
        public void GetUnicodeForGlyph_RecoversUniAndUNames()
        {
            var standard = GlyphList.GetGlyphsUnicode();
            var dingbats = GlyphList.GetDingbatsGlyphsUnicode();
            Assert.Equal(0x0041, Unicode.GetUnicodeForGlyph("uni0041", standard));
            Assert.Equal(0x0041, Unicode.GetUnicodeForGlyph("u0041", standard));
            Assert.Equal(0x20ac, Unicode.GetUnicodeForGlyph("uni20AC", standard));
            Assert.Equal(0x1f600, Unicode.GetUnicodeForGlyph("u1F600", standard));
            Assert.Equal(0x2701, Unicode.GetUnicodeForGlyph("uni2701", dingbats));
            Assert.Equal(0x2701, Unicode.GetUnicodeForGlyph("u2701", dingbats));
        }

        [Fact]
        public void GetUnicodeForGlyph_InvalidNames()
        {
            var standard = GlyphList.GetGlyphsUnicode();
            var dingbats = GlyphList.GetDingbatsGlyphsUnicode();
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("Qwerty", standard));
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("Qwerty", dingbats));
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("uniD800", standard));
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("uDFFF", standard));
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("u110000", standard));
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("uni20ac", standard)); // lower-case hex: false positive guard
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("u123", standard));    // too short
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("u12345678", standard));
            Assert.Equal(0, Unicode.GetUnicodeForGlyph("uni00ZZ", standard));   // parseInt reads the "00" prefix
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph("", standard));
            Assert.Equal(-1, Unicode.GetUnicodeForGlyph(null, standard));
        }

        [Fact]
        public void GetGlyphsUnicodeForText_UsesFontSpecificGlyphNames()
        {
            object[] standard = { 0x03ba, 0x05d2, 0x2666, 0x2665 };
            object[] msbm = { 0x03f0, 0x2137, 0x2666, 0x2665 };
            object[] msam = { 0x03ba, 0x05d2, 0x2662, 0x2665 };
            object[] symbols = { 0x03ba, 0x05d2, 0x2662, 0x2661 };
            var cases = new[]
            {
                new FontCase("MSBM10", msbm), new FontCase("ABCDEF+MSBM7", msbm),
                new FontCase("MSAM10", msam), new FontCase("txsya", msam),
                new FontCase("CMSY10", symbols), new FontCase("ABCDEF+LMMathSymbols10-Bold", symbols),
                new FontCase("Pxsy", symbols), new FontCase("CMMI10", standard), new FontCase(null, standard),
            };
            foreach (var c in cases)
            {
                var map = Unicode.GetGlyphsUnicodeForText(c.Font);
                Assert.Equal(c.Expected, new[] { map["kappa"], map["gimel"], map["diamond"], map["heart"] });
            }
        }

        private struct FontCase
        {
            public readonly string Font;
            public readonly object[] Expected;
            public FontCase(string font, object[] expected) { Font = font; Expected = expected; }
        }

        [Fact]
        public void GetGlyphsUnicodeForText_DingbatsFonts()
        {
            var map = Unicode.GetGlyphsUnicodeForText("ABCDEF+ZapfDingbats");
            Assert.Equal(0x2701, map["a1"]);
            Assert.Equal(0x0041, map["A"]); // falls through to the general map
            Assert.Null(Unicode.GetGlyphsUnicodeForText()["a1"]);
            Assert.Same(map, Unicode.GetGlyphsUnicodeForText("Dingbats"));
        }

        [Fact]
        public void GetGlyphsUnicodeForText_ExpertNamesMapToStandardCharacters()
        {
            var map = Unicode.GetGlyphsUnicodeForText();
            Assert.Equal(0x0061, map["Asmall"]);
            Assert.Equal(0x0030, map["zerooldstyle"]);
            Assert.Equal(0x00b4, map["Acute"]);
        }

        [Fact]
        public void GetGlyphsUnicodeForText_MapsMultiCharacterNames()
        {
            var map = Unicode.GetGlyphsUnicodeForText();
            Assert.Equal("SS", map["SS"]);
            Assert.Equal("SS", map["Germandbls"]);
            Assert.Equal("\u017ft", map["longst"]);
            Assert.Equal("\u05d3\u05b2", map["dalethatafpatah"]);
            Assert.False(GlyphList.GetGlyphsUnicode().ContainsKey("SS"));
        }

        [Fact]
        public void GetGlyphsUnicodeForText_KeepsAmsNamesOutOfTheGlyphLookupMap()
        {
            Assert.Equal(0x231c, Unicode.GetGlyphsUnicodeForText()["rightanglenw"]);
            Assert.False(GlyphList.GetGlyphsUnicode().ContainsKey("rightanglenw"));
        }

        [Fact]
        public void GlyphUnicodeToString_HandlesCodePointsAndStrings()
        {
            Assert.Equal("A", Unicode.GlyphUnicodeToString(0x41));
            Assert.Equal("\ud83d\ude00", Unicode.GlyphUnicodeToString(0x1f600));
            Assert.Equal("ab", Unicode.GlyphUnicodeToString("ab"));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Unicode.GlyphUnicodeToString(0x110000));
        }

        [Fact]
        public void GetUnicodeRangeFor_FindsRange()
        {
            Assert.Equal(0, Unicode.GetUnicodeRangeFor(0x0041));   // Basic Latin
            Assert.Equal(62, Unicode.GetUnicodeRangeFor(0xfb01));  // Alphabetic Presentation Forms
            Assert.Equal(9, Unicode.GetUnicodeRangeFor(0x2dff));   // Cyrillic Extended-A
            Assert.Equal(59, Unicode.GetUnicodeRangeFor(0x20000)); // CJK Extension B
            Assert.Equal(9, Unicode.GetUnicodeRangeFor(0x0410, 9)); // hint hit
            Assert.Equal(0, Unicode.GetUnicodeRangeFor(0x0041, 9)); // hint miss falls back to the scan
        }

        [Fact]
        public void GetUnicodeRangeFor_NoRange()
        {
            Assert.Equal(-1, Unicode.GetUnicodeRangeFor(0xaa60));
            Assert.Equal(-1, Unicode.GetUnicodeRangeFor(-1));
        }
    }
}
