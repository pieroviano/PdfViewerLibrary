using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Text;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    /// <summary>Rules found by comparing the pipeline with the recorded reference output (see corpus/TEXT-LAYOUT.md).</summary>
    public class TextFidelityTests
    {
        private static string PageTextOf(string file)
        {
            DocumentText doc = new DocumentText(PdfFile.Open(Corpus.ReadPdf(file), null));
            return doc.GetPage(0).Text;
        }

        [Fact]
        public void Type3GlyphsWithUnknownNames_GiveNoText()
        {
            // /square and /triangle are not in a standard encoding; the reference page is empty.
            Assert.Equal("\f", PageTextOf("simpletype3font.pdf"));
        }

        [Fact]
        public void Type0FontWithoutToUnicode_GivesNoText()
        {
            Assert.Equal("\f", PageTextOf("complex_ttf_font.pdf"));
        }

        [Fact]
        public void LigaturesAreKept()
        {
            string text = PageTextOf("paragraph_and_link.pdf");
            Assert.Contains("The \uFB01rst paragraph.", text);
        }

        [Fact]
        public void SymbolBracePieces_UseTheAdobePrivateUseCodePoints()
        {
            string text = PageTextOf("issue2833.pdf");
            Assert.Contains('\uF8F2', text);
            Assert.Contains('\uF8F3', text);
            Assert.DoesNotContain('\u23A8', text);
        }

        [Fact]
        public void RightToLeftSegment_IsWrittenInLogicalOrderBetweenEmbeddingMarks()
        {
            string text = PageTextOf("ArabicCIDTrueType.pdf");
            string firstLine = text.Split('\n')[0].TrimEnd('\r');
            Assert.StartsWith("\u202B", firstLine);
            Assert.EndsWith("\u202C", firstLine);
            // Three words, the visually leftmost ("al-arabiyya", ending U+FE94 in visual order) comes last.
            string[] words = firstLine.Trim('\u202B', '\u202C').Split(' ');
            Assert.Equal(3, words.Length);
            Assert.EndsWith("\uFE94", words[2].Replace("\u202C", string.Empty));
        }

        [Fact]
        public void GlyphUnicodeAndGlyphItemOptions_ProduceOneItemPerGlyph()
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf("radial_gradients.pdf"), null);
            List<TextItem> items = new List<TextItem>();
            TextContent content = file.Catalog.GetPage(0).GetTextContent(new TextContentOptions { DisableNormalization = true, GlyphItems = items });
            Assert.NotEmpty(content.Items);
            Assert.True(items.Count > content.Items.Count);
            Assert.All(items, i => Assert.Equal(1, i.Str.Length));
            // The first glyph of the page is the R of the title at x = 20.
            Assert.Equal("R", items[0].Str);
            Assert.Equal(20, items[0].Transform[4], 6);
            Assert.True(items[0].Width > 7 && items[0].Width < 9);
        }

        [Fact]
        public void GlyphUnicodeCallback_CanDropGlyphsAndTheyStillAdvance()
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf("radial_gradients.pdf"), null);
            List<TextItem> all = new List<TextItem>(), kept = new List<TextItem>();
            file.Catalog.GetPage(0).GetTextContent(new TextContentOptions { GlyphItems = all });
            file.Catalog.GetPage(0).GetTextContent(new TextContentOptions
            {
                GlyphItems = kept,
                GlyphUnicode = (font, glyph) => glyph.Unicode == "a" ? string.Empty : glyph.Unicode,
            });
            Assert.Equal(all.Count(i => i.Str != "a"), kept.Count);
            // 'Radial': the dropped 'a' leaves a gap, the 'd' keeps its position.
            Assert.Equal(all.First(i => i.Str == "d").Transform[4], kept.First(i => i.Str == "d").Transform[4], 6);
        }
    }
}
