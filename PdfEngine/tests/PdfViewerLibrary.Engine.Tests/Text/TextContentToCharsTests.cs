using System.Linq;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Text;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    public class TextContentToCharsTests
    {
        private static TextContent Content(params TextItem[] items)
        {
            TextContent c = new TextContent();
            foreach (TextItem i in items) c.Items.Add(i);
            c.Styles["f1"] = new TextStyle { FontFamily = "Helvetica", Ascent = 0.75, Descent = -0.25 };
            return c;
        }

        private static TextItem Item(string str, double x, double y, double size, double width, bool eol = false)
        {
            return new TextItem { Str = str, Dir = "ltr", Width = width, Height = size, FontName = "f1", HasEOL = eol, Transform = new[] { size, 0, 0, size, x, y } };
        }

        private static readonly double[] Flip = TextContentToChars.UnrotatedViewport(792, 0, 0);

        [Fact]
        public void VerticalItem_AdvancesDownTheGlyphsAndIsRotation1()
        {
            TextItem item = new TextItem { Str = "abc", Dir = "ttb", Width = 10, Height = 30, FontName = "f1", Transform = new double[] { 10, 0, 0, 10, 100, 700 } };
            var chars = TextContentToChars.Convert(Content(item), Flip, (it, st, ch) => 1);

            Assert.Equal(new[] { 1, 1, 1 }, chars.Select(c => c.Rotation).ToArray());
            Assert.Equal(10.0, chars[0].Height, 6);
            Assert.True(chars[1].Bottom > chars[0].Bottom);
            Assert.Equal(10.0, chars[1].Bottom - chars[0].Bottom, 6);
            Assert.Equal(10.0, chars[2].Bottom - chars[1].Bottom, 6);
        }

        [Fact]
        public void RtlItem_StrIsInVisualOrderAndRunsLeftToRightFromTheOrigin()
        {
            // pdf.js reverses logical RTL runs to visual order and moves the origin to the left end.
            TextItem item = new TextItem { Str = "cba", Dir = "rtl", Width = 30, Height = 10, FontName = "f1", Transform = new double[] { 10, 0, 0, 10, 100, 700 } };
            var chars = TextContentToChars.Convert(Content(item), Flip, (it, st, ch) => 1);

            Assert.Equal(new[] { "c", "b", "a" }, chars.Select(c => c.Unicode).ToArray());
            Assert.Equal(new[] { 100.0, 110.0, 120.0 }, chars.Select(c => c.X).ToArray(), new DoubleComparer());
        }

        [Fact]
        public void EolChar_SitsAtTheEndOfTheLastGlyphAlongItsDirection()
        {
            var h = TextContentToChars.Convert(Content(Item("ab", 10, 700, 10, 10, true)), Flip, (it, st, ch) => 1);
            Assert.Equal(h[1].Right, h[2].X, 6);
            Assert.Equal(0.0, h[2].Width, 6);

            TextItem v = new TextItem { Str = "ab", Dir = "ttb", Width = 10, Height = 20, FontName = "f1", HasEOL = true, Transform = new double[] { 10, 0, 0, 10, 100, 700 } };
            var vc = TextContentToChars.Convert(Content(v), Flip, (it, st, ch) => 1);
            Assert.Equal(vc[1].Bottom, vc[2].Y, 6);
            Assert.Equal(0.0, vc[2].Height, 6);
        }

        [Fact]
        public void AnItem_IsSplitInProportionToTheAdvanceCallback()
        {
            TextCharAdvance widths = (item, style, ch) => ch == "i" ? 1 : 3;
            var chars = TextContentToChars.Convert(Content(Item("iXi", 100, 700, 10, 50)), Flip, widths);

            Assert.Equal(new[] { "i", "X", "i" }, chars.Select(c => c.Unicode).ToArray());
            Assert.Equal(new[] { 100.0, 110.0, 140.0 }, chars.Select(c => c.X).ToArray(), new DoubleComparer());
            Assert.Equal(new[] { 10.0, 30.0, 10.0 }, chars.Select(c => c.Width).ToArray(), new DoubleComparer());
            Assert.Equal(new[] { 0, 0, 0 }, chars.Select(c => c.Rotation).ToArray());
        }

        [Fact]
        public void TheBoxUsesTheFontAscentAndDescent_AndTheViewportFlipsY()
        {
            var chars = TextContentToChars.Convert(Content(Item("a", 100, 700, 10, 5)), Flip);

            // Baseline at y=700 (user space) is 92 from the top; ascent .75 and descent .25 of 10 pt.
            Assert.Equal(92 - 7.5, chars[0].Y, 6);
            Assert.Equal(10.0, chars[0].Height, 6);
            Assert.Equal(92.0, chars[0].Baseline, 6);
            Assert.Equal(10.0, chars[0].FontSize, 6);
            Assert.Equal("Helvetica", chars[0].FontName);
        }

        [Fact]
        public void AnEmptyItemWithEol_EndsTheWord()
        {
            var chars = TextContentToChars.Convert(Content(Item("ab", 10, 700, 10, 10), Item("", 20, 700, 10, 0, true), Item("cd", 20, 700, 10, 10)), Flip);

            Assert.Equal(new[] { "ab", "cd" }, new TextPageLayout(chars).Words.Select(w => w.Text).ToArray());
        }

        [Fact]
        public void AStandardFont_GivesThePitchOfItsLongestLine()
        {
            // Five characters over 25 points: 5 points per column (radial_gradients: the title line decides, not the width table).
            var chars = TextContentToChars.Convert(Content(Item("Hello", 72, 700, 10, 25)), Flip);

            Assert.Equal(0.5428, chars[0].FontAverageWidth, 4);
            Assert.Equal(5.0, new TextPageLayout(chars).Pitch, 3);
        }

        [Fact]
        public void TheFontNameCallback_OverridesTheStyleFamily()
        {
            var chars = TextContentToChars.Convert(Content(Item("Hello", 72, 700, 10, 25)), Flip, null, (item, style) => "Courier");

            Assert.Equal("Courier", chars[0].FontName);
            Assert.Equal(0.6, chars[0].FontAverageWidth, 3);
        }

        [Fact]
        public void EndOfLine_AddsAZeroWidthSpaceThatEndsTheWord()
        {
            var chars = TextContentToChars.Convert(Content(Item("ab", 10, 700, 10, 10, true), Item("cd", 20, 700, 10, 10)), Flip);

            Assert.Equal(new[] { "a", "b", " ", "c", "d" }, chars.Select(c => c.Unicode).ToArray());
            Assert.True(chars[2].IsSpace);
            Assert.Equal(0.0, chars[2].Width);
            Assert.Equal(new[] { "ab", "cd" }, new TextPageLayout(chars).Words.Select(w => w.Text).ToArray());
        }

        [Fact]
        public void TwoItemsOfTheSameLine_FormWordsLikeTheContentStreamWouldPlaceThem()
        {
            // "Hello " then "World" with a space glyph item between them.
            var chars = TextContentToChars.Convert(Content(Item("Hello", 72, 700, 12, 30), Item(" ", 102, 700, 12, 3), Item("World", 105, 700, 12, 30)), Flip);
            TextPageLayout l = new TextPageLayout(chars, new TextPageGeometry(612, 792, 0));

            Assert.Equal("Hello World\r\n\f", l.Text);
        }

        [Fact]
        public void RotatedViewport_GivesRotatedChars()
        {
            // /Rotate 90 on a 612x792 page: user (x,y) -> displayed (y, x), so text running along +x runs down the page.
            double[] v = { 0, 1, 1, 0, 0, 0 };
            var chars = TextContentToChars.Convert(Content(Item("ab", 100, 200, 10, 10)), v);

            Assert.All(chars, c => Assert.Equal(1, c.Rotation));
            Assert.Equal(200 - 2.5, chars[0].X, 6);
            Assert.Equal(100.0, chars[0].Y, 6);
            Assert.Equal(5.0, chars[0].Height, 6);
        }

        [Fact]
        public void EmptyItemsAndMarkedContent_Produce_NoChars()
        {
            TextContent c = Content(Item("", 0, 0, 10, 0));
            c.Items.Add(new TextMarkedContent { Type = "beginMarkedContent" });

            Assert.Empty(TextContentToChars.Convert(c, Flip));
        }

        private sealed class DoubleComparer : System.Collections.Generic.IEqualityComparer<double>
        {
            public bool Equals(double a, double b) { return System.Math.Abs(a - b) < 1e-6; }
            public int GetHashCode(double d) { return 0; }
        }
    }
}
