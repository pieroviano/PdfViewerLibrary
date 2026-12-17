// The getTextContent tests of pdf.js test/unit/api_spec.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0,
// Copyright Mozilla Foundation) that run without a browser, for the PDFs of the pdf.js corpus that are present. Each test
// opens the corpus file, calls Page.GetTextContent with the options of the pdf.js test and checks the exact string of
// mergeText(items) (the items' str, with a line feed after each item with hasEOL), or the includes(...) of it.
//
// Not ported: the assertions on the text layer options (includeTextLayerFonts: the textLayerFont, textLayerAdvance,
// letterSpacing and wordSpacing properties, the font advances), which need the fonts generated for the browser text layer;
// the structure tree /ActualText (actual.pdf); the tests that build their PDF with buildSinglePagePdf in the spec and
// the tests of PDFs which are not in the corpus (links to large files: issue16119, issue18768_1/2, bug931481,
// issue9186, bug1755201, pdf.pdf, bug1823296, issue11306, issue2799, issue16839).
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    public class TextContentSpecTests
    {
        private static Page LoadPage(string file, int pageNumber = 1)
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf(file), null);
            return pdf.Catalog.GetPage(pageNumber - 1);
        }

        // pdf.js enableMarkedContent defaults to true, enableNormalization to true.
        private static TextContent Content(string file, int pageNumber = 1, bool normalize = false, bool marked = true)
        {
            return LoadPage(file, pageNumber).GetTextContent(new TextContentOptions
            {
                DisableNormalization = !normalize,
                IncludeMarkedContent = marked,
            });
        }

        // mergeText of api_spec.js.
        private static string MergeText(IEnumerable<object> items)
        {
            var sb = new StringBuilder();
            foreach (object o in items)
            {
                var item = o as TextItem;
                if (item == null) continue;
                sb.Append(item.Str ?? string.Empty);
                if (item.HasEOL) sb.Append('\n');
            }
            return sb.ToString();
        }

        private static string Text(string file, int pageNumber = 1, bool normalize = false)
        {
            return MergeText(Content(file, pageNumber, normalize).Items);
        }

        public static IEnumerable<object[]> ExactTexts()
        {
            yield return new object[] { "issue13226.pdf", 1, "Mitarbeiterinnen und Mitarbeiter arbeiten in über 100 Ländern engagiert im Dienste" };
            yield return new object[] { "bug1108301.pdf", 1, "কিপরাইটঃ- এেসা দব্ীন িশিখ পর্কাশনী" };
            yield return new object[] { "issue16752_reduced.pdf", 1, "REASONS AND" };
            yield return new object[] { "issue18768_initial_narrow_gap.pdf", 1, "ABCD" };
            yield return new object[] { "issue18768_stateful_spacing.pdf", 1, "FOTBOLL.\nABCD E" };
            yield return new object[] { "issue18768_text_matrix_spacing.pdf", 1, "ABCD E" };
            yield return new object[] { "issue18768_type3.pdf", 1, "AB CD" };
            yield return new object[] { "issue18768_type3_wide_glyph.pdf", 1, "A B C" };
            yield return new object[] { "issue18768_narrow_space_font.pdf", 1, "UTR 50" };
            yield return new object[] { "issue19954_reduced.pdf", 1, "AB C DE" };
            yield return new object[] { "issue1936_reduced.pdf", 1, "AAA BBB CCC" };
            yield return new object[] { "bug1627427_reduced.pdf", 1, "침하게 흐린 품이 눈이 올 듯하더니 눈은 아니 오고 얼다가 만 비가 추" };
            yield return new object[] { "issue18099_reduced.pdf", 1, "Hello world!" };
            yield return new object[] { "issue16176.pdf", 1, "𠮷" };
            yield return new object[] { "90ms_rksj_h_sample.pdf", 1, "Hello ASCII\n日本語テスト" };
            yield return new object[] { "text_rise_eol_bug.pdf", 1, "E = mc2 is the mass-energy equivalence." };
            yield return new object[] { "issue16316.pdf", 1, "Experimentation," };
            yield return new object[] { "issue20319_1.pdf", 1, "A A" };
            yield return new object[] { "issue20319_2.pdf", 1, "AA A" };
            yield return new object[] { "issue22381.pdf", 1, "Visible text" };
            yield return new object[] { "nonembedded_type1_tounicode.pdf", 1, "óº€íºXABéê" };
            // issue18768_word_spaces.pdf, one page per case.
            yield return new object[] { "issue18768_word_spaces.pdf", 1, "A B C" };
            yield return new object[] { "issue18768_word_spaces.pdf", 2, "A B C" };
            yield return new object[] { "issue18768_word_spaces.pdf", 3, "A B C" };
            yield return new object[] { "issue18768_word_spaces.pdf", 4, "A B C" };
            yield return new object[] { "issue18768_word_spaces.pdf", 5, "A B C" };
            yield return new object[] { "issue18768_word_spaces.pdf", 6, "C B A" };
            yield return new object[] { "issue18768_word_spaces.pdf", 7, "ABC" };
            // type3_space_gap.pdf (the textLayerFont advance of the spaces is not ported).
            yield return new object[] { "type3_space_gap.pdf", 1, "A B" };
            yield return new object[] { "type3_space_gap.pdf", 2, "A B" };
            yield return new object[] { "type3_space_gap.pdf", 3, "AB A" };
            yield return new object[] { "type3_space_gap.pdf", 4, "A BA" };
            yield return new object[] { "type3_space_gap.pdf", 5, "A B\nA B" };
            yield return new object[] { "type3_space_gap.pdf", 6, "A B" };
            yield return new object[] { "type3_space_gap.pdf", 7, "A B\nA B" };
            yield return new object[] { "type3_space_gap.pdf", 8, "A B" };
            yield return new object[] { "type3_space_gap.pdf", 9, "A B" };
            yield return new object[] { "type3_space_gap.pdf", 10, "A B" };
        }

        [Theory]
        [MemberData(nameof(ExactTexts))]
        public void TextContentMatchesTheSpecString(string file, int pageNumber, string expected)
        {
            Assert.Equal(expected, Text(file, pageNumber));
        }

        [Fact]
        public void BasicApiTextContent()
        {
            // "gets text content"
            TextContent tc = LoadPage("basicapi.pdf").GetTextContent(new TextContentOptions { IncludeMarkedContent = true });
            Assert.Equal(8, tc.Items.OfType<TextItem>().Count());
            Assert.Equal(5, tc.Styles.Count);
            Assert.Equal("en", tc.Lang);
            Assert.Equal(
                "Table Of Content\nChapter 1 .......................................................... 2\n" +
                "Paragraph 1.1 ...................................................... 3\npage 1 / 3",
                MergeText(tc.Items));
        }

        [Fact]
        public void IssueLetterSpacedTextWithLigaturesIsNormalizedOrNot()
        {
            // "gets text content with RTL ligatures (issue 16880)"
            foreach (bool normalize in new[] { true, false })
            {
                Assert.Equal("سلام کلاس لاله", Text("issue16880.pdf", 1, normalize));
            }
        }

        [Fact]
        public void LetterSpacedWordWithAToUnicodeSpace()
        {
            // issue 22626, default options (normalization on)
            Assert.Equal("TRACK TACK", Text("issue22626.pdf", 1, true));
        }

        [Fact]
        public void NoExtraSpacesAndMergedSpaces()
        {
            // issue 13201
            string text = Text("issue13201.pdf");
            Assert.Contains("Abstract. A purely peer-to-peer version of electronic cash would allow online", text);
            Assert.Contains("avoid mediating disputes. The cost of mediation increases transaction costs, limiting the", text);
            Assert.Contains("system is secure as long as honest nodes collectively control more CPU power than any", text);

            // issue 11913
            text = Text("issue11913.pdf");
            Assert.Contains(
                "1. The first of these cases arises from the tragic handicap which has blighted the life of the Plaintiff, and from the response of the",
                text);
            Assert.Contains(
                "argued in this Court the appeal raises narrower, but important, issues which may be summarised as follows:-",
                text);
        }

        [Fact]
        public void MergedSpacesIssue10900()
        {
            Assert.Contains("3 3 3 3\n851.5 854.9 839.3 837.5\n633.6 727.8 789.9 796.2\n1,485.1 1,582.7 1,629.2 1,633.7\n114.2 121.7 125.3 130.7\n13.0x 13.0x 13.0x 12.5x",
                Text("issue10900.pdf"));
        }

        [Fact]
        public void SpacesIssue10640()
        {
            string unnormalized = "Open Sans is a humanist sans serif typeface designed by Steve Matteson.\n" +
                "Open Sans was designed with an upright stress, open forms and a neu-\n" +
                "tral, yet friendly appearance. It was optimized for print, web, and mobile\n" +
                "interfaces, and has excellent legibility characteristics in its letterforms (see\n" +
                "\ufb01gure 1 on the following page). This font is available from the Google Font\n" +
                "Directory [1] as TrueType \ufb01les licensed under the Apache License version 2.0.\n" +
                "This package provides support for this font in LATEX. It includes Type 1\n" +
                "versions of the fonts, converted for this package using FontForge from its\n" +
                "sources, for full support with Dvips.";
            Assert.Contains(unnormalized, Text("issue10640.pdf"));
            string normalized = unnormalized.Replace("\ufb01", "fi");
            Assert.Contains(normalized, Text("issue10640.pdf", 1, true));
        }

        [Fact]
        public void LineBreaksOfAParagraph()
        {
            // The line feeds come from hasEOL, as in the long paragraph of bug 2013793.
            Assert.Equal(
                "This is a great deal of nothing. The purpose is to help in identifying a bug when the PDF\n" +
                "is read by Firefox. I want to know whether any of the two words in this paragraph run\n" +
                "together. If they do, I will file a bug report. The problem seems to occur somewhere\n" +
                "between the 240th and 260th character in the paragraph. I should have written that much\n" +
                "by now. So, here\u2019s to squashing bugs.\n" +
                "This is a great deal of nothing. The purpose is to help in identifying a bug when the\n" +
                "PDF is read by Firefox. I want to know whether any of the two words in this\n" +
                "paragraph run together. If they do, I will file a bug report. The problem seems to\n" +
                "occur somewhere between the 240th and 260th character in the paragraph. I should\n" +
                "have written that much by now. So, here\u2019s to squashing bugs.",
                Text("bug2013793.pdf"));
        }

        [Fact]
        public void NoSpuriousEolAfterASuperscript()
        {
            // text_rise_eol_bug.pdf: no item carries a hasEOL flag between the superscript and the text after it.
            TextContent tc = Content("text_rise_eol_bug.pdf");
            Assert.All(tc.Items.OfType<TextItem>(), i => Assert.False(i.HasEOL));
        }

        [Fact]
        public void RisedText()
        {
            // issue16221.pdf. pdf.js gives ["Hello ", "World"] with the text layer fonts, whose compactSpaces attaches the
            // space item to the preceding span (not ported); without them the space is its own item.
            TextContent tc = Content("issue16221.pdf");
            Assert.Equal(new[] { "Hello", " ", "World" }, tc.Items.OfType<TextItem>().Select(i => i.Str).ToArray());
            Assert.Equal("Hello World", MergeText(tc.Items));
        }

        [Fact]
        public void AChunkIsPushedWhenTheFontIsRestored()
        {
            // issue14755.pdf
            TextContent tc = Content("issue14755.pdf");
            List<TextItem> items = tc.Items.OfType<TextItem>().ToList();
            Assert.Equal(new[] { "ABC", "DEF", "GHI" }, items.Select(i => i.Str).ToArray());
            Assert.Equal(new[] { 100.0, 120.0, 140.0 }, items.Select(i => i.Transform[4]).ToArray());
            Assert.All(items, i => Assert.False(i.HasEOL));
            Assert.Equal(items[0].FontName, items[2].FontName);
            Assert.NotEqual(items[0].FontName, items[1].FontName);
        }

        [Fact]
        public void LinesAreNotSplitAtTheirWordSpaces()
        {
            // chrome-text-selection-markedContent.pdf, default options
            List<string> strings = Content("chrome-text-selection-markedContent.pdf").Items.OfType<TextItem>()
                .Select(i => i.Str).ToList();
            Assert.Contains("strengthen in the coming quarters as the railway projects under", strings);
            Assert.Contains("development enter the construction phase (estimated at around", strings);
        }

        [Fact]
        public void MirroredRtlText()
        {
            // issue16754.pdf, default options: the same Hebrew sequence with normal and mirrored text matrices.
            List<TextItem> items = Content("issue16754.pdf", 1, true).Items.OfType<TextItem>().ToList();
            Assert.Equal(new[] { "\u05e8\u05d7\u05d0\u05d1", "\u05d1\u05d0\u05d7\u05e8" }, items.Select(i => i.Str).ToArray());
            Assert.All(items, i => Assert.Equal("rtl", i.Dir));
            double[] expected = { 20, 0, 0, 20, 156.64, 100 };
            for (int i = 0; i < 6; i++)
            {
                Assert.Equal(expected[i], items[1].Transform[i], 2);
            }
            Assert.Equal(43.36, items[1].Width, 2);
        }

        [Fact]
        public void ArabicDrawnInReadingAndVisualOrder()
        {
            // arabic_rtl_logical_order.pdf
            string line = "\ufe97\ufeb4\ufe98\ufea8\ufeaa\ufee1 \ufedb\ufee0\ufee4\ufe94 \ufe81\ufedf\ufeee \ufe83\ufeed \ufeeb\ufee0\ufeee \ufed3\ufef2 \ufee3\ufea8\ufe98\ufee0\ufed2 \ufe8d\ufedf\ufee0\ufed0\ufe8e\ufe95 \ufedb\ufeae\ufea9 \ufecb\ufee0\ufef0 \ufe8d\ufedf\ufeec\ufe8e\ufe97\ufed2 \ufe83\ufeed \ufedb\ufedc\ufee0\ufee4\ufe94 \ufe97\ufeae\ufea3\ufef4\ufe90.";
            Assert.Equal(line + "\n" + line, MergeText(Content("arabic_rtl_logical_order.pdf", 1, true).Items));
        }

        [Fact]
        public void MarkedContentOpenedInATextObjectIsClosed()
        {
            // bug1898053_minimal.pdf (bug 1898053)
            List<string> ids = Content("bug1898053_minimal.pdf", 1, true).Items.Select(o =>
            {
                var mc = o as TextMarkedContent;
                if (mc != null) return mc.Id ?? mc.Type;
                return ((TextItem)o).Str;
            }).ToList();
            Assert.Equal(new[]
            {
                "Hello, world!",
                "p3R_mc1", "endMarkedContent", "p3R_mc2", "endMarkedContent", "p3R_mc3", "endMarkedContent",
                "p3R_mc4", "endMarkedContent", "p3R_mc5", "endMarkedContent", "p3R_mc6", "endMarkedContent",
            }, ids.ToArray());
        }

        [Fact]
        public void TextOfAPageDoesNotDependOnMarkedContent()
        {
            // Same as issue 15094 (pdf.pdf is not in the corpus): the marked content only adds markers.
            string with = MergeText(Content("bug1898053_minimal.pdf", 1, false, true).Items);
            string without = MergeText(Content("bug1898053_minimal.pdf", 1, false, false).Items);
            Assert.Equal(with, without);
            Assert.DoesNotContain(Content("bug1898053_minimal.pdf", 1, false, false).Items, o => o is TextMarkedContent);
        }

        [Fact]
        public void HiddenWhitespace()
        {
            // hidden_whitespace.pdf, "extracts whitespace hidden by TJ or around the words of a line".
            // The whitespace characters of the PDF all come out as a plain space.
            string[][] spaces =
            {
                new[] { "U+0020 SPACE", " " }, new[] { "U+00A0 NO-BREAK SPACE", " " }, new[] { "U+0009 TAB", " " },
                new[] { "U+2002 EN SPACE", " " }, new[] { "U+2003 EM SPACE", " " },
                new[] { "U+2007 FIGURE SPACE", " " }, new[] { "U+2009 THIN SPACE", " " },
                new[] { "U+200A HAIR SPACE", " " }, new[] { "U+202F NARROW NO-BREAK SPACE", " " },
                new[] { "U+205F MEDIUM MATH SPACE", " " }, new[] { "U+3000 IDEOGRAPHIC SPACE", " " },
                // Dropped when hidden, inferred from the visible gap otherwise.
                new[] { "U+200B ZERO WIDTH SPACE", "" },
            };
            string hiddenText = string.Join("\n", spaces.Select(s => s[0] + " Hello" + s[1] + "World"));
            Assert.Equal(hiddenText, Text("hidden_whitespace.pdf", 1, true));

            var page2 = new List<string> { "4 leading, 3 inner, 2 trailing whitespace chars" };
            foreach (string[] s in spaces)
            {
                page2.Add(s[0]);
                // In the spec the destructured space is undefined here: the leading, inner and trailing whitespace of the
                // page 2 text is dropped (word gaps become a single space).
                page2.Add("Hello World");
            }
            Assert.Equal(string.Join("\n", page2), Text("hidden_whitespace.pdf", 2, true));
            // "World" is moved back over the end of the "o", after its origin.
            Assert.Equal("TJ moves World back by 500 units\n" + hiddenText, Text("hidden_whitespace.pdf", 3, true));
        }
    }
}
