// Original tests of the knockout groups, the single-tile tiling path and the shading-pattern background wiring of the
// page renderer (pdf.js canvas.js #beginKnockoutElement/drawPattern, pattern_helper.js). Not ported from a source.
using System.Collections.Generic;
using NSubstitute;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using PdfViewerLibrary.Engine.Shading;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class CanvasFidelityTests
    {
        private static OpBuilder TwoOverlappingRects(GroupOptions group)
        {
            // Red 20..60, then 50% blue 40..80 (rows 20..60).
            return new OpBuilder().Op(Ops.BeginGroup, group)
                .Fill("#ff0000").Rect(Ops.Fill, 20, 20, 40, 40)
                .GState(OpBuilder.G("ca", 0.5)).Fill("#0000ff").Rect(Ops.Fill, 40, 20, 40, 40)
                .Op(Ops.EndGroup);
        }

        [Fact]
        public void ElementsOfAnOrdinaryGroupCompositeOverEachOther()
        {
            DibBitmap bmp = K.Render(TwoOverlappingRects(new GroupOptions { Isolated = true, NeedsIsolation = true }));
            Assert.Equal(K.Red, K.Cell(bmp, 30, 30));
            Assert.True(K.Near(0xFF800080, K.Cell(bmp, 50, 30), 2), K.Cell(bmp, 50, 30).ToString("x"));
            Assert.True(K.Near(0xFF8080FF, K.Cell(bmp, 70, 30), 2), K.Cell(bmp, 70, 30).ToString("x"));
        }

        [Fact]
        public void ElementOfAKnockoutGroupReplacesWhatIsUnderIt()
        {
            DibBitmap bmp = K.Render(TwoOverlappingRects(new GroupOptions { Isolated = true, Knockout = true, NeedsIsolation = true }));
            Assert.Equal(K.Red, K.Cell(bmp, 30, 30));
            // The overlap shows the blue at 50% over the group backdrop (white), not over the red.
            Assert.True(K.Near(0xFF8080FF, K.Cell(bmp, 50, 30), 2), K.Cell(bmp, 50, 30).ToString("x"));
            Assert.True(K.Near(0xFF8080FF, K.Cell(bmp, 70, 30), 2), K.Cell(bmp, 70, 30).ToString("x"));
            Assert.Equal(K.White, K.Cell(bmp, 10, 30));
        }

        [Fact]
        public void KnockoutAppliesToStrokesToo()
        {
            var list = new OpBuilder().Op(Ops.BeginGroup, new GroupOptions { Isolated = true, Knockout = true, NeedsIsolation = true })
                .Fill("#ff0000").Rect(Ops.Fill, 20, 20, 40, 40)
                .GState(OpBuilder.G("CA", 0.5)).StrokeColor("#0000ff").Width(10).Line(Ops.Stroke, 10, 40, 90, 40)
                .Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(0xFF8080FF, K.Cell(bmp, 40, 40), 2), K.Cell(bmp, 40, 40).ToString("x"));
            Assert.Equal(K.Red, K.Cell(bmp, 40, 30));
        }

        [Fact]
        public void KnockoutDoesNotLeakIntoANestedOrdinaryGroup()
        {
            var inner = new GroupOptions { Isolated = true, NeedsIsolation = true };
            var list = new OpBuilder().Op(Ops.BeginGroup, new GroupOptions { Isolated = true, Knockout = true, NeedsIsolation = true })
                .Op(Ops.BeginGroup, inner)
                .Fill("#ff0000").Rect(Ops.Fill, 20, 20, 40, 40)
                .GState(OpBuilder.G("ca", 0.5)).Fill("#0000ff").Rect(Ops.Fill, 40, 20, 40, 40)
                .Op(Ops.EndGroup).Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(0xFF800080, K.Cell(bmp, 50, 30), 2), K.Cell(bmp, 50, 30).ToString("x"));
        }

        [Fact]
        public void KnockoutDoesNotLeakIntoANestedSimpleGroup()
        {
            var inner = new GroupOptions { Isolated = false, NeedsIsolation = false };
            var list = new OpBuilder().Op(Ops.BeginGroup, new GroupOptions { Isolated = true, Knockout = true, NeedsIsolation = true })
                .Op(Ops.BeginGroup, inner)
                .Fill("#ff0000").Rect(Ops.Fill, 20, 20, 40, 40)
                .GState(OpBuilder.G("ca", 0.5)).Fill("#0000ff").Rect(Ops.Fill, 40, 20, 40, 40)
                .Op(Ops.EndGroup).Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(0xFF800080, K.Cell(bmp, 50, 30), 2), K.Cell(bmp, 50, 30).ToString("x"));
        }

        private static TilingPatternIR RedSquareTile(double matrixE, bool needsIsolation)
        {
            var ops = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 5, 5);
            return new TilingPatternIR
            {
                OperatorList = ops.List,
                Matrix = new double[] { 1, 0, 0, 1, matrixE, 0 },
                Bbox = new double[] { 0, 0, 10, 10 },
                XStep = 10,
                YStep = 10,
                PaintType = 1,
                TilingType = 1,
                NeedsIsolation = needsIsolation,
            };
        }

        [Fact]
        public void FillWithinOneTileIsDrawnAsExactVectors()
        {
            // The pattern is shifted by half a pixel: a bitmap tile would be resampled, the direct path keeps the exact
            // half-covered pixel column at x = 5 (the square spans 0.5..5.5).
            var list = new OpBuilder().Op(Ops.SetFillColorN, RedSquareTile(0.5, false)).Rect(Ops.Fill, 1, 1, 8, 8);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 3, 3));
            Assert.True(K.Near(0xFFFF8080, K.Cell(bmp, 5, 3), 3), K.Cell(bmp, 5, 3).ToString("x"));
            Assert.Equal(K.White, K.Cell(bmp, 6, 3));
            Assert.Equal(K.White, K.Cell(bmp, 3, 6));
        }

        [Fact]
        public void IsolatedTileStillPaintsThroughTheTileBitmap()
        {
            var list = new OpBuilder().Op(Ops.SetFillColorN, RedSquareTile(0, true)).Rect(Ops.Fill, 1, 1, 8, 8);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 3, 3));
            Assert.Equal(K.White, K.Cell(bmp, 6, 3));
        }

        [Fact]
        public void FillSpanningSeveralTilesRepeatsTheTile()
        {
            var list = new OpBuilder().Op(Ops.SetFillColorN, RedSquareTile(0, false)).Rect(Ops.Fill, 0, 0, 40, 40);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 2, 2));
            Assert.Equal(K.Red, K.Cell(bmp, 32, 32));
            Assert.Equal(K.White, K.Cell(bmp, 7, 2));
            Assert.Equal(16 * 25, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void ShadingPatternFillAsksThePainterForTheBackgroundButTheShOperatorDoesNot()
        {
            var ir = new RadialAxialShadingIR { Type = "axial", P0 = new double[] { 0, 0 }, P1 = new double[] { 1, 0 }, ColorStops = new List<ColorStop>() };
            var store = new DictionaryObjectStore();
            store.Set("s", ir);
            var painter = Substitute.For<IPatternShadingPainter>();
            var list = new OpBuilder().Op(Ops.SetFillColorN, "Shading", "s", null).Rect(Ops.Fill, 10, 10, 20, 20)
                .Op(Ops.ShadingFill, "s");
            K.Render(list, 100, 100, null, new CanvasRenderServices { Objects = store, ShadingPainter = painter, ThrowOnError = true });
            painter.Received(1).PaintShading(Arg.Any<DibBitmap>(), ir, Arg.Any<CfxMatrix>(), Arg.Any<AggClipRgn>(), 1.0, Arg.Any<bool>(), true);
            painter.Received(1).PaintShading(Arg.Any<DibBitmap>(), ir, Arg.Any<CfxMatrix>(), Arg.Any<AggClipRgn>(), 1.0, Arg.Any<bool>());
        }
    }
}
