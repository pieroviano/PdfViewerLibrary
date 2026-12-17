using System;
using PdfViewerLibrary.Engine.Rendering.Agg;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Agg
{
    public class AggRasterizerTests
    {
        [Fact]
        public void IntegerRectangleHasExactAreaAndFullCover()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Rect(2, 3, 12, 13), FillingRule.NonZero, 20, 20);
            Assert.Equal(100.0, s.Area(), 6);
            Assert.Equal(255, s.At(2, 3));
            Assert.Equal(255, s.At(11, 12));
            Assert.Equal(255, s.At(7, 8));
            Assert.Equal(0, s.At(1, 3));
            Assert.Equal(0, s.At(12, 3));
            Assert.Equal(0, s.At(2, 13));
            Assert.Equal(0, s.At(2, 2));
        }

        [Fact]
        public void FractionalRectangleAreaAndEdgeCoverage()
        {
            // x 2.5..7.5, y 2.5..6.25: area 5 * 3.75
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Rect(2.5f, 2.5f, 7.5f, 6.25f), FillingRule.NonZero, 12, 12);
            Assert.InRange(s.Area(), 18.65, 18.85);
            // left edge column is half covered on fully covered rows
            Assert.InRange(s.At(2, 4), 126, 129);
            Assert.InRange(s.At(7, 4), 126, 129);
            // interior
            Assert.Equal(255, s.At(4, 4));
            // top edge row is half covered
            Assert.InRange(s.At(4, 2), 126, 129);
            // bottom edge row covered by a quarter
            Assert.InRange(s.At(4, 6), 63, 65);
            // corner: 0.5 * 0.5
            Assert.InRange(s.At(2, 2), 63, 65);
            Assert.Equal(0, s.At(1, 4));
            Assert.Equal(0, s.At(8, 4));
        }

        [Fact]
        public void TriangleAreaMatchesAnalyticValue()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Poly(1, 1, 21, 1, 1, 11), FillingRule.NonZero, 30, 20);
            Assert.InRange(s.Area(), 99.7, 100.3);
            // the hypotenuse pixels are partially covered
            int partial = 0;
            for (int i = 0; i < s.Cov.Length; i++)
            {
                if (s.Cov[i] > 0 && s.Cov[i] < 255) partial++;
            }
            Assert.True(partial >= 20);
        }

        [Fact]
        public void CircleAreaMatchesAnalyticValue()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Circle(30, 30, 20), FillingRule.NonZero, 60, 60);
            double expected = Math.PI * 20 * 20;
            Assert.InRange(s.Area(), expected * 0.975, expected * 1.005);
            Assert.Equal(255, s.At(30, 30));
            Assert.Equal(0, s.At(5, 5));
            Assert.Equal(0, s.At(30, 5));
        }

        [Fact]
        public void SmallCircleCoverageIsSymmetric()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Circle(10, 10, 6), FillingRule.NonZero, 20, 20);
            for (int y = 0; y < 20; y++)
            {
                for (int x = 0; x < 20; x++)
                {
                    int mx = 19 - x, my = 19 - y;
                    Assert.InRange(s.At(mx, my), s.At(x, y) - 3, s.At(x, y) + 3);
                }
            }
        }

        [Fact]
        public void NonZeroAndEvenOddDifferForNestedSameOrientationSquares()
        {
            PathStorage p = new PathStorage();
            p.MoveTo(2, 2); p.LineTo(22, 2); p.LineTo(22, 22); p.LineTo(2, 22); p.EndPoly();
            p.MoveTo(8, 8); p.LineTo(16, 8); p.LineTo(16, 16); p.LineTo(8, 16); p.EndPoly();
            CoverageSink nz = AggTestUtil.Fill(p, FillingRule.NonZero, 30, 30);
            CoverageSink eo = AggTestUtil.Fill(p, FillingRule.EvenOdd, 30, 30);
            Assert.Equal(400.0, nz.Area(), 4);
            Assert.Equal(336.0, eo.Area(), 4);
            Assert.Equal(255, nz.At(10, 10));
            Assert.Equal(0, eo.At(10, 10));
            Assert.Equal(255, eo.At(4, 4));
        }

        [Fact]
        public void OppositeOrientationMakesAHoleInBothRules()
        {
            PathStorage p = new PathStorage();
            p.MoveTo(2, 2); p.LineTo(22, 2); p.LineTo(22, 22); p.LineTo(2, 22); p.EndPoly();
            p.MoveTo(8, 8); p.LineTo(8, 16); p.LineTo(16, 16); p.LineTo(16, 8); p.EndPoly();
            Assert.Equal(336.0, AggTestUtil.Fill(p, FillingRule.NonZero, 30, 30).Area(), 4);
            Assert.Equal(336.0, AggTestUtil.Fill(p, FillingRule.EvenOdd, 30, 30).Area(), 4);
        }

        [Fact]
        public void PentagramCentreDependsOnFillRule()
        {
            float cx = 25, cy = 25, r = 20;
            float[] xy = new float[10];
            for (int i = 0; i < 5; i++)
            {
                double a = -Math.PI / 2 + i * 4 * Math.PI / 5;
                xy[2 * i] = (float)(cx + r * Math.Cos(a));
                xy[2 * i + 1] = (float)(cy + r * Math.Sin(a));
            }
            PathStorage p = AggTestUtil.Poly(xy);
            CoverageSink nz = AggTestUtil.Fill(p, FillingRule.NonZero, 50, 50);
            CoverageSink eo = AggTestUtil.Fill(p, FillingRule.EvenOdd, 50, 50);
            Assert.Equal(255, nz.At(25, 25));
            Assert.Equal(0, eo.At(25, 25));
            Assert.True(nz.Area() > eo.Area() + 50);
            // the points of the star are filled in both
            Assert.Equal(255, eo.At(25, 8));
        }

        [Fact]
        public void EvenOddCoverageFoldsDoubleCoverBackToZero()
        {
            // the same rectangle added twice: winding 2 (non-zero: full), even-odd: empty
            PathStorage p = new PathStorage();
            for (int k = 0; k < 2; k++)
            {
                p.MoveTo(2, 2); p.LineTo(8, 2); p.LineTo(8, 8); p.LineTo(2, 8); p.EndPoly();
            }
            CoverageSink nz = AggTestUtil.Fill(p, FillingRule.NonZero, 12, 12);
            CoverageSink eo = AggTestUtil.Fill(p, FillingRule.EvenOdd, 12, 12);
            Assert.Equal(36.0, nz.Area(), 4);
            Assert.Equal(0.0, eo.Area(), 4);
        }

        [Fact]
        public void CalculateAlphaFollowsTheFillRule()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            // area is in 1/(2*256*256) units shifted by 9: 255 is full
            int full = 256 << 9;
            Assert.Equal(255u, ras.CalculateAlpha(full, false));
            Assert.Equal(255u, ras.CalculateAlpha(-full, false));
            Assert.Equal(255u, ras.CalculateAlpha(full * 3, false));
            Assert.Equal(128u, ras.CalculateAlpha(128 << 9, false));
            ras.FillingRule = FillingRule.EvenOdd;
            Assert.Equal(0u, ras.CalculateAlpha(512 << 9, false));
            Assert.Equal(255u, ras.CalculateAlpha(256 << 9, false));
            Assert.Equal(128u, ras.CalculateAlpha(384 << 9, false));
            Assert.Equal(255u, ras.CalculateAlpha(3 * 256 << 9, false));
        }

        [Fact]
        public void AliasedRenderingProducesOnlyZeroOrFullCover()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Circle(15, 15, 10), FillingRule.NonZero, 30, 30, true);
            int partial = 0, full = 0;
            for (int i = 0; i < s.Cov.Length; i++)
            {
                if (s.Cov[i] == 255) full++;
                else if (s.Cov[i] != 0) partial++;
            }
            Assert.Equal(0, partial);
            Assert.InRange(full, 280, 330);

            CoverageSink aa = AggTestUtil.Fill(AggTestUtil.Circle(15, 15, 10), FillingRule.NonZero, 30, 30, false);
            int aaPartial = 0;
            for (int i = 0; i < aa.Cov.Length; i++)
            {
                if (aa.Cov[i] != 0 && aa.Cov[i] != 255) aaPartial++;
            }
            Assert.True(aaPartial > 20);
        }

        [Fact]
        public void ClipBoxLimitsTheRasterizedArea()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Rect(-10, -10, 50, 50), FillingRule.NonZero, 60, 60, false, false);
            // unclipped: only the part inside the 60x60 sink is counted (x, y in 0..50)
            Assert.Equal(2500.0, s.Area(), 4);

            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, 20, 20);
            ras.AddPath(AggTestUtil.Rect(-10, -10, 50, 50));
            CoverageSink c = AggTestUtil.FillRasterizer(ras, 60, 60);
            Assert.Equal(400.0, c.Area(), 4);
            Assert.Equal(255, c.At(0, 0));
            Assert.Equal(255, c.At(19, 19));
            Assert.Equal(0, c.At(20, 5));
            Assert.Equal(0, c.At(5, 20));
        }

        [Fact]
        public void ClipBoxWithFractionalEdgesGivesPartialCover()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0.5f, 0.5f, 10.5f, 10.5f);
            ras.AddPath(AggTestUtil.Rect(-10, -10, 50, 50));
            CoverageSink c = AggTestUtil.FillRasterizer(ras, 20, 20);
            Assert.InRange(c.Area(), 99.7, 100.3);
            Assert.InRange(c.At(0, 5), 126, 129);
            Assert.InRange(c.At(0, 0), 63, 65);
            Assert.Equal(255, c.At(5, 5));
            Assert.InRange(c.At(10, 10), 63, 65);
            Assert.Equal(0, c.At(11, 5));
        }

        [Fact]
        public void ClipBoxIsNormalizedWhenGivenReversed()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(20, 20, 0, 0);
            ras.AddPath(AggTestUtil.Rect(-10, -10, 50, 50));
            Assert.Equal(400.0, AggTestUtil.FillRasterizer(ras, 60, 60).Area(), 4);
        }

        [Fact]
        public void PathCompletelyOutsideTheClipBoxProducesNothing()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, 20, 20);
            ras.AddPath(AggTestUtil.Rect(30, 30, 40, 40));
            Assert.False(ras.RewindScanlines());
        }

        [Fact]
        public void PathCrossingOneClipEdgeKeepsTheInsidePart()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, 20, 20);
            ras.AddPath(AggTestUtil.Poly(10, -5, 30, -5, 30, 5, 10, 5));
            // inside the clip box: x 10..20, y 0..5
            Assert.Equal(50.0, AggTestUtil.FillRasterizer(ras, 30, 30).Area(), 4);
        }

        [Fact]
        public void RasterizerCanBeReusedAfterReset()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(1, 1, 5, 5));
            Assert.Equal(16.0, AggTestUtil.FillRasterizer(ras, 20, 20).Area(), 4);
            ras.Reset();
            ras.AddPath(AggTestUtil.Rect(10, 10, 12, 14));
            CoverageSink s = AggTestUtil.FillRasterizer(ras, 20, 20);
            Assert.Equal(8.0, s.Area(), 4);
            Assert.Equal(0, s.At(2, 2));
        }

        [Fact]
        public void BoundsAreTracked()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(3.5f, 4.5f, 9.5f, 7.25f));
            Assert.True(ras.RewindScanlines());
            Assert.Equal(3, ras.MinX);
            Assert.Equal(4, ras.MinY);
            Assert.Equal(9, ras.MaxX);
            Assert.Equal(7, ras.MaxY);
        }

        [Fact]
        public void PolyCoordConvertsToFixedPointWithSaturation()
        {
            Assert.Equal(384, RasterizerScanlineAa.PolyCoord(1.5f));
            Assert.Equal(-256, RasterizerScanlineAa.PolyCoord(-1f));
            Assert.Equal(0, RasterizerScanlineAa.PolyCoord(float.NaN));
            Assert.Equal(int.MaxValue, RasterizerScanlineAa.PolyCoord(1e20f));
            Assert.Equal(int.MinValue, RasterizerScanlineAa.PolyCoord(-1e20f));
            Assert.Equal(int.MaxValue, RasterizerScanlineAa.PolyCoord(float.PositiveInfinity));
            Assert.Equal(int.MinValue, RasterizerScanlineAa.PolyCoord(float.NegativeInfinity));
        }

        [Fact]
        public void NavigateScanlineSelectsARow()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(2, 3, 6, 8));
            Assert.False(ras.NavigateScanline(2));
            Assert.False(ras.NavigateScanline(9));
            Assert.True(ras.NavigateScanline(5));
            ScanlineU8 sl = new ScanlineU8();
            sl.Reset(ras.MinX, ras.MaxX);
            Assert.True(ras.SweepScanline(sl, false));
            Assert.Equal(5, sl.Y);
            Assert.Equal(1u, sl.NumSpans);
            Assert.Equal(2, sl.Spans[sl.Begin].X);
            Assert.Equal(4, sl.Spans[sl.Begin].Len);
        }

        [Fact]
        public void HitTestScanlineReportsCoveredPixel()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(2, 3, 6, 8));
            Assert.True(ras.NavigateScanline(5));
            ScanlineHitTest hit = new ScanlineHitTest(4);
            while (ras.SweepScanline(hit, false))
            {
                break;
            }
            Assert.True(hit.Hit);

            Assert.True(ras.NavigateScanline(5));
            ScanlineHitTest miss = new ScanlineHitTest(7);
            ras.SweepScanline(miss, false);
            Assert.False(miss.Hit);
        }

        [Fact]
        public void ManyCellsAreSortedAndRendered()
        {
            // a zig-zag with many cells per scanline exercises the cell sort
            PathStorage p = new PathStorage();
            p.MoveTo(0, 0);
            for (int i = 1; i <= 200; i++)
            {
                p.LineTo(i * 0.9f, (i % 2 == 0) ? 0 : 19.5f);
            }
            p.LineTo(180, 40);
            p.LineTo(0, 40);
            p.EndPoly();
            CoverageSink s = AggTestUtil.Fill(p, FillingRule.EvenOdd, 200, 41);
            Assert.True(s.Scanlines > 30);
            Assert.True(s.Area() > 1000);
        }
    }
}
