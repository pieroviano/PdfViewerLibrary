using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using PdfViewerLibrary.Engine.Shading;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Rendering.Paint.PaintTestUtil;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Paint
{
    public class TilingPatternPainterTests
    {
        private static TilingPatternIR Pattern(double[] bbox, double xstep, double ystep, int paintType = 1,
            object color = null, double[] matrix = null)
        {
            return new TilingPatternIR
            {
                OperatorList = "ops", Matrix = matrix ?? new double[] { 1, 0, 0, 1, 0, 0 }, Bbox = bbox, XStep = xstep,
                YStep = ystep, PaintType = paintType, TilingType = 1, Color = color
            };
        }

        private static uint Parse(string hex)
        {
            return 0xFF000000u | Convert.ToUInt32(hex.Substring(1), 16);
        }

        /// <summary>A renderer that paints the cell pixels (x, y) for which <c>pick</c> returns a colour.</summary>
        private sealed class Recorder
        {
            public object Ops;
            public CfxMatrix Matrix;
            public double[] Bbox;
            public string Fill;
            public int Calls, Width, Height;
            public Func<int, int, uint> Pick;

            public void Render(object ops, DibBitmap cell, CfxMatrix m, double[] bbox, string fill)
            {
                Calls++;
                Ops = ops; Matrix = m; Bbox = bbox; Fill = fill; Width = cell.Width; Height = cell.Height;
                for (int y = 0; y < cell.Height; y++)
                {
                    for (int x = 0; x < cell.Width; x++)
                    {
                        uint c = Pick(x, y);
                        if (c != 0) Set(cell, x, y, c);
                    }
                }
            }
        }

        private static DibBitmap Run(Recorder rec, TilingPatternIR p, int w, int h, CfxMatrix? baseTransform = null,
            double alpha = 1, bool aa = true, AggClipRgn clip = null)
        {
            DibBitmap t = Bitmap(w, h, FxDibFormat.Bgra, White);
            new TilingPatternPainter(rec.Render).Paint(t, p, baseTransform ?? CfxMatrix.Identity, clip ?? PaintTestUtil.Clip(t),
                alpha, aa);
            return t;
        }

        private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF;

        [Fact]
        public void ColouredCellIsRepeatedWithTheStep()
        {
            var rec = new Recorder { Pick = (x, y) => x < 2 && y < 2 ? Red : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 4 }, 4, 4), 8, 8);
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    Assert.Equal(x % 4 < 2 && y % 4 < 2 ? Red : White, Px(t, x, y));
                }
            }
            Assert.Equal(1, rec.Calls);
            Assert.Equal("ops", rec.Ops);
            Assert.Equal("#000000", rec.Fill);
            Assert.Equal(new[] { 0.0, 0, 4, 4 }, rec.Bbox);
            Assert.Equal(new CfxMatrix(1, 0, 0, 1, 0, 0), rec.Matrix);
            Assert.Equal(4, rec.Width);
            Assert.Equal(4, rec.Height);
        }

        [Fact]
        public void CellMatrixMapsTheBboxOriginToThePixelOrigin()
        {
            var rec = new Recorder { Pick = (x, y) => 0u };
            Run(rec, Pattern(new double[] { 3, 5, 7, 9 }, 4, 4), 8, 8);
            Assert.Equal(new CfxMatrix(1, 0, 0, 1, -3, -5), rec.Matrix);
        }

        [Fact]
        public void UncolouredPatternPassesItsColour()
        {
            var rec = new Recorder { Pick = (x, y) => 0u };
            Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2, 2, "#00ff80"), 4, 4);
            Assert.Equal("#00ff80", rec.Fill);
            Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2, 2, new byte[] { 1, 2, 255 }), 4, 4);
            Assert.Equal("#0102ff", rec.Fill);
            Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2, 2, new System.Collections.Generic.List<object> { 255.0, 0.0, 16.0 }), 4, 4);
            Assert.Equal("#ff0010", rec.Fill);
        }

        [Fact]
        public void StepLargerThanTheBboxLeavesGaps()
        {
            // The renderer fills the whole 6 x 6 cell; only the 4 x 4 bbox survives.
            var rec = new Recorder { Pick = (x, y) => Red };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 4 }, 6, 6), 12, 12);
            for (int y = 0; y < 12; y++)
            {
                for (int x = 0; x < 12; x++)
                {
                    Assert.Equal(x % 6 < 4 && y % 6 < 4 ? Red : White, Px(t, x, y));
                }
            }
            Assert.Equal(6, rec.Width);
        }

        [Fact]
        public void StepSmallerThanTheBboxFoldsTheOverlapIntoTheTile()
        {
            // cell columns: 0..3 transparent, 4 red, 5 blue; xstep 4 folds columns 4, 5 onto 0, 1.
            var rec = new Recorder { Pick = (x, y) => x == 4 ? Red : x == 5 ? Blue : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 6, 2 }, 4, 2), 8, 2);
            Assert.Equal(Red, Px(t, 0, 0));
            Assert.Equal(Blue, Px(t, 1, 0));
            Assert.Equal(White, Px(t, 2, 0));
            Assert.Equal(White, Px(t, 3, 0));
            Assert.Equal(Red, Px(t, 4, 1));
            Assert.Equal(Blue, Px(t, 5, 1));
            Assert.Equal(White, Px(t, 7, 1));
        }

        [Fact]
        public void OverlapDrawsTheOriginTileOnTop()
        {
            var rec = new Recorder { Pick = (x, y) => x == 0 ? Blue : x == 4 ? Red : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 6, 2 }, 4, 2), 4, 1);
            Assert.Equal(Blue, Px(t, 0, 0));
        }

        [Fact]
        public void PatternMatrixScalesTheCell()
        {
            var rec = new Recorder { Pick = (x, y) => x < 4 && y < 4 ? Red : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 4 }, 4, 4, matrix: new double[] { 2, 0, 0, 2, 0, 0 }), 16, 16);
            Assert.Equal(8, rec.Width);
            Assert.Equal(new CfxMatrix(2, 0, 0, 2, 0, 0), rec.Matrix);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    Assert.Equal(x % 8 < 4 && y % 8 < 4 ? Red : White, Px(t, x, y));
                }
            }
        }

        [Fact]
        public void BaseTransformAndPatternMatrixTranslateTheTiles()
        {
            var rec = new Recorder { Pick = (x, y) => x < 2 && y < 2 ? Red : 0u };
            // pattern matrix moves the origin to (1, 0); the base transform moves it to (+2, +1)
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 4 }, 4, 4, matrix: new double[] { 1, 0, 0, 1, 1, 0 }), 8, 8,
                new CfxMatrix(1, 0, 0, 1, 2, 1));
            // tiles start at device (3, 1): red at x in {3, 4} mod 4, y in {1, 2} mod 4
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    bool red = ((x - 3) % 4 + 4) % 4 < 2 && ((y - 1) % 4 + 4) % 4 < 2;
                    Assert.Equal(red ? Red : White, Px(t, x, y));
                }
            }
        }

        [Fact]
        public void FlippedBaseTransformMirrorsTheCell()
        {
            // y up page: base transform flips y; the cell's row 0 is pattern space bottom.
            var rec = new Recorder { Pick = (x, y) => y == 0 ? Red : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 4 }, 4, 4), 4, 4, new CfxMatrix(1, 0, 0, -1, 0, 4));
            Assert.Equal(Red, Px(t, 1, 3));
            Assert.Equal(White, Px(t, 1, 0));
        }

        [Fact]
        public void AlphaClipAndTransparencyAreApplied()
        {
            var rec = new Recorder { Pick = (x, y) => 0xFF000000u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2), 4, 4, alpha: 0.5);
            AssertPx(0xFF808080, Px(t, 1, 1), 2, "alpha");

            AggClipRgn clip = new AggClipRgn(4, 4);
            clip.IntersectRect(new FxRect(1, 1, 3, 3));
            t = Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2), 4, 4, clip: clip);
            Assert.Equal(White, Px(t, 0, 0));
            Assert.Equal(0xFF000000u, Px(t, 1, 1));
            Assert.Equal(White, Px(t, 3, 3));

            // a translucent cell pixel blends with the target
            rec = new Recorder { Pick = (x, y) => 0x80000000u };
            t = Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2), 2, 2);
            AssertPx(0xFF7F7F7F, Px(t, 0, 0), 2, "half transparent cell");
        }

        [Fact]
        public void FractionalTilePositionsAreInterpolated()
        {
            // 4 px tile, red column 0; shifted by half a pixel the bilinear sample mixes red and white
            var rec = new Recorder { Pick = (x, y) => x == 0 ? Red : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 1 }, 4, 1), 8, 1, new CfxMatrix(1, 0, 0, 1, 0.5f, 0));
            foreach (int x in new[] { 0, 1, 4, 5 }) AssertPx(0xFFFF8080, Px(t, x, 0), 2, "mixed " + x);
            foreach (int x in new[] { 2, 3, 6, 7 }) Assert.Equal(White, Px(t, x, 0));
            // nearest neighbour sampling when not anti-aliased: pixel centre 0.5 + 0.5 - 0.5
            t = Run(rec, Pattern(new double[] { 0, 0, 4, 1 }, 4, 1), 8, 1, new CfxMatrix(1, 0, 0, 1, 0.5f, 0), aa: false);
            Assert.Equal(Red, Px(t, 0, 0));
            Assert.Equal(White, Px(t, 1, 0));
            Assert.Equal(Red, Px(t, 4, 0));
        }

        [Fact]
        public void InvalidInputs()
        {
            var rec = new Recorder { Pick = (x, y) => Red };
            Assert.Throws<FormatError>(() => Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2, 3), 2, 2));
            // zero steps and a singular matrix paint nothing and do not call the renderer
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 0, 2), 2, 2);
            Assert.Equal(White, Px(t, 0, 0));
            t = Run(rec, Pattern(new double[] { 0, 0, 2, 2 }, 2, 2, matrix: new double[] { 0, 0, 0, 0, 0, 0 }), 2, 2);
            Assert.Equal(White, Px(t, 0, 0));
            Assert.Equal(0, rec.Calls);
            Assert.Throws<ArgumentNullException>(() => new TilingPatternPainter(null));
        }

        [Fact]
        public void NegativeStepsUseTheirMagnitude()
        {
            var rec = new Recorder { Pick = (x, y) => x < 2 && y < 2 ? Red : 0u };
            DibBitmap t = Run(rec, Pattern(new double[] { 0, 0, 4, 4 }, -4, -4), 8, 8);
            Assert.Equal(Red, Px(t, 4, 4));
            Assert.Equal(White, Px(t, 6, 6));
        }
    }
}
