using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Text;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    public class TextLayoutTests
    {
        // The two lines of TestPdfBuilder page 1: 24 pt Helvetica at (72, 700) and (72, 660) of a 612 x 792 page.
        private static List<TextChar> BuilderPage1()
        {
            return TextTestHelper.Concat(
                TextTestHelper.Run("Hello Alpha World", 72, 92, 24),
                TextTestHelper.Run("Second line beta", 72, 132, 24));
        }

        private static List<TextChar> Plain(params string[] unused)
        {
            return new List<TextChar>();
        }

        [Fact]
        public void DiagonalGlyphs_KeepThePhysicalTextLinear()
        {
            List<TextChar> chars = new List<TextChar>();
            for (int i = 0; i < 5000; i++)
            {
                TextChar c = new TextChar("a", 0.1 * i, 10 * i, 0.05, 8, 8);
                c.Baseline = 10 * i + 7;
                c.FontName = "Helvetica";
                chars.Add(c);
            }
            TextLayoutOptions o = new TextLayoutOptions();
            o.PitchOverride = 4;
            TextPageLayout l = new TextPageLayout(chars, new TextPageGeometry(612, 792, 0), o);

            Assert.True(l.Text.Length < 200 * chars.Count, "length " + l.Text.Length);
        }

        [Fact]
        public void Words_HaveTheBoundsOfTheReferenceEngine()
        {
            TextPageLayout l = new TextPageLayout(BuilderPage1(), new TextPageGeometry(612, 792, 0));

            // words-001.json of _testpdfbuilder: Alpha 133,74,61,22  World 201,74,62,22  Second 72,114,81,22 ...
            Assert.Equal(new[] { "Hello", "Alpha", "World", "Second", "line", "beta" }, l.Words.Select(w => w.Text).ToArray());
            Assert.Equal(new[] { 72, 74, 54, 22 }, Bounds(l.Words[0]));
            Assert.Equal(new[] { 133, 74, 61, 22 }, Bounds(l.Words[1]));
            Assert.Equal(new[] { 201, 74, 62, 22 }, Bounds(l.Words[2]));
            Assert.Equal(new[] { 72, 114, 81, 22 }, Bounds(l.Words[3]));
            Assert.Equal(new[] { 160, 114, 37, 22 }, Bounds(l.Words[4]));
            Assert.Equal(new[] { 204, 114, 46, 22 }, Bounds(l.Words[5]));
            Assert.Equal(5, l.Words[1].Length);
            Assert.Equal(24.0, l.Words[1].FontSize);
        }

        private static int[] Bounds(TextWord w)
        {
            return new[] { w.BoundsX, w.BoundsY, w.BoundsWidth, w.BoundsHeight };
        }

        [Fact]
        public void PageText_IsThePhysicalLayoutEndingWithAFormFeed()
        {
            TextPageLayout l = new TextPageLayout(BuilderPage1(), new TextPageGeometry(612, 792, 0));

            Assert.Equal("Hello Alpha World\r\nSecond line beta\r\n\f", l.Text);
            Assert.Equal(l.Text, l.ExportText(true));
        }

        [Fact]
        public void ReadingOrderText_JoinsTheLinesOfABlockWithASpaceAndEndsTheBlockWithABlankLine()
        {
            TextPageLayout l = new TextPageLayout(BuilderPage1(), new TextPageGeometry(612, 792, 0));

            Assert.Equal("Hello Alpha World Second line beta\r\n\r\n\f", l.ReadingOrderText);
            Assert.Equal(l.ReadingOrderText, l.ExportText(false));
        }

        [Fact]
        public void EmptyPage_IsAFormFeed()
        {
            TextPageLayout l = new TextPageLayout(new TextChar[0]);

            Assert.Equal("\f", l.Text);
            Assert.Equal("\f", l.ReadingOrderText);
            Assert.Empty(l.Words);
        }

        [Fact]
        public void ExportText_OfADocumentConcatenatesThePages()
        {
            TextPageLayout a = new TextPageLayout(TextTestHelper.Run("One", 72, 100, 12));
            TextPageLayout empty = new TextPageLayout(new TextChar[0]);

            Assert.Equal("One\r\n\f\f", TextPageLayout.ExportText(new[] { a, empty }, true));
            Assert.Equal("One\r\n\r\n\f\f", TextPageLayout.ExportText(new[] { a, empty }, false));
        }

        [Fact]
        public void RotatedPage_ReadsTheTextAlongItsOwnDirection()
        {
            // TestPdfBuilder page 2: 595 x 842 with /Rotate 90, the content is written upright on the unrotated page, so the
            // displayed words are vertical (words-002.json: Alpha 655,72,22,61  again 655,140,22,58  Two 695,164,22,45
            // gamma 695,216,22,80) and the text is still read as two ordinary lines.
            List<TextChar> chars = TextTestHelper.Concat(
                TextTestHelper.RunRotated90("Chapter Two gamma", 72, 142, 24, 842),
                TextTestHelper.RunRotated90("Alpha again", 72, 182, 24, 842));
            TextPageLayout l = new TextPageLayout(chars, new TextPageGeometry(595, 842, 90));

            Assert.Equal("Chapter Two gamma\r\nAlpha again\r\n\f", l.Text);
            Assert.Equal("Chapter Two gamma Alpha again\r\n\r\n\f", l.ReadingOrderText);
            TextWord alpha = l.Words.Single(w => w.Text == "Alpha");
            Assert.Equal(new[] { 655, 72, 22, 61 }, Bounds(alpha));
            Assert.Equal(new[] { 655, 140, 22, 58 }, Bounds(l.Words.Single(w => w.Text == "again")));
            Assert.Equal(new[] { 695, 164, 22, 45 }, Bounds(l.Words.Single(w => w.Text == "Two")));
            Assert.Equal(new[] { 695, 216, 22, 80 }, Bounds(l.Words.Single(w => w.Text == "gamma")));
        }

        [Fact]
        public void RotatedPageWithUprightText_IsReadAsOrdinaryLines()
        {
            // rotation.pdf page 2 (/Rotate 90) has its content written sideways, so the displayed text is horizontal.
            List<TextChar> chars = TextTestHelper.Concat(
                TextTestHelper.Run("This is my second page.", 72, 100, 12),
                TextTestHelper.Run("Second line here.", 72, 114, 12));
            TextPageLayout l = new TextPageLayout(chars, new TextPageGeometry(612, 792, 90));

            Assert.Equal("This is my second page.\r\nSecond line here.\r\n\f", l.Text);
        }

        private static string Layout(params List<TextChar>[] runs)
        {
            return new TextPageLayout(TextTestHelper.Concat(runs)).Text;
        }

        [Theory]
        [InlineData(10, 0)]
        [InlineData(12, 0)]
        [InlineData(19.9, 0)]
        [InlineData(21, 1)]
        [InlineData(26.5, 1)]
        [InlineData(30.5, 2)]
        [InlineData(36, 2)]
        [InlineData(47, 3)]
        [InlineData(57, 4)]
        [InlineData(200, 4)]
        public void BlankLines_FollowTheBaselineDistanceInFontSizes(double distance, int blanks)
        {
            // Evidence: 10 pt rows 12/13 apart give no blank line, 21..26 one, 30..37 two, 47 three, 57 and more four.
            string text = Layout(TextTestHelper.Run("Top", 72, 100, 10), TextTestHelper.Run("Bottom", 72, 100 + distance, 10));

            Assert.Equal("Top\r\n" + string.Concat(Enumerable.Repeat("\r\n", blanks)) + "Bottom\r\n\f", text);
        }

        [Fact]
        public void BlankLines_UseTheFontSizeOfTheRowAbove()
        {
            // 10 pt then 16 pt, 47 points apart: 4.7 line heights of the row above give three blank lines (2.9 would give one).
            string text = Layout(TextTestHelper.Run("Small", 72, 100, 10), TextTestHelper.Run("Large", 72, 147, 16));

            Assert.Equal("Small\r\n\r\n\r\n\r\nLarge\r\n\f", text);
        }

        [Fact]
        public void TextBeyondTheEndOfTheLineAbove_StartsThreeColumnsAfterIt()
        {
            // Probe on the reference engine: a word far to the right of a shorter line above sits 3 columns after that line
            // (Courier 30 characters, then A and B at any x beyond its end: B in column 33), not at its natural column.
            List<TextChar> a = TextTestHelper.Run("abc", 50, 100, 10);
            List<TextChar> b = TextTestHelper.Run("abc", 50 + 5 * 10.0, 112, 10);
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(a, b));

            Assert.Equal("abc\r\n" + new string(' ', 6) + "abc\r\n\f", l.Text);
        }

        [Fact]
        public void Indentation_WithinTheTextAbove_IsTheDistanceFromTheLeftmostTextInColumns()
        {
            List<TextChar> a = TextTestHelper.Run("abcdefghijklmnopqrstuvwxyz", 50, 100, 10);
            List<TextChar> b = TextTestHelper.Run("abc", 50 + 5 * 10.0, 112, 10);
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(a, b));

            int indent = (int)Math.Floor(50.0 / l.Pitch);
            Assert.Equal("abcdefghijklmnopqrstuvwxyz\r\n" + new string(' ', indent) + "abc\r\n\f", l.Text);
            Assert.True(indent >= 8 && indent <= 12, "indent " + indent);
        }

        [Fact]
        public void WordsCloserThanTheGlueGap_AreSeparatedByOneSpace_FartherOnesByTheirColumn()
        {
            // "one" ends at about x=35; "two" starts 0.5 em later (glued), "three" 2 em after "two" (column position).
            double end1, end2;
            List<TextChar> one = TextTestHelper.Run("one", 20, 100, 10, out end1);
            List<TextChar> two = TextTestHelper.Run("two", end1 + 5, 100, 10, out end2);
            List<TextChar> three = TextTestHelper.Run("three", end2 + 20, 100, 10);
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(one, two, three));
            string line = l.Text.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];

            Assert.StartsWith("one two", line);
            int gap = line.Length - "one two".Length - "three".Length;
            Assert.True(gap >= 3, "gap of " + gap + " columns");
            Assert.EndsWith("three", line);
        }

        [Fact]
        public void TextOfOneRow_IsMergedAcrossFontSizes()
        {
            // Words of 24 pt and 13 pt on one baseline are one row (issue2948: "CSS awesomeness ... little mind").
            double end;
            List<TextChar> big = TextTestHelper.Run("big ", 20, 100, 24, out end);
            List<TextChar> small = TextTestHelper.Run("small", end, 100, 13);

            Assert.Equal("big small\r\n\f", Layout(big, small));
        }

        [Fact]
        public void AnInvisibleLineAtTheLeftEdge_PushesTheOtherLinesRight()
        {
            // alphatrans/blendmode: an invisible 1 pt line "Powered by TCPDF (www.tcpdf.org)" (32 chars) at x=2.83 in the
            // bottom left corner; all the visible text starts at column 35 (32 + 3), not at column 5.
            List<TextChar> tiny = TextTestHelper.Run("Powered by TCPDF (www.tcpdf.org)", 2.83, 840, 1);
            List<TextChar> red = TextTestHelper.Concat(TextTestHelper.Run("Red: stroke=1", 31.19, 40, 12), TextTestHelper.Run("Green: fill=1 and more", 31.19, 80, 12));
            string[] lines = Layout(red, tiny).Split(new[] { "\r\n" }, StringSplitOptions.None);

            Assert.Equal(new string(' ', 35) + "Red: stroke=1", lines[0]);
            Assert.Equal("Powered by TCPDF (www.tcpdf.org)", lines[lines.Length - 2]);
        }

        [Fact]
        public void TwoTextColumns_StartThreeColumnsAfterTheEndOfTheFirstHoweverFarApart()
        {
            // Probe: "A" at x=100, "B" at x=200, 300 or 450 on the same line: B in column 4 every time.
            foreach (double x in new[] { 100.0, 300.0, 500.0 })
            {
                List<TextChar> left = TextTestHelper.Run("ab", 10, 100, 10);
                List<TextChar> right = TextTestHelper.Run("cd", x, 100, 10);
                string line = Layout(left, right).Split(new[] { "\r\n" }, StringSplitOptions.None)[0];

                Assert.Equal("ab   cd", line);
            }
        }

        [Fact]
        public void ReadingOrder_BreaksTheLineWhenTheFontSizeChanges()
        {
            // nested_outline: a 24 pt heading, then 12 pt text of the same block.
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("Introduction", 72, 100, 24),
                TextTestHelper.Run("Content for Introduction", 72, 137, 12)));

            Assert.Equal("Introduction\r\nContent for Introduction\r\n\r\n\f", l.ReadingOrderText);
        }

        [Fact]
        public void ReadingOrder_StartsANewBlockAfterALargeVerticalGap()
        {
            // standard_fonts: 4.7 line heights between "www.tcpdf.org" and "FONT:" start a new block.
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("www.tcpdf.org", 72, 100, 10),
                TextTestHelper.Run("FONT: courier", 72, 147, 10)));

            Assert.Equal("www.tcpdf.org\r\n\r\nFONT: courier\r\n\r\n\f", l.ReadingOrderText);
        }

        [Fact]
        public void ReadingOrder_JoinsAHyphenatedWord_OnlyBeforeALowerCaseLetter()
        {
            TextLayoutOptions on = new TextLayoutOptions();
            on.Dehyphenate = true;
            TextPageLayout joined = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("a hyphen-", 72, 100, 10), TextTestHelper.Run("ated word", 72, 112, 10)), default(TextPageGeometry), on);
            TextPageLayout kept = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("see Fig-", 72, 100, 10), TextTestHelper.Run("Ure two", 72, 112, 10)), default(TextPageGeometry), on);

            Assert.Equal("a hyphenated word\r\n\r\n\f", joined.ReadingOrderText);
            Assert.Equal("see Fig- Ure two\r\n\r\n\f", kept.ReadingOrderText);
            Assert.Equal("a hyphen-\r\nated word\r\n\f", joined.Text);
        }

        [Fact]
        public void Dehyphenation_IsOffByDefault()
        {
            Assert.False(new TextLayoutOptions().Dehyphenate);
        }

        [Fact]
        public void ReadingOrder_CanKeepTheHyphen()
        {
            TextLayoutOptions o = new TextLayoutOptions();
            o.Dehyphenate = false;
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("a hyphen-", 72, 100, 10), TextTestHelper.Run("ated word", 72, 112, 10)), default(TextPageGeometry), o);

            Assert.Equal("a hyphen- ated word\r\n\r\n\f", l.ReadingOrderText);
        }

        [Fact]
        public void Words_AreInReadingOrder_TopToBottomLeftToRight()
        {
            TextPageLayout l = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("second", 72, 130, 12),
                TextTestHelper.Run("right", 200, 100, 12),
                TextTestHelper.Run("left", 72, 100, 12)));

            Assert.Equal(new[] { "left", "right", "second" }, l.Words.Select(w => w.Text).ToArray());
        }
    }
}
