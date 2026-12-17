// Tests of text drawing in the page renderer: glyph outlines of a TrueType font, advances and spacing, the text
// rendering modes, text clipping, and Type 3 glyphs.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Tests.Fonts;
using NSubstitute;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;
using T = PdfViewerLibrary.Engine.Tests.Fonts.FontTestData;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class CanvasTextTests
    {
        /// <summary>A TrueType font (1000 units per em) whose glyph 1 is the box 0..500 x 0..700.</summary>
        private static Font BoxFont()
        {
            byte[] glyph = T.SimpleGlyph(new[]
            {
                new[] { new GPoint(0, 0, true), new GPoint(500, 0, true), new GPoint(500, 700, true), new GPoint(0, 700, true) },
            }, false);
            if ((glyph.Length & 1) != 0)
            {
                System.Array.Resize(ref glyph, glyph.Length + 1);
            }
            byte[] file = TrueTypeBuilder.Build(2, TrueTypeBuilder.Format12(new[] { new[] { 0x41L, 0x41L, 1L } }), 3, 1,
                new[] { new byte[0], glyph });
            var p = new FontProperties
            {
                Type = "TrueType",
                Composite = false,
                LoadedName = "font",
                Differences = new Dictionary<int, string>(),
                DefaultEncoding = new string[0],
                FirstChar = 0,
                LastChar = 0xffff,
                CapHeight = 800,
                Ascent = 800,
                Descent = 0,
                ToUnicode = new IdentityToUnicodeMap(0, 0xffff),
                Widths = new Dictionary<int, double>(),
                DefaultWidth = 0,
            };
            return new Font("TestFont", new PdfViewerLibrary.Engine.Core.Stream(file), p);
        }

        private static Glyph Box(double width = 600, bool space = false)
        {
            return new Glyph { GlyphId = 1, Width = width, IsInFont = true, IsSpace = space };
        }

        private static CanvasRenderServices Services(Font font)
        {
            var store = new DictionaryObjectStore();
            store.Set("g_font", font);
            return new CanvasRenderServices { Objects = store, ThrowOnError = true };
        }

        private static OpBuilder Text(double size, double x, double y, params object[] glyphs)
        {
            return new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", size)
                .TextMatrix(1, 0, 0, 1, x, y).Op(Ops.ShowText, new object[] { glyphs });
        }

        private static DibBitmap Render(OpBuilder b, Font font = null)
        {
            return K.Render(b, 100, 100, null, Services(font ?? BoxFont()));
        }

        [Fact]
        public void TheFontOutlineIsTheBox()
        {
            GlyphOutline o = BoxFont().GetGlyphOutline(1);
            Assert.NotNull(o);
            float[] path = o.GetPath();
            Assert.Equal(0.5f, path[4], 4);
            Assert.Equal(0.7f, path[8], 4);
        }

        [Fact]
        public void GlyphsAreFilledAtTheTextPositionAndAdvance()
        {
            DibBitmap bmp = Render(Text(20, 10, 50, Box(), Box()).Op(Ops.EndText));
            // Glyph size 10 x 14 at size 20; advance 600 units = 12.
            Assert.Equal(K.Black, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 19, 63));
            Assert.Equal(K.White, K.Cell(bmp, 20, 50));
            Assert.Equal(K.White, K.Cell(bmp, 10, 64));
            Assert.Equal(K.White, K.Cell(bmp, 9, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 22, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 31, 63));
            Assert.Equal(K.White, K.Cell(bmp, 21, 50));
            Assert.Equal(K.White, K.Cell(bmp, 32, 50));
            Assert.Equal(2 * 10 * 14, K.Histogram(bmp)[K.Black]);
        }

        [Fact]
        public void TextUsesTheFillColourAndAlpha()
        {
            var b = new OpBuilder().Fill("#ff0000").GState(OpBuilder.G("ca", 0.5)).Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(1, 0, 0, 1, 10, 50).Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            Assert.True(K.Near(K.Cell(bmp, 15, 55), 0xFFFF8080, 3), K.Cell(bmp, 15, 55).ToString("X"));
        }

        [Fact]
        public void NumbersInTheArrayMoveTheTextPosition()
        {
            // A TJ adjustment of -1000 moves right by one em (20); +500 moves left by half an em.
            DibBitmap bmp = Render(Text(20, 10, 50, Box(), -1000.0, Box()).Op(Ops.EndText));
            Assert.Equal(K.Black, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 42, 50));
            Assert.Equal(K.White, K.Cell(bmp, 41, 50));
            DibBitmap back = Render(Text(20, 20, 50, Box(), 500.0, Box()).Op(Ops.EndText));
            // Second glyph at 20 + 12 - 10 = 22.
            Assert.Equal(K.Black, K.Cell(back, 22, 50));
        }

        [Fact]
        public void CharacterAndWordSpacing()
        {
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0).Op(Ops.SetCharSpacing, 3.0).Op(Ops.SetWordSpacing, 5.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box(), Box(600, true), Box() } });
            DibBitmap bmp = Render(b);
            // Advances: 12 + 3, then 12 + 3 + 5 for the space glyph: glyphs at 10, 25 and 45.
            Assert.Equal(K.Black, K.Cell(bmp, 25, 50));
            Assert.Equal(K.White, K.Cell(bmp, 44, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 45, 50));
            Assert.Equal(K.White, K.Cell(bmp, 35, 50));
        }

        [Fact]
        public void HorizontalScalingScalesGlyphsAndAdvances()
        {
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0).Op(Ops.SetHScale, 50.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box(), Box() } });
            DibBitmap bmp = Render(b);
            // Glyph 5 wide, advance 6.
            Assert.Equal(K.Black, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 14, 50));
            Assert.Equal(K.White, K.Cell(bmp, 15, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 16, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 20, 50));
            Assert.Equal(K.White, K.Cell(bmp, 21, 50));
        }

        [Fact]
        public void TextRiseMovesTheBaseline()
        {
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0).Op(Ops.SetTextRise, 10.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            Assert.Equal(K.White, K.Cell(bmp, 12, 59));
            Assert.Equal(K.Black, K.Cell(bmp, 12, 60));
            Assert.Equal(K.Black, K.Cell(bmp, 12, 73));
            Assert.Equal(K.White, K.Cell(bmp, 12, 74));
        }

        [Fact]
        public void MoveTextAndNextLine()
        {
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0).Op(Ops.SetLeadingMoveText, 10.0, -30.0)
                .Op(Ops.MoveText, 0.0, 80.0)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } })
                .Op(Ops.NextLine)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            // After "10 -30 TD" the line is at (10,-30), moved by (0,80) to (10,50), then T* goes down 30 to (10,20).
            Assert.Equal(K.Black, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 10, 20));
            Assert.Equal(2 * 140, K.Histogram(bmp)[K.Black]);
        }

        [Fact]
        public void RotatedTextMatrix()
        {
            // Rotated 90 degrees counter clockwise around (50, 10): the glyph occupies x 36..50, y 10..20.
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(0, 1, -1, 0, 50, 10)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            Assert.Equal(K.Black, K.Cell(bmp, 36, 10));
            Assert.Equal(K.Black, K.Cell(bmp, 49, 19));
            Assert.Equal(K.White, K.Cell(bmp, 35, 10));
            Assert.Equal(K.White, K.Cell(bmp, 50, 10));
            Assert.Equal(K.White, K.Cell(bmp, 40, 20));
            Assert.Equal(140, K.Histogram(bmp)[K.Black]);
        }

        [Fact]
        public void NegativeFontSizeMirrorsTheText()
        {
            // A negative size flips the glyph through the origin: it extends to the left and downwards.
            DibBitmap bmp = Render(Text(-20, 50, 50, Box()).Op(Ops.EndText));
            Assert.Equal(K.Black, K.Cell(bmp, 40, 36));
            Assert.Equal(K.Black, K.Cell(bmp, 49, 49));
            Assert.Equal(K.White, K.Cell(bmp, 50, 49));
            Assert.Equal(K.White, K.Cell(bmp, 49, 50));
        }

        [Fact]
        public void GlyphNotInTheFontIsSkippedButAdvances()
        {
            var missing = new Glyph { GlyphId = -1, Width = 600, IsInFont = false };
            DibBitmap bmp = Render(Text(20, 10, 50, missing, Box()).Op(Ops.EndText));
            Assert.Equal(K.White, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 22, 50));
        }

        [Fact]
        public void ZeroFontSizeDrawsNothing()
        {
            DibBitmap bmp = Render(Text(0, 10, 50, Box()).Op(Ops.EndText));
            Assert.Equal(10000, K.Histogram(bmp)[K.White]);
        }

        [Fact]
        public void StrokeModeDrawsOnlyTheOutline()
        {
            var b = new OpBuilder().StrokeColor("#ff0000").Width(2).Op(Ops.SetTextRenderingMode, 1.0).Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 100.0)
                .TextMatrix(1, 0, 0, 1, 20, 10)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            // Glyph 50 x 70 at (20, 10): the edge is red, the middle is untouched.
            Assert.Equal(K.White, K.Cell(bmp, 45, 45));
            Assert.True(K.Near(K.Cell(bmp, 20, 45), K.Red));
            Assert.True(K.Near(K.Cell(bmp, 45, 79), K.Red));
            Assert.True(K.Near(K.Cell(bmp, 69, 45), K.Red));
            Assert.True(K.Near(K.Cell(bmp, 45, 10), K.Red));
        }

        [Fact]
        public void FillStrokeMode()
        {
            var b = new OpBuilder().Fill("#ffff00").StrokeColor("#0000ff").Width(4).Op(Ops.SetTextRenderingMode, 2.0).Op(Ops.BeginText)
                .Op(Ops.SetFont, "g_font", 100.0)
                .TextMatrix(1, 0, 0, 1, 20, 10)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            Assert.Equal(K.Yellow, K.Cell(bmp, 45, 45));
            Assert.True(K.Near(K.Cell(bmp, 20, 45), K.Blue));
            Assert.True(K.Near(K.Cell(bmp, 18, 45), K.Blue));
        }

        [Fact]
        public void InvisibleModeDrawsNothing()
        {
            var b = new OpBuilder().Op(Ops.SetTextRenderingMode, 3.0).Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            Assert.Equal(10000, K.Histogram(Render(b))[K.White]);
        }

        [Fact]
        public void InvisibleModeStillAdvances()
        {
            var b = new OpBuilder().Op(Ops.SetTextRenderingMode, 3.0).Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } })
                .Op(Ops.SetTextRenderingMode, 0.0)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            Assert.Equal(K.White, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 22, 50));
        }

        [Fact]
        public void ClipModeClipsTheFollowingPaintingToTheGlyphs()
        {
            var b = new OpBuilder().Op(Ops.SetTextRenderingMode, 7.0).Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box(), Box() } })
                .Op(Ops.EndText)
                .Fill("#00ff00").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = Render(b);
            Assert.Equal(K.Green, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Green, K.Cell(bmp, 31, 63));
            Assert.Equal(K.White, K.Cell(bmp, 20, 50));
            Assert.Equal(K.White, K.Cell(bmp, 10, 64));
            Assert.Equal(280, K.Histogram(bmp)[K.Green]);
        }

        [Fact]
        public void FillAndClipMode()
        {
            var b = new OpBuilder().Fill("#ff0000").Op(Ops.SetTextRenderingMode, 4.0).Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } })
                .Op(Ops.EndText)
                .Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = Render(b);
            // Filled red first, then everything is clipped to the glyph and painted blue over it.
            Assert.Equal(K.Blue, K.Cell(bmp, 12, 55));
            Assert.Equal(140, K.Histogram(bmp)[K.Blue]);
            Assert.False(K.Histogram(bmp).ContainsKey(K.Red));
        }

        [Fact]
        public void TextInsideHiddenOptionalContentIsNotDrawnButAdvances()
        {
            var oc = Substitute.For<IOptionalContentVisibility>();
            oc.IsVisible(Arg.Any<object>()).Returns(false);
            var store = new DictionaryObjectStore();
            store.Set("g_font", BoxFont());
            var b = new OpBuilder().Op(Ops.BeginMarkedContentProps, "OC", "x").Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } }).Op(Ops.EndText).Op(Ops.EndMarkedContent);
            DibBitmap bmp = K.Render(b, 100, 100, null, new CanvasRenderServices { Objects = store, OptionalContent = oc, ThrowOnError = true });
            Assert.Equal(10000, K.Histogram(bmp)[K.White]);
        }

        [Fact]
        public void SetFontStateInGState()
        {
            var b = new OpBuilder().GState(OpBuilder.G("Font", new object[] { "g_font", 20.0 })).Op(Ops.BeginText)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { Box() } });
            DibBitmap bmp = Render(b);
            Assert.Equal(K.Black, K.Cell(bmp, 10, 50));
        }

        // ---- Type 3 ----

        private static Type3RenderFont SquareType3(out OperatorList charProc)
        {
            var proc = new OpBuilder();
            // d1: width 100, bbox 0 0 100 100 (glyph space), then a 60 x 80 box.
            proc.Op(Ops.SetCharWidthAndBounds, 100.0, 0.0, 0.0, 0.0, 50.0, 100.0).Rect(Ops.Fill, 0, 0, 60, 80);
            charProc = proc.List;
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.01, 0, 0, 0.01, 0, 0 } };
            font.CharProcOperatorLists["sq"] = proc.List;
            return font;
        }

        [Fact]
        public void Type3GlyphsRunTheirOperatorList()
        {
            OperatorList proc;
            Type3RenderFont font = SquareType3(out proc);
            var store = new DictionaryObjectStore();
            store.Set("g_t3", font);
            var glyph = new Glyph { OperatorListId = "sq", Width = 100, IsInFont = true };
            var b = new OpBuilder().Fill("#ff0000").Op(Ops.BeginText).Op(Ops.SetFont, "g_t3", 10.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { glyph, glyph } });
            DibBitmap bmp = K.Render(b, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            // Scale 0.1: the box is 6 x 8 (clipped by the 50 unit bbox to 5 x 8); advance 10.
            Assert.Equal(K.Red, K.Cell(bmp, 10, 50));
            Assert.Equal(K.Red, K.Cell(bmp, 14, 57));
            Assert.Equal(K.White, K.Cell(bmp, 15, 50));
            Assert.Equal(K.White, K.Cell(bmp, 10, 58));
            Assert.Equal(K.Red, K.Cell(bmp, 20, 50));
            Assert.Equal(2 * 5 * 8, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void Type3GlyphDoesNotLeakItsGraphicsState()
        {
            var proc = new OpBuilder().Fill("#0000ff").Op(Ops.Transform, 2.0, 0.0, 0.0, 2.0, 0.0, 0.0).Rect(Ops.Fill, 0, 0, 10, 10);
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.01, 0, 0, 0.01, 0, 0 } };
            font.CharProcOperatorLists["a"] = proc.List;
            var store = new DictionaryObjectStore();
            store.Set("g_t3", font);
            var glyph = new Glyph { OperatorListId = "a", Width = 100, IsInFont = true };
            var b = new OpBuilder().Fill("#ff0000").Op(Ops.BeginText).Op(Ops.SetFont, "g_t3", 10.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { glyph } }).Op(Ops.EndText)
                .Rect(Ops.Fill, 0, 0, 5, 5);
            DibBitmap bmp = K.Render(b, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            Assert.Equal(K.Blue, K.Cell(bmp, 10, 50));
            // The glyph's blue box is 2 x 1 x 10 x 0.1 = 2 pixels wide; afterwards the fill is red again and the CTM is the page's.
            Assert.Equal(K.Red, K.Cell(bmp, 2, 2));
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
        }

        [Fact]
        public void MissingType3CharProcIsSkipped()
        {
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.01, 0, 0, 0.01, 0, 0 } };
            var store = new DictionaryObjectStore();
            store.Set("g_t3", font);
            var glyph = new Glyph { OperatorListId = "nope", Width = 100, IsInFont = true };
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_t3", 10.0)
                .TextMatrix(1, 0, 0, 1, 10, 50)
                .Op(Ops.ShowText, new object[] { new object[] { glyph } });
            DibBitmap bmp = K.Render(b, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            Assert.Equal(10000, K.Histogram(bmp)[K.White]);
        }
    }
}
