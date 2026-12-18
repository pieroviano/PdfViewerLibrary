// Original tests of where glyphs land on the pixel grid (GlyphPlacement) and a regression gate on corpus text pages.
using System;
using System.Collections.Generic;
using Bitmap = System.Drawing.Bitmap;

using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Tests.Fonts;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;
using T = PdfViewerLibrary.Engine.Tests.Fonts.FontTestData;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class GlyphPlacementTests
    {
        [Fact]
        public void UprightTextSnapsTheBaselineDownToTheRowAbove()
        {
            double[] gm = { 10, 0, 0, -10, 5.75, 20.99 };
            Assert.True(GlyphPlacement.SnapBaseline(gm));
            Assert.Equal(20.0, gm[5]);
            Assert.Equal(5.75, gm[4]); // x stays exact
            double[] exact = { 10, 0, 0, -10, 5.75, 21.0 };
            GlyphPlacement.SnapBaseline(exact);
            Assert.Equal(21.0, exact[5]);
            double[] neg = { 10, 0, 0, -10, 0, -0.25 };
            GlyphPlacement.SnapBaseline(neg);
            Assert.Equal(-1.0, neg[5]); // floor, not truncation toward zero
        }

        [Fact]
        public void TextTurnedByAQuarterSnapsTheOtherAxis()
        {
            double[] gm = { 0, 10, 10, 0, 7.8, 3.3 };
            Assert.True(GlyphPlacement.SnapBaseline(gm));
            Assert.Equal(7.0, gm[4]);
            Assert.Equal(3.3, gm[5]);
        }

        [Fact]
        public void SlantedOrRotatedTextIsLeftAlone()
        {
            double[] rotated = { 7.07, 7.07, -7.07, 7.07, 1.5, 2.5 };
            Assert.False(GlyphPlacement.SnapBaseline(rotated));
            Assert.Equal(2.5, rotated[5]);
            Assert.Equal(1.5, rotated[4]);
        }

        [Fact]
        public void ShearedTextKeepsItsBaselineAndSnapsWithUprightNeighbours()
        {
            double[] upright = { 10, 0, 0, -10, 1.5, 20.9 };
            double[] skewed = { 10, 0, 2, -10, 3.5, 20.9 };
            Assert.True(GlyphPlacement.SnapBaseline(upright));
            Assert.True(GlyphPlacement.SnapBaseline(skewed));
            Assert.Equal(20, upright[5]);
            Assert.Equal(upright[5], skewed[5]);
            Assert.Equal(3.5, skewed[4]);
        }

        [Fact]
        public void RoundingErrorBelowARowDoesNotDropAWholePixel()
        {
            double[] gm = { 10, 0, 0, -10, 1.5, 21 - 1e-12 };
            GlyphPlacement.SnapBaseline(gm);
            Assert.Equal(21, gm[5]);
            double[] turned = { 0, 10, -10, 0, 21 - 1e-12, 4.5 };
            GlyphPlacement.SnapBaseline(turned);
            Assert.Equal(21, turned[4]);
            double[] below = { 10, 0, 0, -10, 1.5, 20.99 };
            GlyphPlacement.SnapBaseline(below);
            Assert.Equal(20, below[5]);
        }

        [Fact]
        public void TheOffsetIsAddedAfterTheSnap()
        {
            double[] gm = { 10, 0, 0, -10, 5.75, 20.9 };
            GlyphPlacement.Place(gm, true, -0.375, 0.25);
            Assert.Equal(5.375, gm[4]);
            Assert.Equal(20.25, gm[5]);
            double[] free = { 10, 0, 0, -10, 5.75, 20.9 };
            GlyphPlacement.Place(free, false, -0.375, 0.25);
            Assert.Equal(21.15, free[5], 9);
        }

        [Fact]
        public void TheDefaultOptionsSnapTheBaselineWithTheFittedHorizontalOffset()
        {
            var o = new PageRenderOptions();
            Assert.True(o.TextSnapBaseline);
            Assert.Equal(-0.375, o.TextOffsetX);
            Assert.Equal(0.0, o.TextOffsetY);
            Assert.Equal(-0.625, o.TextOffsetXNoAa);
        }

        // ---- exact pixels with a synthetic box font ----

        private static Font BoxFont()
        {
            byte[] glyph = T.SimpleGlyph(new[]
            {
                new[] { new GPoint(0, 0, true), new GPoint(500, 0, true), new GPoint(500, 700, true), new GPoint(0, 700, true) },
            }, false);
            if ((glyph.Length & 1) != 0) Array.Resize(ref glyph, glyph.Length + 1);
            byte[] file = TrueTypeBuilder.Build(2, TrueTypeBuilder.Format12(new[] { new[] { 0x41L, 0x41L, 1L } }), 3, 1,
                new[] { new byte[0], glyph });
            var p = new FontProperties
            {
                Type = "TrueType", Composite = false, LoadedName = "font", Differences = new Dictionary<int, string>(),
                DefaultEncoding = new string[0], FirstChar = 0, LastChar = 0xffff, CapHeight = 800, Ascent = 800, Descent = 0,
                ToUnicode = new IdentityToUnicodeMap(0, 0xffff), Widths = new Dictionary<int, double>(), DefaultWidth = 0,
            };
            return new Font("TestFont", new PdfViewerLibrary.Engine.Core.Stream(file), p);
        }

        private static DibBitmap RenderBox(double x, double y, bool snap, double offsetX = 0, double offsetY = 0)
        {
            var store = new DictionaryObjectStore();
            store.Set("g_font", BoxFont());
            var services = new CanvasRenderServices
            {
                Objects = store, ThrowOnError = true, TextSnapBaseline = snap, TextOffsetX = offsetX, TextOffsetY = offsetY,
            };
            var b = new OpBuilder().Op(Ops.BeginText).Op(Ops.SetFont, "g_font", 20.0).TextMatrix(1, 0, 0, 1, x, y)
                .Op(Ops.ShowText, new object[] { new object[] { new Glyph { GlyphId = 1, Width = 600, IsInFont = true } } });
            return K.Render(b, 100, 100, null, services);
        }

        [Fact]
        public void SnappedBaselineMakesTheBottomEdgeCrisp()
        {
            // Baseline at y = 50.6 (device row edge 49.4). The 10 x 14 box spans device rows 35.4 .. 49.4 unsnapped.
            DibBitmap free = RenderBox(10, 50.6, false);
            Assert.NotEqual(K.Black, K.Cell(free, 12, 50)); // partial coverage of the bottom row
            DibBitmap snapped = RenderBox(10, 50.6, true);
            // Baseline snaps to device y 49: box rows 35..48 are fully black, the row below and above are white.
            // K.Cell takes PDF y (up): device row r is cell y = 99 - r.
            for (int r = 35; r <= 48; r++) Assert.Equal(K.Black, K.Cell(snapped, 12, 99 - r));
            Assert.Equal(K.White, K.Cell(snapped, 12, 99 - 49));
            Assert.Equal(K.White, K.Cell(snapped, 12, 99 - 34));
            Assert.Equal(14 * 10, K.Histogram(snapped)[K.Black]);
        }

        [Fact]
        public void BaselinesInTheSameRowGiveIdenticalBitmaps()
        {
            DibBitmap a = RenderBox(10, 50.05, true); // device 49.95 -> 49
            DibBitmap b = RenderBox(10, 50.95, true); // device 49.05 -> 49
            Assert.Equal(a.ToBgraBytes(), b.ToBgraBytes());
            DibBitmap c = RenderBox(10, 49.95, true); // device 50.05 -> 50: one row lower
            Assert.NotEqual(a.ToBgraBytes(), c.ToBgraBytes());
            Assert.Equal(K.Black, K.Cell(c, 12, 99 - 49));
        }

        [Fact]
        public void HorizontalPositionIsNotSnapped()
        {
            DibBitmap bmp = RenderBox(10.5, 50, true);
            // Half-covered first and last columns.
            uint left = K.Cell(bmp, 10, 55);
            Assert.True(K.Near(left, 0xFF808080, 3), left.ToString("X"));
            Assert.Equal(K.Black, K.Cell(bmp, 11, 55));
            uint right = K.Cell(bmp, 20, 55);
            Assert.True(K.Near(right, 0xFF808080, 3), right.ToString("X"));
        }

        [Fact]
        public void TheTextOffsetMovesTheSnappedGlyph()
        {
            DibBitmap bmp = RenderBox(10, 50, true, 2, 3); // 2 right, 3 down in device space
            Assert.Equal(K.White, K.Cell(bmp, 11, 55));
            Assert.Equal(K.Black, K.Cell(bmp, 12, 55));
            Assert.Equal(K.Black, K.Cell(bmp, 12, 99 - 52)); // box now rows 39..52
            Assert.Equal(K.White, K.Cell(bmp, 12, 99 - 53));
            Assert.Equal(K.White, K.Cell(bmp, 12, 99 - 38));
        }

        // ---- corpus regression gates (reference renders of the current engine) ----

        private static double MeanDifference(string pdf, int dpi, string variant)
        {
            string refPng = Path.Combine(Corpus.ReferenceDir(), Path.GetFileNameWithoutExtension(pdf), "render-001-" + variant + ".png");
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = !variant.EndsWith("noaa", StringComparison.Ordinal) };
            DibBitmap bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf(pdf), null), 0, options, null);
            byte[] ours = bmp.ToBgraBytes();
            using (var reference = new Bitmap(refPng))
            {
                Assert.Equal(reference.Width, bmp.Width);
                Assert.Equal(reference.Height, bmp.Height);
                long sum = 0;
                for (int y = 0; y < bmp.Height; y++)
                {
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int i = (y * bmp.Width + x) * 4;
                        int a = ours[i + 3];
                        int r = (ours[i + 2] * a + 255 * (255 - a)) / 255;
                        int g = (ours[i + 1] * a + 255 * (255 - a)) / 255;
                        int bl = (ours[i] * a + 255 * (255 - a)) / 255;
                        sum += Math.Abs(r - c.R) + Math.Abs(g - c.G) + Math.Abs(bl - c.B);
                    }
                }
                return sum / (3.0 * bmp.Width * bmp.Height);
            }
        }

        [Theory]
        // Mean absolute channel difference to the reference; measured after the baseline snap (before it, in brackets).
        [InlineData("perf_text_truetype.pdf", 72, "72-aa", 23.0)]   // 22.4 (24.7)
        [InlineData("perf_text_truetype.pdf", 150, "150-aa", 11.6)]  // 11.2 (12.3)
        [InlineData("perf_text_type1.pdf", 72, "72-aa", 5.2)]        // 4.7 (7.1)
        [InlineData("perf_text_cid_truetype.pdf", 150, "150-noaa", 13.0)] // 12.3 (16.7)
        public void TextPagesStayCloseToTheReference(string pdf, int dpi, string variant, double maxDifference)
        {
            Assert.True(MeanDifference(pdf, dpi, variant) <= maxDifference);
        }
    }
}
