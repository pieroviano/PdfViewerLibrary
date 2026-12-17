using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Text;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    /// <summary>How characters become words: spaces, gaps, overlaps, font and baseline changes.</summary>
    public class TextWordBuildingTests
    {
        private static TextChar C(string s, double x, double y = 0, double w = 5, double fs = 10)
        {
            TextChar c = new TextChar(s, x, y, w, fs * 1.2, fs);
            c.Baseline = y + fs;
            c.IsSpace = s == " ";
            return c;
        }

        private static string[] Words(params TextChar[] chars)
        {
            return new TextPageLayout(chars).Words.Select(w => w.Text).ToArray();
        }

        [Fact]
        public void ASpaceGlyph_EndsTheWord_AndLeadingTrailingAndRepeatedSpacesMakeNoEmptyWord()
        {
            Assert.Equal(new[] { "ab", "c" }, Words(C(" ", 0), C("a", 5), C("b", 10), C(" ", 15), C(" ", 20), C("c", 25), C(" ", 30)));
        }

        [Fact]
        public void GlyphsTouchingOrSlightlySpaced_StayInOneWord()
        {
            // 1 point (0.1 em) between glyphs: kerning or letter spacing, not a word break.
            Assert.Equal(new[] { "abc" }, Words(C("a", 0), C("b", 6), C("c", 12)));
        }

        [Fact]
        public void AGapWiderThanAFifthOfTheFontSize_StartsANewWord()
        {
            Assert.Equal(new[] { "ab", "c" }, Words(C("a", 0), C("b", 5), C("c", 12.5)));
        }

        [Fact]
        public void AGlyphThatStartsFarBeforeTheEndOfThePreviousOne_StartsANewWord()
        {
            // Text drawn out of order (a backward jump of more than half an em); words are listed in reading order.
            Assert.Equal(new[] { "c", "ab" }, Words(C("a", 20), C("b", 25), C("c", 10)));
        }

        [Fact]
        public void AChangeOfFontSizeOrBaseline_StartsANewWord()
        {
            Assert.Equal(new[] { "a", "b" }, Words(C("a", 0, 0, 5, 10), C("b", 5, 0, 5, 14)));
            Assert.Equal(new[] { "a", "b" }, Words(C("a", 0, 0), C("b", 5, 6)));
        }

        [Fact]
        public void ALigatureGlyph_StaysOneCharacterOfTheWord()
        {
            TextPageLayout l = new TextPageLayout(new[] { C("\uFB01", 0), C("r", 5), C("s", 10), C("t", 15) });

            Assert.Equal("\uFB01rst", l.Words[0].Text);
            Assert.Equal(4, l.Words[0].Length);
        }

        [Fact]
        public void TheWordBounds_AreTheUnionOfTheGlyphBoxes_TruncatedFieldByField()
        {
            TextChar a = new TextChar("a", 10.9, 20.9, 5.9, 10.9, 10);
            TextChar b = new TextChar("b", 16.8, 20.9, 4.95, 10.9, 10);
            a.Baseline = b.Baseline = 30;
            TextWord w = new TextPageLayout(new[] { a, b }).Words[0];

            Assert.Equal(10.9, w.X, 6);
            Assert.Equal(10.85, w.Width, 6);
            Assert.Equal(new[] { 10, 20, 10, 10 }, new[] { w.BoundsX, w.BoundsY, w.BoundsWidth, w.BoundsHeight });
        }

        [Fact]
        public void TheWordTakesFontColourAndSizeFromItsFirstGlyph()
        {
            TextChar a = C("a", 0);
            a.FontName = "Helvetica";
            a.Color = 0x112233;
            TextChar b = C("b", 5);
            b.FontName = "Other";
            b.Color = 0;
            TextWord w = new TextPageLayout(new[] { a, b }).Words.Single();

            Assert.Equal("Helvetica", w.FontName);
            Assert.Equal(0x112233, w.Color);
            Assert.Equal(10.0, w.FontSize);
        }

        [Fact]
        public void VerticalText_BreaksWordsAlongItsOwnDirection()
        {
            // Top to bottom text: glyph boxes stacked along y.
            TextChar a = new TextChar("a", 100, 0, 10, 5, 10) { Rotation = 1, Baseline = 100 };
            TextChar b = new TextChar("b", 100, 5, 10, 5, 10) { Rotation = 1, Baseline = 100 };
            TextChar c = new TextChar("c", 100, 20, 10, 5, 10) { Rotation = 1, Baseline = 100 };

            Assert.Equal(new[] { "ab", "c" }, Words(a, b, c));
        }

        [Fact]
        public void GlyphsOfDifferentDirections_NeverShareAWord()
        {
            TextChar a = C("a", 0);
            TextChar b = C("b", 5);
            b.Rotation = 2;

            Assert.Equal(new[] { "a", "b" }, Words(a, b));
        }
    }
}
