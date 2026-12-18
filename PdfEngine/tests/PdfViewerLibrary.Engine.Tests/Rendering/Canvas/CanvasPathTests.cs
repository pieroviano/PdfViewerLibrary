// Tests of the page renderer (CanvasGraphics): fills, strokes, clipping, alpha, transforms, page set up. Operator
// lists are built by hand and the pixels checked exactly.
using System;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using NSubstitute;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class CanvasPathTests
    {
        [Fact]
        public void EmptyListFillsTheBackground()
        {
            DibBitmap bmp = K.Render(new OpBuilder(), 20, 10);
            Assert.Equal(20, bmp.Width);
            Assert.Equal(10, bmp.Height);
            Assert.Equal(200, K.Histogram(bmp)[K.White]);
        }

        [Fact]
        public void BackgroundColourOption()
        {
            DibBitmap bmp = K.Render(new OpBuilder(), 4, 4, new PageRenderOptions { Background = 0xFF336699 });
            Assert.Equal(0xFF336699, Px.Get(bmp, 2, 2));
        }

        [Fact]
        public void FillRectangleCoversExactlyItsPixels()
        {
            var b = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 10, 20, 30, 40);
            DibBitmap bmp = K.Render(b);
            // PDF y 20..60 is device rows 40..79; x 10..39.
            Assert.Equal(K.Red, Px.Get(bmp, 10, 40));
            Assert.Equal(K.Red, Px.Get(bmp, 39, 79));
            Assert.Equal(K.Red, Px.Get(bmp, 25, 60));
            Assert.Equal(K.White, Px.Get(bmp, 9, 40));
            Assert.Equal(K.White, Px.Get(bmp, 40, 79));
            Assert.Equal(K.White, Px.Get(bmp, 10, 39));
            Assert.Equal(K.White, Px.Get(bmp, 39, 80));
            Assert.Equal(30 * 40, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void FillWithoutAntiAliasingHasOnlyTwoColours()
        {
            // A triangle: with anti-aliasing the edge has intermediate colours, without it none.
            var triangle = new float[] { DrawOps.MoveTo, 10, 10, DrawOps.LineTo, 90, 20, DrawOps.LineTo, 40, 90, DrawOps.ClosePath };
            var aa = K.Histogram(K.Render(new OpBuilder().Fill("#000000").Path(Ops.Fill, triangle)));
            var noAa = K.Histogram(K.Render(new OpBuilder().Fill("#000000").Path(Ops.Fill, triangle), 100, 100,
                new PageRenderOptions { AntiAlias = false }));
            Assert.True(aa.Count > 3);
            Assert.Equal(2, noAa.Count);
            Assert.True(noAa.ContainsKey(K.White) && noAa.ContainsKey(K.Black));
        }

        [Fact]
        public void NonZeroAndEvenOddFill()
        {
            float[] outer = OpBuilder.RectBuffer(10, 10, 80, 80);
            float[] inner = OpBuilder.RectBuffer(30, 30, 40, 40);
            float[] both = new float[outer.Length + inner.Length];
            outer.CopyTo(both, 0);
            inner.CopyTo(both, outer.Length);

            DibBitmap nonZero = K.Render(new OpBuilder().Fill("#0000ff").Path(Ops.Fill, both));
            Assert.Equal(K.Blue, K.Cell(nonZero, 50, 50));
            Assert.Equal(K.Blue, K.Cell(nonZero, 15, 15));

            DibBitmap evenOdd = K.Render(new OpBuilder().Fill("#0000ff").Path(Ops.EoFill, both));
            Assert.Equal(K.White, K.Cell(evenOdd, 50, 50));
            Assert.Equal(K.Blue, K.Cell(evenOdd, 15, 15));
            Assert.Equal(80 * 80 - 40 * 40, K.Histogram(evenOdd)[K.Blue]);
        }

        [Fact]
        public void CurvesAreFilled()
        {
            // A circle approximated by 4 beziers, radius 30 at (50, 50).
            float k = 30 * 0.5522847f;
            var circle = new float[]
            {
                DrawOps.MoveTo, 80, 50,
                DrawOps.CurveTo, 80, 50 + k, 50 + k, 80, 50, 80,
                DrawOps.CurveTo, 50 - k, 80, 20, 50 + k, 20, 50,
                DrawOps.CurveTo, 20, 50 - k, 50 - k, 20, 50, 20,
                DrawOps.CurveTo, 50 + k, 20, 80, 50 - k, 80, 50,
                DrawOps.ClosePath,
            };
            DibBitmap bmp = K.Render(new OpBuilder().Fill("#000000").Path(Ops.Fill, circle));
            Assert.Equal(K.Black, K.Cell(bmp, 50, 50));
            Assert.Equal(K.White, K.Cell(bmp, 21, 21));
            int black = K.Histogram(bmp)[K.Black];
            Assert.InRange(black, (int)(Math.PI * 900 * 0.95), (int)(Math.PI * 900));
        }

        [Fact]
        public void QuadraticCurvesAreFilled()
        {
            var shape = new float[] { DrawOps.MoveTo, 10, 10, DrawOps.QuadraticCurveTo, 50, 90, 90, 10, DrawOps.ClosePath };
            DibBitmap bmp = K.Render(new OpBuilder().Fill("#000000").Path(Ops.Fill, shape));
            Assert.Equal(K.Black, K.Cell(bmp, 50, 20));
            // The curve peaks at y = 50 (half way to the control point).
            Assert.Equal(K.White, K.Cell(bmp, 50, 60));
            Assert.Equal(K.Black, K.Cell(bmp, 50, 45));
        }

        [Fact]
        public void StrokeCaps()
        {
            DibBitmap butt = K.Render(new OpBuilder().StrokeColor("#ff0000").Width(10).Op(Ops.SetLineCap, 0.0).Line(Ops.Stroke, 20, 50, 80, 50));
            Assert.Equal(K.Red, K.Cell(butt, 20, 49));
            Assert.Equal(K.Red, K.Cell(butt, 79, 49));
            Assert.Equal(K.White, K.Cell(butt, 19, 49));
            Assert.Equal(K.White, K.Cell(butt, 80, 49));
            Assert.Equal(K.Red, K.Cell(butt, 50, 45));
            Assert.Equal(K.Red, K.Cell(butt, 50, 54));
            Assert.Equal(K.White, K.Cell(butt, 50, 44));
            Assert.Equal(K.White, K.Cell(butt, 50, 55));
            Assert.Equal(60 * 10, K.Histogram(butt)[K.Red]);

            DibBitmap square = K.Render(new OpBuilder().StrokeColor("#ff0000").Width(10).Op(Ops.SetLineCap, 2.0).Line(Ops.Stroke, 20, 50, 80, 50));
            Assert.Equal(K.Red, K.Cell(square, 15, 49));
            Assert.Equal(K.Red, K.Cell(square, 84, 49));
            Assert.Equal(K.White, K.Cell(square, 14, 49));
            Assert.Equal(K.White, K.Cell(square, 85, 49));
            Assert.Equal(70 * 10, K.Histogram(square)[K.Red]);

            DibBitmap round = K.Render(new OpBuilder().StrokeColor("#ff0000").Width(10).Op(Ops.SetLineCap, 1.0).Line(Ops.Stroke, 20, 50, 80, 50));
            Assert.True(K.Near(K.Cell(round, 16, 49), K.Red));
            Assert.Equal(K.White, K.Cell(round, 15, 45));
            Assert.Equal(K.White, K.Cell(round, 14, 49));
        }

        private static DibBitmap Corner(double join)
        {
            return K.Render(new OpBuilder().StrokeColor("#ff0000").Width(10).Op(Ops.SetLineJoin, join).Op(Ops.SetMiterLimit, 10.0)
                .Path(Ops.Stroke, DrawOps.MoveTo, 20, 20, DrawOps.LineTo, 60, 20, DrawOps.LineTo, 60, 60));
        }

        [Fact]
        public void StrokeJoins()
        {
            DibBitmap miter = Corner(0);
            DibBitmap round = Corner(1);
            DibBitmap bevel = Corner(2);
            // The outer corner cell (64, 15) is only covered by a miter join.
            Assert.True(K.Near(K.Cell(miter, 64, 15), K.Red));
            Assert.Equal(K.White, K.Cell(bevel, 64, 15));
            Assert.Equal(K.White, K.Cell(round, 64, 15));
            // The cell (62, 16) is inside the round join and outside the bevel one.
            Assert.True(K.Channel(K.Cell(round, 62, 16), 8) < 30, "round join covers the cell");
            Assert.Equal(K.White, K.Cell(bevel, 62, 16));
            // All of them cover the inner side.
            Assert.Equal(K.Red, K.Cell(bevel, 57, 23));
        }

        [Fact]
        public void MiterLimitTurnsAMiterIntoABevel()
        {
            // A sharp angle: with the default limit of 10 the miter is long, with a limit of 1 it is a bevel.
            float[] path = { DrawOps.MoveTo, 20, 20, DrawOps.LineTo, 80, 50, DrawOps.LineTo, 20, 80 };
            DibBitmap longMiter = K.Render(new OpBuilder().StrokeColor("#000000").Width(6).Op(Ops.SetMiterLimit, 10.0).Path(Ops.Stroke, path));
            DibBitmap bevel = K.Render(new OpBuilder().StrokeColor("#000000").Width(6).Op(Ops.SetMiterLimit, 1.0).Path(Ops.Stroke, path));
            Assert.True(K.Histogram(longMiter)[K.Black] > K.Histogram(bevel)[K.Black]);
            // The miter tip reaches beyond x = 85.
            Assert.True(K.Cell(longMiter, 85, 50) != K.White);
            Assert.Equal(K.White, K.Cell(bevel, 85, 50));
        }

        [Fact]
        public void DashPattern()
        {
            var b = new OpBuilder().StrokeColor("#ff0000").Width(4).Op(Ops.SetDash, new object[] { 10.0, 10.0 }, 0.0)
                .Line(Ops.Stroke, 10, 50, 90, 50);
            DibBitmap bmp = K.Render(b);
            Assert.Equal(K.Red, K.Cell(bmp, 10, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 19, 49));
            Assert.Equal(K.White, K.Cell(bmp, 20, 49));
            Assert.Equal(K.White, K.Cell(bmp, 29, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 30, 49));
            Assert.Equal(K.White, K.Cell(bmp, 40, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 75, 49));
            Assert.Equal(K.White, K.Cell(bmp, 85, 49));
            Assert.Equal(K.White, K.Cell(bmp, 95, 49));
            Assert.Equal(40 * 4, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void DashPhaseShiftsThePattern()
        {
            var b = new OpBuilder().StrokeColor("#ff0000").Width(4).Op(Ops.SetDash, new object[] { 10.0, 10.0 }, 5.0)
                .Line(Ops.Stroke, 10, 50, 90, 50);
            DibBitmap bmp = K.Render(b);
            Assert.Equal(K.Red, K.Cell(bmp, 10, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 14, 49));
            Assert.Equal(K.White, K.Cell(bmp, 15, 49));
            Assert.Equal(K.White, K.Cell(bmp, 24, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 25, 49));
        }

        [Fact]
        public void InvalidDashArrayKeepsThePreviousDashButAppliesThePhase()
        {
            var b = new OpBuilder().StrokeColor("#ff0000").Width(4).Op(Ops.SetDash, new object[] { 10.0, 10.0 }, 0.0)
                .Op(Ops.SetDash, new object[] { 5.0, -1.0 }, 0.0).Line(Ops.Stroke, 10, 50, 90, 50);
            DibBitmap bmp = K.Render(b);
            Assert.Equal(K.Red, K.Cell(bmp, 19, 49));
            Assert.Equal(K.White, K.Cell(bmp, 20, 49));
            Assert.Equal(K.White, K.Cell(bmp, 29, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 30, 49));
            Assert.Equal(40 * 4, K.Histogram(bmp)[K.Red]);

            var shifted = new OpBuilder().StrokeColor("#ff0000").Width(4).Op(Ops.SetDash, new object[] { 10.0, 10.0 }, 0.0)
                .Op(Ops.SetDash, new object[] { 5.0, double.NaN }, 5.0).Line(Ops.Stroke, 10, 50, 90, 50);
            DibBitmap bmp2 = K.Render(shifted);
            Assert.Equal(K.Red, K.Cell(bmp2, 14, 49));
            Assert.Equal(K.White, K.Cell(bmp2, 15, 49));
            Assert.Equal(K.Red, K.Cell(bmp2, 25, 49));
        }

        [Fact]
        public void OddDashArrayIsRepeated()
        {
            // [6] means 6 on, 6 off.
            var b = new OpBuilder().StrokeColor("#ff0000").Width(4).Op(Ops.SetDash, new object[] { 6.0 }, 0.0)
                .Line(Ops.Stroke, 10, 50, 70, 50);
            DibBitmap bmp = K.Render(b);
            Assert.Equal(K.Red, K.Cell(bmp, 10, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 15, 49));
            Assert.Equal(K.White, K.Cell(bmp, 16, 49));
            Assert.Equal(K.White, K.Cell(bmp, 21, 49));
            Assert.Equal(K.Red, K.Cell(bmp, 22, 49));
        }

        [Fact]
        public void ThinLinesAreAtLeastOnePixelWide()
        {
            // pdf.js rescales the stroke so that a width of 0 or 0.1 is still one device pixel wide.
            DibBitmap zero = K.Render(new OpBuilder().StrokeColor("#000000").Width(0).Line(Ops.Stroke, 10, 50.5f, 90, 50.5f));
            DibBitmap thin = K.Render(new OpBuilder().StrokeColor("#000000").Width(0.1).Line(Ops.Stroke, 10, 50.5f, 90, 50.5f));
            Assert.Equal(K.Black, K.Cell(zero, 50, 50));
            Assert.Equal(K.White, K.Cell(zero, 50, 49));
            Assert.Equal(K.White, K.Cell(zero, 50, 51));
            Assert.Equal(K.Black, K.Cell(thin, 50, 50));
            Assert.Equal(K.White, K.Cell(thin, 50, 51));
        }

        [Fact]
        public void LineWidthIsScaledByTheCtm()
        {
            // A width of 2 under a 5x scale is 10 pixels.
            DibBitmap bmp = K.Render(new OpBuilder().StrokeColor("#00ff00").Width(2).Cm(5, 0, 0, 5, 0, 0).Line(Ops.Stroke, 4, 10, 16, 10));
            Assert.Equal(K.Green, K.Cell(bmp, 50, 50));
            Assert.Equal(K.Green, K.Cell(bmp, 50, 45));
            Assert.Equal(K.Green, K.Cell(bmp, 50, 54));
            Assert.Equal(K.White, K.Cell(bmp, 50, 44));
            Assert.Equal(K.White, K.Cell(bmp, 50, 55));
        }

        [Fact]
        public void FillAndStrokeTogether()
        {
            DibBitmap bmp = K.Render(new OpBuilder().Fill("#ffff00").StrokeColor("#000000").Width(4)
                .Rect(Ops.FillStroke, 30, 30, 40, 40));
            Assert.Equal(K.Yellow, K.Cell(bmp, 50, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 28, 50));
            Assert.Equal(K.Black, K.Cell(bmp, 31, 50));
            Assert.Equal(K.White, K.Cell(bmp, 27, 50));
        }

        [Fact]
        public void ClipRestrictsLaterPainting()
        {
            // "W n": clip is applied by the endPath that follows.
            var list = new OpBuilder().Op(Ops.Clip).Rect(Ops.EndPath, 20, 20, 40, 40).Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Blue, K.Cell(bmp, 20, 20));
            Assert.Equal(K.Blue, K.Cell(bmp, 59, 59));
            Assert.Equal(K.White, K.Cell(bmp, 19, 20));
            Assert.Equal(K.White, K.Cell(bmp, 60, 59));
            Assert.Equal(40 * 40, K.Histogram(bmp)[K.Blue]);
        }

        [Fact]
        public void ClipIsPendingUntilThePathIsPainted()
        {
            // "W f": the fill happens first, then the clip applies to what follows.
            var list = new OpBuilder().Fill("#ff0000").Op(Ops.Clip).Rect(Ops.Fill, 10, 10, 20, 20)
                .Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Blue, K.Cell(bmp, 10, 10));
            Assert.Equal(K.Blue, K.Cell(bmp, 29, 29));
            Assert.Equal(K.White, K.Cell(bmp, 30, 30));
            Assert.Equal(20 * 20, K.Histogram(bmp)[K.Blue]);
            Assert.False(K.Histogram(bmp).ContainsKey(K.Red));
        }

        [Fact]
        public void EvenOddClip()
        {
            float[] outer = OpBuilder.RectBuffer(10, 10, 80, 80);
            float[] inner = OpBuilder.RectBuffer(30, 30, 40, 40);
            float[] both = new float[outer.Length + inner.Length];
            outer.CopyTo(both, 0);
            inner.CopyTo(both, outer.Length);
            var list = new OpBuilder().Op(Ops.EoClip).Path(Ops.EndPath, both).Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.White, K.Cell(bmp, 50, 50));
            Assert.Equal(K.Blue, K.Cell(bmp, 15, 15));
            Assert.Equal(80 * 80 - 40 * 40, K.Histogram(bmp)[K.Blue]);
        }

        [Fact]
        public void RestoreUndoesTheClip()
        {
            var list = new OpBuilder().Save().Op(Ops.Clip).Rect(Ops.EndPath, 10, 10, 20, 20).Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100)
                .Restore().Fill("#ff0000").Rect(Ops.Fill, 50, 50, 10, 10);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Blue, K.Cell(bmp, 15, 15));
            Assert.Equal(K.White, K.Cell(bmp, 40, 40));
            Assert.Equal(K.Red, K.Cell(bmp, 55, 55));
        }

        [Fact]
        public void NestedClipsIntersect()
        {
            var list = new OpBuilder().Op(Ops.Clip).Rect(Ops.EndPath, 10, 10, 50, 50).Op(Ops.Clip).Rect(Ops.EndPath, 30, 30, 50, 50)
                .Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(30 * 30, K.Histogram(bmp)[K.Blue]);
            Assert.Equal(K.Blue, K.Cell(bmp, 30, 30));
            Assert.Equal(K.Blue, K.Cell(bmp, 59, 59));
            Assert.Equal(K.White, K.Cell(bmp, 29, 30));
        }

        [Fact]
        public void ClipDoesNotApplyToAnEmptyPath()
        {
            // pdf.js does not clip with a path that has no segments.
            var list = new OpBuilder().Op(Ops.Clip).Op(Ops.ConstructPath, Ops.EndPath, new object[] { new float[0] }, null)
                .Fill("#0000ff").Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(10000, K.Histogram(bmp)[K.Blue]);
        }

        [Fact]
        public void FillAlphaBlendsWithTheBackdrop()
        {
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5)).Fill("#000000").Rect(Ops.Fill, 10, 10, 50, 50);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(K.Cell(bmp, 30, 30), 0xFF808080, 2), K.Cell(bmp, 30, 30).ToString("X"));
        }

        [Fact]
        public void StrokeAlphaIsIndependentOfFillAlpha()
        {
            var list = new OpBuilder().GState(OpBuilder.G("CA", 0.25), OpBuilder.G("ca", 1.0)).Fill("#ff0000").StrokeColor("#000000").Width(10)
                .Rect(Ops.FillStroke, 30, 30, 40, 40);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 50, 50));
            // The stroke (25 percent black) is painted over the fill inside the edge and over white outside.
            uint outside = K.Cell(bmp, 27, 50);
            Assert.True(K.Near(outside, 0xFFBFBFBF, 3), outside.ToString("X"));
        }

        [Fact]
        public void TransformAppliesToLaterPaths()
        {
            var list = new OpBuilder().Fill("#ff0000").Cm(2, 0, 0, 3, 10, 5).Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = K.Render(list);
            // x 10..30, y 5..35.
            Assert.Equal(K.Red, K.Cell(bmp, 10, 5));
            Assert.Equal(K.Red, K.Cell(bmp, 29, 34));
            Assert.Equal(K.White, K.Cell(bmp, 30, 20));
            Assert.Equal(K.White, K.Cell(bmp, 20, 35));
            Assert.Equal(20 * 30, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void SaveRestoreKeepsTheTransformAndColours()
        {
            var list = new OpBuilder().Fill("#ff0000").Save().Fill("#0000ff").Cm(1, 0, 0, 1, 50, 0).Rect(Ops.Fill, 0, 0, 10, 10).Restore()
                .Rect(Ops.Fill, 0, 50, 10, 10);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Blue, K.Cell(bmp, 55, 5));
            Assert.Equal(K.Red, K.Cell(bmp, 5, 55));
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
        }

        [Fact]
        public void TransparentFillPaintsNothing()
        {
            var list = new OpBuilder().Op(Ops.SetFillTransparent).Rect(Ops.Fill, 10, 10, 50, 50);
            Assert.Equal(10000, K.Histogram(K.Render(list))[K.White]);
        }

        [Fact]
        public void ViewportRotationAndDpi()
        {
            // A 40x20 page with a red rectangle in its lower left 10x10 corner.
            var list = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap r0 = K.Render(list, 40, 20);
            Assert.Equal(40, r0.Width);
            Assert.Equal(20, r0.Height);
            Assert.Equal(K.Red, Px.Get(r0, 0, 19));
            Assert.Equal(K.Red, Px.Get(r0, 9, 10));
            Assert.Equal(100, K.Histogram(r0)[K.Red]);

            // 90 degrees clockwise: the lower left corner goes to the upper left.
            DibBitmap r90 = K.Render(list, 40, 20, new PageRenderOptions { Rotation = 90 });
            Assert.Equal(20, r90.Width);
            Assert.Equal(40, r90.Height);
            Assert.Equal(K.Red, Px.Get(r90, 0, 0));
            Assert.Equal(K.Red, Px.Get(r90, 9, 9));
            Assert.Equal(K.White, Px.Get(r90, 10, 0));
            Assert.Equal(K.White, Px.Get(r90, 0, 10));

            // 180: the lower left corner goes to the upper right.
            DibBitmap r180 = K.Render(list, 40, 20, new PageRenderOptions { Rotation = 180 });
            Assert.Equal(40, r180.Width);
            Assert.Equal(K.Red, Px.Get(r180, 39, 0));
            Assert.Equal(K.Red, Px.Get(r180, 30, 9));
            Assert.Equal(K.White, Px.Get(r180, 29, 0));

            // 270: the lower left corner goes to the lower right.
            DibBitmap r270 = K.Render(list, 40, 20, new PageRenderOptions { Rotation = 270 });
            Assert.Equal(20, r270.Width);
            Assert.Equal(40, r270.Height);
            Assert.Equal(K.Red, Px.Get(r270, 19, 39));
            Assert.Equal(K.Red, Px.Get(r270, 10, 30));
            Assert.Equal(K.White, Px.Get(r270, 9, 39));
            Assert.Equal(K.White, Px.Get(r270, 19, 29));

            // 144 dpi doubles the size.
            DibBitmap r2x = K.Render(list, 40, 20, new PageRenderOptions { Dpi = 144 });
            Assert.Equal(80, r2x.Width);
            Assert.Equal(40, r2x.Height);
            Assert.Equal(400, K.Histogram(r2x)[K.Red]);
            Assert.Equal(K.Red, Px.Get(r2x, 19, 20));
            Assert.Equal(K.White, Px.Get(r2x, 20, 20));
        }

        [Fact]
        public void PageRotateEntryAddsToTheRenderRotation()
        {
            var list = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = OperatorListRenderer.Render(list.List, new double[] { 0, 0, 40, 20 }, 90, 1, new PageRenderOptions { Rotation = 90 },
                new CanvasRenderServices { ThrowOnError = true });
            Assert.Equal(40, bmp.Width);
            Assert.Equal(K.Red, Px.Get(bmp, 39, 0));
        }

        [Fact]
        public void ViewBoxWithAnOffsetIsTranslated()
        {
            var list = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 100, 200, 10, 10);
            DibBitmap bmp = OperatorListRenderer.Render(list.List, new double[] { 100, 200, 140, 220 }, 0, 1, null,
                new CanvasRenderServices { ThrowOnError = true });
            Assert.Equal(40, bmp.Width);
            Assert.Equal(20, bmp.Height);
            Assert.Equal(K.Red, Px.Get(bmp, 0, 19));
            Assert.Equal(K.Red, Px.Get(bmp, 9, 10));
        }

        [Fact]
        public void MarkedContentOptionalContentHidesPainting()
        {
            var oc = Substitute.For<IOptionalContentVisibility>();
            oc.IsVisible("hidden").Returns(false);
            oc.IsVisible("shown").Returns(true);
            var list = new OpBuilder().Fill("#ff0000")
                .Op(Ops.BeginMarkedContentProps, "OC", "hidden").Rect(Ops.Fill, 0, 0, 20, 20).Op(Ops.EndMarkedContent)
                .Op(Ops.BeginMarkedContentProps, "OC", "shown").Rect(Ops.Fill, 30, 0, 20, 20).Op(Ops.EndMarkedContent)
                .Op(Ops.BeginMarkedContent, "Span").Rect(Ops.Fill, 60, 0, 20, 20).Op(Ops.EndMarkedContent);
            DibBitmap bmp = K.Render(list, 100, 100, null, new CanvasRenderServices { OptionalContent = oc, ThrowOnError = true });
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
            Assert.Equal(K.Red, K.Cell(bmp, 35, 5));
            Assert.Equal(K.Red, K.Cell(bmp, 65, 5));
        }

        [Fact]
        public void FormXObjectClipsToItsBBoxAndAppliesItsMatrix()
        {
            var list = new OpBuilder().Fill("#00ff00")
                .Op(Ops.PaintFormXObjectBegin, new object[] { 1.0, 0.0, 0.0, 1.0, 40.0, 40.0 }, new object[] { 0.0, 0.0, 20.0, 20.0 })
                .Rect(Ops.Fill, -100, -100, 300, 300)
                .Op(Ops.PaintFormXObjectEnd)
                .Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Green, K.Cell(bmp, 40, 40));
            Assert.Equal(K.Green, K.Cell(bmp, 59, 59));
            Assert.Equal(K.White, K.Cell(bmp, 60, 60));
            Assert.Equal(K.White, K.Cell(bmp, 39, 40));
            // After the form the clip and matrix are restored.
            Assert.Equal(K.Green, K.Cell(bmp, 5, 5));
        }

        [Fact]
        public void AFailingOperatorIsRecordedAndTheRenderGoesOn()
        {
            var services = new CanvasRenderServices();
            var list = new OpBuilder().Op(Ops.SetFont, "missing", 12.0).Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = K.Render(list, 20, 20, null, services);
            Assert.Single(services.Errors);
            Assert.Contains("missing", services.Errors[0]);
            Assert.Equal(K.Red, K.Cell(bmp, 5, 5));
            Assert.Throws<InvalidOperationException>(() =>
                K.Render(list, 20, 20, null, new CanvasRenderServices { ThrowOnError = true }));
        }

        [Fact]
        public void UnbalancedRestoreIsIgnored()
        {
            var list = new OpBuilder().Restore().Restore().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = K.Render(list, 20, 20);
            Assert.Equal(K.Red, K.Cell(bmp, 5, 5));
        }

        [Fact]
        public void GetScaleForStrokingFollowsPdfJs()
        {
            double sx, sy;
            // Uniform 1:1: a width of 0.5 needs a scale of 2; a width of 2 none; width 0 means one pixel.
            CanvasGraphics.GetScaleForStroking(new double[] { 1, 0, 0, 1, 0, 0 }, 0.5, out sx, out sy);
            Assert.Equal(2, sx, 6);
            Assert.Equal(2, sy, 6);
            CanvasGraphics.GetScaleForStroking(new double[] { 1, 0, 0, 1, 0, 0 }, 2, out sx, out sy);
            Assert.Equal(1, sx, 6);
            CanvasGraphics.GetScaleForStroking(new double[] { 4, 0, 0, 4, 0, 0 }, 0, out sx, out sy);
            Assert.Equal(0.25, sx, 6);
            // Non uniform.
            CanvasGraphics.GetScaleForStroking(new double[] { 10, 0, 0, 1, 0, 0 }, 0.5, out sx, out sy);
            Assert.Equal(1, sx, 6);
            Assert.Equal(2, sy, 6);
        }
    }
}
