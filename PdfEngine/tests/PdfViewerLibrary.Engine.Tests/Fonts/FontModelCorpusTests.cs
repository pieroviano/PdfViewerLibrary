// Corpus tests of the font model: every font of the first page of 36 varied corpus PDFs is resolved by FontLoader, the
// glyph mapping is checked (glyph ids resolve to outlines of the embedded program, widths equal /Widths) and the
// unicode of the shown strings is compared with the reference text of the page.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class FontModelCorpusTests
    {
        // File, the "Type/DataFormat" kinds that must be present among the page's fonts, minimum fraction of the
        // reference characters the extracted text must reproduce (0: no reference text to compare).
        public static IEnumerable<object[]> Files()
        {
            // TrueType, symbolic and non-symbolic, simple and CID.
            yield return new object[] { "ArabicCIDTrueType", "CIDFontType2/TrueType;TrueType/TrueType", 0.85 };
            yield return new object[] { "bug900822", "CIDFontType2/TrueType", 0.99 };
            yield return new object[] { "complex_ttf_font", "CIDFontType2/TrueType", 0.0 };
            yield return new object[] { "issue17215", "TrueType/TrueType", 0.99 };
            yield return new object[] { "issue2948", "TrueType/TrueType", 0.99 };
            yield return new object[] { "pdfjsbad1586", "TrueType/TrueType", 0.99 };
            yield return new object[] { "recursiveCompositGlyf", "TrueType/TrueType", 0.99 };
            yield return new object[] { "rotated", "TrueType/TrueType", 0.99 };
            yield return new object[] { "TrueType_without_cmap", "TrueType/TrueType", 0.99 };
            yield return new object[] { "page_with_number_and_link", "CIDFontType2/TrueType;TrueType/TrueType", 0.99 };
            yield return new object[] { "paragraph_and_link", "CIDFontType2/TrueType;TrueType/TrueType", 0.99 };
            yield return new object[] { "perf_text_truetype", "TrueType/TrueType", 0.99 };
            yield return new object[] { "perf_text_cid_truetype", "CIDFontType2/TrueType", 0.99 };
            yield return new object[] { "perf_shadings_axial_radial", "TrueType/TrueType", 0.99 };
            yield return new object[] { "smaskdim", "CIDFontType2/TrueType", 0.99 };
            // Type1 embedded (Type1/Type1C/MMType1) and standard 14.
            yield return new object[] { "bug1539074", "Type1/Cff", 0.99 };
            yield return new object[] { "issue6231_1", "Type1/Cff", 0.99 };
            yield return new object[] { "issue18548_reduced", "Type1/Cff", 0.99 };
            yield return new object[] { "mmtype1", "MMType1/Cff", 0.99 };
            yield return new object[] { "perf_text_type1", "Type1/Cff", 0.99 };
            yield return new object[] { "perf_text_cff", "Type1/Cff", 0.99 };
            yield return new object[] { "perf_text_standard14", "Type1/None", 0.99 };
            yield return new object[] { "standard_fonts", "Type1/None", 0.8 };
            yield return new object[] { "hello_world_rotated", "Type1/None", 0.99 };
            yield return new object[] { "ShowText-ShadingPattern", "Type1/Cff;Type1/None", 0.9 };
            yield return new object[] { "issue2833", "Type1/Cff", 0.0 };
            // CIDFontType0 with Identity-H, and a named CMap without an embedded program.
            yield return new object[] { "cid_cff", "CIDFontType0/Cff", 0.99 };
            yield return new object[] { "extract_link", "CIDFontType0/Cff", 0.99 };
            yield return new object[] { "outlines_se", "CIDFontType0/Cff;Type1/None", 0.99 };
            yield return new object[] { "cff_bluescale_small_zones", "CIDFontType0/Cff", 0.0 };
            yield return new object[] { "perf_text_cjk_nonembedded", "CIDFontType0/None", 0.0 };
            yield return new object[] { "XiaoBiaoSong", "TrueType/None", 0.0 };
            // Type 3.
            yield return new object[] { "perf_text_type3_vector", "Type3/None", 0.99 };
            yield return new object[] { "perf_text_type3_bitmap", "Type3/None", 0.99 };
            yield return new object[] { "simpletype3font", "Type3/None", 0.0 };
            yield return new object[] { "Type3WordSpacing", "Type3/None", 0.0 };
        }

        private static Dictionary<char, int> CountChars(string s)
        {
            var d = new Dictionary<char, int>();
            foreach (char c in s)
            {
                if (char.IsWhiteSpace(c)) continue;
                int n;
                d.TryGetValue(c, out n);
                d[c] = n + 1;
            }
            return d;
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void FontsOfTheFirstPageAreResolved(string file, string kinds, double minTextRatio)
        {
            PageFonts page = FontModelCorpus.Load(file + ".pdf", 0);
            Assert.NotEmpty(page.Fonts);

            var seenKinds = new HashSet<string>();
            foreach (KeyValuePair<string, TranslatedFont> kv in page.Fonts)
            {
                var font = kv.Value.Font as Font;
                Assert.True(font != null, file + " " + kv.Key + ": error font");
                seenKinds.Add(font.Type + "/" + font.DataFormat);
                Assert.Equal(font.DataFormat == FontDataFormat.None && !font.IsType3Font, font.MissingFile);
                Assert.Equal(font.Type == "Type3", font.IsType3Font);
            }
            foreach (string kind in kinds.Split(';')) Assert.Contains(kind, seenKinds);

            CheckGlyphMapping(page);
            if (minTextRatio > 0) CheckText(file, page, minTextRatio);
        }

        private static void CheckGlyphMapping(PageFonts page)
        {
            Assert.NotEmpty(page.Shown);
            int mapped = 0;
            foreach (ShownString shown in page.Shown)
            {
                var font = (Font)shown.Font.Font;
                List<Glyph> glyphs = font.CharsToGlyphs(shown.Chars);
                Assert.NotEmpty(glyphs);
                Dict dict = shown.Font.Dict;
                List<object> widths = dict.Get("Widths") as List<object>;
                double firstChar = dict.Get("FirstChar") is double || dict.Get("FirstChar") is int ? Convert.ToDouble(dict.Get("FirstChar")) : 0;

                foreach (Glyph g in glyphs)
                {
                    Assert.False(double.IsNaN(g.Width));
                    Assert.NotNull(g.Unicode);
                    if (font.DataFormat != FontDataFormat.None && g.IsInFont && g.GlyphId >= 0)
                    {
                        // The glyph id must be drawable from the original font program.
                        Assert.NotNull(font.GetGlyphOutline(g.GlyphId));
                        mapped++;
                    }
                    if (font.Composite || widths == null) continue;
                    int index = g.OriginalCharCode - (int)firstChar;
                    if (index >= 0 && index < widths.Count && widths[index] is IConvertible && !(widths[index] is Ref))
                    {
                        // adjustWidths rescales the widths of fonts whose FontMatrix is not the default 0.001.
                        double scale = font.IsType3Font ? 1 : 0.001 / font.FontMatrix[0];
                        Assert.Equal(Convert.ToDouble(widths[index]) * scale, g.Width, 6);
                    }
                }
            }
            // At least some glyphs of every embedded font program were mapped.
            if (page.Fonts.Values.Any(f => ((Font)f.Font).DataFormat != FontDataFormat.None)) Assert.True(mapped > 0);
        }

        private static void CheckText(string file, PageFonts page, double minRatio)
        {
            string reference = File.ReadAllText(Path.Combine(Corpus.ReferenceDir(), file, "page-001.txt"), Encoding.UTF8);
            Dictionary<char, int> expected = CountChars(reference);
            Dictionary<char, int> actual = CountChars(FontModelCorpus.ExtractText(page));
            int total = expected.Values.Sum();
            Assert.True(total > 0, file + ": empty reference");
            int common = 0;
            foreach (KeyValuePair<char, int> kv in expected)
            {
                int n;
                if (actual.TryGetValue(kv.Key, out n)) common += Math.Min(n, kv.Value);
            }
            Assert.True(common >= minRatio * total, file + ": reproduced " + common + " of " + total + " reference characters");
        }

        [Fact]
        public void KnownStringsAreExtractedExactly()
        {
            Assert.Equal("Hello", FontModelCorpus.ExtractText(FontModelCorpus.Load("extract_link.pdf", 0)));
            Assert.Equal("hello world", FontModelCorpus.ExtractText(FontModelCorpus.Load("recursiveCompositGlyf.pdf", 0)).Trim());
            Assert.Equal("pdf.js test", FontModelCorpus.ExtractText(FontModelCorpus.Load("pdfjsbad1586.pdf", 0)).Trim());
            Assert.Equal("AAAA", FontModelCorpus.ExtractText(FontModelCorpus.Load("issue18548_reduced.pdf", 0)));
            Assert.Equal("MMType1 font", FontModelCorpus.ExtractText(FontModelCorpus.Load("mmtype1.pdf", 0)).Trim());
            Assert.Equal("Hello, world!", FontModelCorpus.ExtractText(FontModelCorpus.Load("helloworld-bad.pdf", 0)).Trim());
        }

        [Fact]
        public void Type3GlyphsKeepTheirCharProcNames()
        {
            PageFonts page = FontModelCorpus.Load("simpletype3font.pdf", 0);
            TranslatedFont t = page.Fonts.Values.Single();
            var font = Assert.IsType<Font>(t.Font);
            Assert.True(font.IsType3Font);
            Assert.NotNull(t.Type3Data);
            Assert.NotEmpty(t.Type3Data.CharProcs.GetKeys());
            Assert.Equal(6, t.Type3Data.FontMatrix.Length);
            foreach (Glyph g in font.CharsToGlyphs(page.Shown[0].Chars))
            {
                Assert.Contains((string)g.OperatorListId, t.Type3Data.CharProcs.GetKeys());
            }
        }

        [Fact]
        public void NonEmbeddedChineseFontsMapGbkCodesToUnicode()
        {
            PageFonts page = FontModelCorpus.Load("perf_text_cjk_nonembedded.pdf", 0);
            string text = FontModelCorpus.ExtractText(page);
            Assert.True(text.Length > 100);
            Assert.All(page.Fonts.Values, f => Assert.True(((Font)f.Font).MissingFile));
            var encodings = page.Fonts.Values.Select(f => ((Font)f.Font).CidEncoding).ToList();
            Assert.Contains("GBK-EUC-H", encodings);
            Assert.Contains("UniJIS-UCS2-H", encodings);
        }

        [Fact]
        public void LoadingTheSameFileTwiceWithOneLoaderUsesTheCache()
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf("standard_fonts.pdf"), null);
            var loader = new FontLoader(file.Xref);
            PageFonts a = FontModelCorpus.Load(file, "standard_fonts.pdf", 0, loader);
            PageFonts b = FontModelCorpus.Load(file, "standard_fonts.pdf", 0, loader);
            foreach (string key in a.Fonts.Keys) Assert.Same(a.Fonts[key], b.Fonts[key]);
        }
    }
}
