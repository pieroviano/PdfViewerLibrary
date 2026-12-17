// Test cases for pdf.js src/core/fonts_utils.js (commit 79cabe36), Apache-2.0, Copyright Mozilla Foundation.
// Type3 expectations were produced by running pdf.js' compileType3Glyph on the same masks.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class FontsUtilsTests
    {
        private sealed class Props : IType1MappingProperties
        {
            public string BaseEncodingName { get; set; }
            public int Flags { get; set; }
            public IEnumerable<KeyValuePair<int, string>> Differences { get; set; }
        }

        [Fact]
        public void FontFlags_And_Constants()
        {
            Assert.Equal(1, FontFlags.FixedPitch);
            Assert.Equal(4, FontFlags.Symbolic);
            Assert.Equal(32, FontFlags.Nonsymbolic);
            Assert.Equal(262144, FontFlags.ForceBold);
            Assert.True(FontsUtils.SeacAnalysisEnabled);
        }

        [Fact]
        public void RecoverGlyphName_KnownNameIsReturned()
        {
            Assert.Equal("A", FontsUtils.RecoverGlyphName("A", GlyphList.GetGlyphsUnicode()));
        }

        [Theory]
        [InlineData("uni0041", "A")]
        [InlineData("u0041", "A")]
        [InlineData("uni20AC", "Euro")]
        [InlineData("u03B1", "alpha")]
        [InlineData("uni0020", "space")]
        public void RecoverGlyphName_RecoversUnicodeNames(string name, string expected)
        {
            Assert.Equal(expected, FontsUtils.RecoverGlyphName(name, GlyphList.GetGlyphsUnicode()));
        }

        [Theory]
        [InlineData("g12")]
        [InlineData("cid123")]
        [InlineData("1234")]
        [InlineData("Qwerty")]
        [InlineData("uniD800")]
        [InlineData("uni20ac")]
        public void RecoverGlyphName_UnrecoverableNamesAreUnchanged(string name)
        {
            Assert.Equal(name, FontsUtils.RecoverGlyphName(name, GlyphList.GetGlyphsUnicode()));
        }

        [Fact]
        public void RecoverGlyphName_ReportsUnrecoverableNames()
        {
            string logged = null;
            System.Action<string> h = m => logged = m;
            PdfLog.Info += h;
            try
            {
                FontsUtils.RecoverGlyphName("Qwerty", GlyphList.GetGlyphsUnicode());
            }
            finally
            {
                PdfLog.Info -= h;
            }
            Assert.Equal("Unable to recover a standard glyph name for: Qwerty", logged);
        }

        [Fact]
        public void RecoverGlyphName_UsesTheGivenMap()
        {
            var map = GlyphList.GetDingbatsGlyphsUnicode();
            Assert.Equal("a1", FontsUtils.RecoverGlyphName("uni2701", map));
            Assert.Equal("space", FontsUtils.RecoverGlyphName("u0020", map));
        }

        [Theory]
        [InlineData("Arial,Bold", "Arial-Bold")]
        [InlineData("Times New_Roman", "TimesNew-Roman")]
        [InlineData(" A\t\u00a0B\r\n", "AB")]
        [InlineData("", "")]
        public void NormalizeFontName(string name, string expected)
        {
            Assert.Equal(expected, FontsUtils.NormalizeFontName(name));
        }

        [Fact]
        public void MacStandardGlyphOrdering_Shape()
        {
            var o = FontsUtils.MacStandardGlyphOrdering;
            Assert.Equal(258, o.Length);
            Assert.Equal(".notdef", o[0]);
            Assert.Equal("space", o[3]);
            Assert.Equal("dcroat", o[257]);
        }

        [Fact]
        public void VerticalForms()
        {
            var v = FontsUtils.GetVerticalPresentationForm();
            Assert.Equal(33, v.Count);
            Assert.Equal(0xfe32, v[0x2013]);
            Assert.Equal(0xfe38, v[0xff5d]);
            Assert.Equal(13, FontsUtils.VerticalRotatedChars.Count);
            Assert.Contains(0x30fc, FontsUtils.VerticalRotatedChars);
            Assert.DoesNotContain(0xffe3, FontsUtils.VerticalRotatedChars);
        }

        private static readonly string[] GlyphNames = { ".notdef", "space", "A", "B", "Euro", "alpha" };

        [Fact]
        public void Type1FontGlyphMapping_BaseEncoding()
        {
            var map = FontsUtils.Type1FontGlyphMapping(new Props { BaseEncodingName = "WinAnsiEncoding" }, null, GlyphNames);
            Assert.Equal(256, map.Count);
            Assert.Equal(1, map[32]);
            Assert.Equal(2, map[65]);
            Assert.Equal(4, map[128]);
            Assert.Equal(0, map[66 + 100]); // not in the font: .notdef
        }

        [Fact]
        public void Type1FontGlyphMapping_SymbolicUsesBuiltInEncoding()
        {
            var builtIn = new Dictionary<int, int> { { 1, 5 }, { 200, 3 } };
            var map = FontsUtils.Type1FontGlyphMapping(new Props { Flags = FontFlags.Symbolic }, builtIn, GlyphNames);
            Assert.Equal(2, map.Count);
            Assert.Equal(5, map[1]);
            Assert.Equal(3, map[200]);
        }

        [Fact]
        public void Type1FontGlyphMapping_NonSymbolicWithoutBaseUsesStandardEncoding()
        {
            var map = FontsUtils.Type1FontGlyphMapping(new Props { Flags = FontFlags.Nonsymbolic }, null, GlyphNames);
            Assert.Equal(256, map.Count);
            Assert.Equal(3, map[66]);
        }

        [Fact]
        public void Type1FontGlyphMapping_MergesAndRecoversDifferences()
        {
            var diffs = new List<KeyValuePair<int, string>>
            {
                new KeyValuePair<int, string>(1, "B"),         // direct
                new KeyValuePair<int, string>(2, "uni03B1"),   // recovered to "alpha"
                new KeyValuePair<int, string>(3, "uni20AC"),   // recovered to "Euro"
                new KeyValuePair<int, string>(4, "nosuchglyph"), // .notdef
                new KeyValuePair<int, string>(65, "space"),    // overrides the base encoding
            };
            var map = FontsUtils.Type1FontGlyphMapping(
                new Props { BaseEncodingName = "StandardEncoding", Differences = diffs }, null, GlyphNames);
            Assert.Equal(3, map[1]);
            Assert.Equal(5, map[2]);
            Assert.Equal(4, map[3]);
            Assert.Equal(0, map[4]);
            Assert.Equal(1, map[65]);
        }

        [Fact]
        public void CompileType3Glyph_Rectangle()
        {
            // 8x2 mask, both rows 0x3c: the cleared bits are the painted ones.
            var g = FontsUtils.CompileType3Glyph(new byte[] { 0x3c, 0x3c }, 8, 2);
            Assert.NotNull(g);
            Assert.Equal(new float[] { 0, 0, 8, 2 }, g.BBox);
            Assert.Equal(
                new float[]
                {
                    0, 0, 1, 1, 0, 0, 1, 0.25f, 0, 1, 0.25f, 1, 1, 0, 1, 0, 0.75f, 1, 1, 0.75f, 0, 1, 1, 0, 1, 1, 1, 1, 0.75f, 1,
                },
                g.Path);
        }

        [Fact]
        public void CompileType3Glyph_NonSquareMaskUsesFloatPrecision()
        {
            var g = FontsUtils.CompileType3Glyph(new byte[] { 0xe0, 0xa0 }, 3, 2);
            Assert.NotNull(g);
            Assert.Equal(new float[] { 0, 0, 3, 2 }, g.BBox);
            Assert.Equal(
                new float[] { 0, 1f / 3f, 0.5f, 1, 1f / 3f, 0, 1, 2f / 3f, 0, 1, 2f / 3f, 0.5f, 1, 1f / 3f, 0.5f },
                g.Path);
        }

        [Fact]
        public void CompileType3Glyph_TooBigOrEmptyReturnsNull()
        {
            Assert.Null(FontsUtils.CompileType3Glyph(new byte[0], 1001, 1));
            Assert.Null(FontsUtils.CompileType3Glyph(new byte[0], 1, 1001));
            Assert.Null(FontsUtils.CompileType3Glyph(new byte[0], 0, 0));
        }

        [Fact]
        public void CompileType3Glyph_TooComplexReturnsNull()
        {
            // A 64x64 checkerboard has thousands of corner points.
            const int w = 64, h = 64;
            var img = new byte[w / 8 * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w / 8; x++) img[y * 8 + x] = (byte)(y % 2 == 0 ? 0xaa : 0x55);
            }
            Assert.Null(FontsUtils.CompileType3Glyph(img, w, h));
        }
    }
}
