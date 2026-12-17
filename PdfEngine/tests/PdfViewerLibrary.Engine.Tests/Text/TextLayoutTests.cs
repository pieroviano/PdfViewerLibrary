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
    }
}
