using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering.Agg;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Agg
{
    public class AggStrokeTests
    {
        private static PathStorage Line(float x1, float y1, float x2, float y2)
        {
            PathStorage p = new PathStorage();
            p.MoveTo(x1, y1);
            p.LineTo(x2, y2);
            return p;
        }

        [Fact]
        public void ButtCapStrokeAreaIsLengthTimesWidth()
        {
            CoverageSink s = AggTestUtil.Stroke(Line(10, 10, 30, 10), 4, LineCap.Butt, LineJoin.Miter, 4, 50, 30);
            Assert.Equal(80.0, s.Area(), 3);
            Assert.Equal(255, s.At(10, 8));
            Assert.Equal(255, s.At(29, 11));
            Assert.Equal(0, s.At(9, 10));
            Assert.Equal(0, s.At(30, 10));
            Assert.Equal(0, s.At(15, 7));
            Assert.Equal(0, s.At(15, 12));
        }

        [Fact]
        public void SquareCapExtendsByHalfTheWidthAtBothEnds()
        {
            CoverageSink s = AggTestUtil.Stroke(Line(10, 10, 30, 10), 4, LineCap.Square, LineJoin.Miter, 4, 50, 30);
            Assert.Equal(96.0, s.Area(), 3);
            Assert.Equal(255, s.At(8, 10));
            Assert.Equal(255, s.At(31, 10));
            Assert.Equal(0, s.At(7, 10));
            Assert.Equal(0, s.At(32, 10));
        }

        [Fact]
        public void RoundCapAddsTwoHalfDiscs()
        {
            CoverageSink s = AggTestUtil.Stroke(Line(10, 10, 30, 10), 4, LineCap.Round, LineJoin.Miter, 4, 50, 30);
            double expected = 80 + Math.PI * 4;
            // the arc is an inscribed polygon, so slightly smaller than the true disc
            Assert.InRange(s.Area(), expected - 1.0, expected + 0.1);
            Assert.Equal(255, s.At(9, 10));
            Assert.Equal(255, s.At(30, 10));
            // the corner of the square cap is not covered by the round cap
            Assert.True(s.At(8, 8) < 200);
        }

        [Fact]
        public void DiagonalStrokeHasTheRightArea()
        {
            // length 5 (3-4-5), width 2, butt caps: area 10
            CoverageSink s = AggTestUtil.Stroke(Line(10, 10, 13, 14), 2, LineCap.Butt, LineJoin.Miter, 4, 30, 30);
            Assert.InRange(s.Area(), 9.8, 10.2);
        }

        private static PathStorage ElbowDown()
        {
            PathStorage p = new PathStorage();
            p.MoveTo(10, 10);
            p.LineTo(30, 10);
            p.LineTo(30, 30);
            return p;
        }

        [Fact]
        public void MiterJoinFillsTheOuterCorner()
        {
            CoverageSink s = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.Miter, 4, 50, 50);
            Assert.Equal(160.0, s.Area(), 2);
            Assert.Equal(255, s.At(31, 8));
        }

        [Fact]
        public void MiterRevertJoinWithinLimitIsAMiter()
        {
            CoverageSink s = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.MiterRevert, 4, 50, 50);
            Assert.Equal(160.0, s.Area(), 2);
        }

        [Fact]
        public void BevelJoinCutsTheOuterCorner()
        {
            CoverageSink s = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.Bevel, 4, 50, 50);
            Assert.InRange(s.Area(), 157.8, 158.2);
            Assert.True(s.At(31, 8) < 128);
        }

        [Fact]
        public void RoundJoinAddsAQuarterDisc()
        {
            CoverageSink s = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.Round, 4, 50, 50);
            double expected = 156 + Math.PI;
            Assert.InRange(s.Area(), expected - 0.5, expected + 0.1);
        }

        [Fact]
        public void JoinAreasAreOrderedMiterRoundBevel()
        {
            double miter = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.Miter, 4, 50, 50).Area();
            double round = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.Round, 4, 50, 50).Area();
            double bevel = AggTestUtil.Stroke(ElbowDown(), 4, LineCap.Butt, LineJoin.Bevel, 4, 50, 50).Area();
            Assert.True(miter > round);
            Assert.True(round > bevel);
        }

        private static PathStorage SharpSpike()
        {
            // goes right, then turns back almost 180 degrees: a very long miter
            PathStorage p = new PathStorage();
            p.MoveTo(10, 20);
            p.LineTo(60, 20);
            p.LineTo(10, 24);
            return p;
        }

        private static int MaxCoveredX(CoverageSink s)
        {
            int max = -1;
            for (int y = 0; y < s.Height; y++)
            {
                for (int x = 0; x < s.Width; x++)
                {
                    if (s.At(x, y) > 0 && x > max) max = x;
                }
            }
            return max;
        }

        [Fact]
        public void MiterLimitDecidesBetweenSpikeAndFallback()
        {
            // The miter tip would reach far beyond x = 60; with a small limit it is cut off.
            CoverageSink longMiter = AggTestUtil.Stroke(SharpSpike(), 2, LineCap.Butt, LineJoin.Miter, 1000, 200, 40);
            CoverageSink clipped = AggTestUtil.Stroke(SharpSpike(), 2, LineCap.Butt, LineJoin.Miter, 2, 200, 40);
            CoverageSink revert = AggTestUtil.Stroke(SharpSpike(), 2, LineCap.Butt, LineJoin.MiterRevert, 2, 200, 40);
            int longX = MaxCoveredX(longMiter);
            int clippedX = MaxCoveredX(clipped);
            int revertX = MaxCoveredX(revert);
            // miter length = (w/2) / sin(angle/2), about 25 units beyond the vertex
            Assert.True(longX > 80, "long miter reaches x=" + longX);
            // a clipped miter extends by about miterLimit * width / 2 beyond the vertex
            Assert.InRange(clippedX, 60, 64);
            // the reverted miter is a bevel: no extension beyond the stroke body
            Assert.InRange(revertX, 60, 61);
            Assert.True(longMiter.Area() > clipped.Area());
            Assert.True(clipped.Area() > revert.Area());
        }

        [Fact]
        public void MiterJoinRoundFallsBackToAnArcAboveTheLimit()
        {
            PathStorage p = SharpSpike();
            ConvStroke stroke = new ConvStroke(p);
            stroke.Width = 2;
            stroke.LineJoin = LineJoin.MiterRound;
            stroke.MiterLimit = 2;
            CoverageSink s = AggTestUtil.Fill(stroke, FillingRule.NonZero, 200, 40);
            int x = MaxCoveredX(s);
            Assert.InRange(x, 60, 62);
        }

        [Fact]
        public void ClosedSquareStrokeIsARing()
        {
            PathStorage p = AggTestUtil.Rect(10, 10, 30, 30);
            CoverageSink s = AggTestUtil.Stroke(p, 2, LineCap.Butt, LineJoin.Miter, 4, 50, 50);
            // outer 22x22 minus inner 18x18
            Assert.Equal(160.0, s.Area(), 2);
            Assert.Equal(0, s.At(20, 20));
            Assert.Equal(255, s.At(9, 20));
            Assert.Equal(255, s.At(30, 20));
        }

        [Fact]
        public void StrokeOfASingleSegmentGeneratesAClosedQuad()
        {
            ConvStroke stroke = new ConvStroke(Line(0, 0, 10, 0));
            stroke.Width = 2;
            List<float[]> v = AggTestUtil.Collect(stroke);
            Assert.Equal(5, v.Count);
            Assert.Equal(AggBasics.PathCmdMoveTo, (uint)v[0][0]);
            for (int i = 1; i < 4; i++)
            {
                Assert.Equal(AggBasics.PathCmdLineTo, (uint)v[i][0]);
            }
            uint last = (uint)v[4][0];
            Assert.True(AggBasics.IsEndPoly(last));
            Assert.True(AggBasics.IsClose(last));
            Assert.True(AggBasics.IsCw(last));
            float minX = 1e9f, maxX = -1e9f, minY = 1e9f, maxY = -1e9f;
            for (int i = 0; i < 4; i++)
            {
                minX = Math.Min(minX, v[i][1]);
                maxX = Math.Max(maxX, v[i][1]);
                minY = Math.Min(minY, v[i][2]);
                maxY = Math.Max(maxY, v[i][2]);
            }
            Assert.Equal(0f, minX, 4);
            Assert.Equal(10f, maxX, 4);
            Assert.Equal(-1f, minY, 4);
            Assert.Equal(1f, maxY, 4);
        }

        [Fact]
        public void ConvStrokePropertiesRoundTrip()
        {
            ConvStroke stroke = new ConvStroke(new PathStorage());
            Assert.Equal(1.0f, stroke.Width);
            Assert.Equal(4.0f, stroke.MiterLimit);
            Assert.Equal(LineCap.Butt, stroke.LineCap);
            Assert.Equal(LineJoin.Miter, stroke.LineJoin);
            Assert.Equal(InnerJoin.Miter, stroke.InnerJoin);
            Assert.Equal(1.0f, stroke.ApproximationScale);
            stroke.Width = 7;
            stroke.MiterLimit = 9;
            stroke.LineCap = LineCap.Round;
            stroke.LineJoin = LineJoin.Bevel;
            stroke.InnerJoin = InnerJoin.Jag;
            stroke.InnerMiterLimit = 2;
            stroke.ApproximationScale = 3;
            Assert.Equal(7f, stroke.Width);
            Assert.Equal(9f, stroke.MiterLimit);
            Assert.Equal(LineCap.Round, stroke.LineCap);
            Assert.Equal(LineJoin.Bevel, stroke.LineJoin);
            Assert.Equal(InnerJoin.Jag, stroke.InnerJoin);
            Assert.Equal(2f, stroke.InnerMiterLimit);
            Assert.Equal(3f, stroke.ApproximationScale);
        }

        [Fact]
        public void InnerJoinVariantsAllProduceAStrokeOfSimilarArea()
        {
            double[] areas = new double[4];
            InnerJoin[] joins = { InnerJoin.Bevel, InnerJoin.Miter, InnerJoin.Jag, InnerJoin.Round };
            for (int i = 0; i < joins.Length; i++)
            {
                ConvStroke stroke = new ConvStroke(ElbowDown());
                stroke.Width = 4;
                stroke.InnerJoin = joins[i];
                areas[i] = AggTestUtil.Fill(stroke, FillingRule.NonZero, 50, 50).Area();
                Assert.InRange(areas[i], 150, 162);
            }
        }

        [Fact]
        public void StrokeScalesWithApproximationScaleOnRoundCaps()
        {
            ConvStroke coarse = new ConvStroke(Line(0, 0, 10, 0));
            coarse.Width = 20;
            coarse.LineCap = LineCap.Round;
            ConvStroke fine = new ConvStroke(Line(0, 0, 10, 0));
            fine.Width = 20;
            fine.LineCap = LineCap.Round;
            fine.ApproximationScale = 10;
            Assert.True(AggTestUtil.Collect(fine).Count > AggTestUtil.Collect(coarse).Count);
        }

        // ---- dashes ---------------------------------------------------------------------

        private static bool[] DashRow(float[] pattern, float phase, int width = 120)
        {
            ConvDash dash = new ConvDash(Line(0, 10, width - 20, 10));
            foreach (float d in pattern)
            {
                dash.AddDash(d);
            }
            dash.DashStart(phase);
            ConvStroke stroke = new ConvStroke(dash);
            stroke.Width = 2;
            CoverageSink s = AggTestUtil.Fill(stroke, FillingRule.NonZero, width, 20);
            bool[] on = new bool[width];
            for (int x = 0; x < width; x++)
            {
                on[x] = s.At(x, 10) == 255 && s.At(x, 9) == 255;
                Assert.True(s.At(x, 10) == 0 || s.At(x, 10) == 255, "unexpected partial cover at " + x);
            }
            return on;
        }

        [Fact]
        public void SimpleDashPatternWithoutPhase()
        {
            bool[] on = DashRow(new float[] { 10, 10 }, 0);
            for (int x = 0; x < 100; x++)
            {
                Assert.Equal((x / 10) % 2 == 0, on[x]);
            }
            Assert.False(on[100]);
        }

        [Fact]
        public void DashPhaseShiftsThePattern()
        {
            bool[] on = DashRow(new float[] { 10, 10 }, 5);
            // first dash is only 5 long
            for (int x = 0; x < 5; x++) Assert.True(on[x], "x=" + x);
            for (int x = 5; x < 15; x++) Assert.False(on[x], "x=" + x);
            for (int x = 15; x < 25; x++) Assert.True(on[x], "x=" + x);
            for (int x = 25; x < 35; x++) Assert.False(on[x], "x=" + x);
        }

        [Fact]
        public void PhaseLargerThanTheCycleWraps()
        {
            bool[] a = DashRow(new float[] { 10, 10 }, 5);
            bool[] b = DashRow(new float[] { 10, 10 }, 25);
            for (int x = 0; x < 100; x++) Assert.Equal(a[x], b[x]);
        }

        [Fact]
        public void NegativePhaseIsIncrementedByTwiceTheDashSum()
        {
            // -5 on a cycle of 20 behaves as 15: 5 more units of gap, then a dash
            bool[] on = DashRow(new float[] { 10, 10 }, -5);
            for (int x = 0; x < 5; x++) Assert.False(on[x], "x=" + x);
            for (int x = 5; x < 15; x++) Assert.True(on[x], "x=" + x);
            for (int x = 15; x < 25; x++) Assert.False(on[x], "x=" + x);
            bool[] same = DashRow(new float[] { 10, 10 }, 15);
            for (int x = 0; x < 100; x++) Assert.Equal(same[x], on[x]);
        }

        [Fact]
        public void OddSizedDashArrayRepeatsWithInvertedPhase()
        {
            // [5 2 1]: on 5, off 2, on 1, then off 5, on 2, off 1 (cycle of 16)
            bool[] on = DashRow(new float[] { 5, 2, 1 }, 0);
            bool[] expectedCycle = new bool[16];
            for (int x = 0; x < 5; x++) expectedCycle[x] = true;
            expectedCycle[7] = true;
            expectedCycle[13] = true;
            expectedCycle[14] = true;
            for (int x = 0; x < 100; x++)
            {
                Assert.Equal(expectedCycle[x % 16], on[x]);
            }
        }

        [Fact]
        public void DashedVerticesOfAPlainLine()
        {
            ConvDash dash = new ConvDash(Line(0, 0, 25, 0));
            dash.AddDash(10);
            dash.AddDash(5);
            dash.DashStart(0);
            List<float[]> v = AggTestUtil.Collect(dash);
            Assert.Equal(4, v.Count);
            Assert.Equal(AggBasics.PathCmdMoveTo, (uint)v[0][0]);
            Assert.Equal(0f, v[0][1], 4);
            Assert.Equal(AggBasics.PathCmdLineTo, (uint)v[1][0]);
            Assert.Equal(10f, v[1][1], 4);
            Assert.Equal(AggBasics.PathCmdMoveTo, (uint)v[2][0]);
            Assert.Equal(15f, v[2][1], 4);
            Assert.Equal(AggBasics.PathCmdLineTo, (uint)v[3][0]);
            Assert.Equal(25f, v[3][1], 4);
        }

        [Fact]
        public void DashedClosedPathReturnsToTheStart()
        {
            ConvDash dash = new ConvDash(AggTestUtil.Rect(5, 5, 25, 25));
            dash.AddDash(10);
            dash.AddDash(10);
            dash.DashStart(0);
            ConvStroke stroke = new ConvStroke(dash);
            stroke.Width = 2;
            CoverageSink s = AggTestUtil.Fill(stroke, FillingRule.NonZero, 30, 30);
            // perimeter 80, half dashed: four dashes of 10 x 2
            Assert.InRange(s.Area(), 79, 81);
        }

        [Fact]
        public void DashStartRequiresAPositiveTotalLength()
        {
            ConvDash dash = new ConvDash(Line(0, 0, 10, 0));
            Assert.Throws<InvalidOperationException>(() => dash.DashStart(0));
            dash.AddDash(0);
            Assert.Throws<InvalidOperationException>(() => dash.DashStart(0));
            dash.AddDash(3);
            Assert.Throws<ArgumentException>(() => dash.DashStart(float.NaN));
            dash.DashStart(1);
        }

        [Fact]
        public void DashGeneratorWithoutDashesProducesNothing()
        {
            ConvDash dash = new ConvDash(Line(0, 0, 10, 0));
            Assert.Empty(AggTestUtil.Collect(dash));
        }

        [Fact]
        public void OnlyTheFirst32DashesAreUsed()
        {
            VcgenDash gen = new VcgenDash();
            for (int i = 0; i < 40; i++) gen.AddDash(1);
            gen.DashStart(0);
            gen.AddVertex(0, 0, AggBasics.PathCmdMoveTo);
            gen.AddVertex(100, 0, AggBasics.PathCmdLineTo);
            gen.Rewind(0);
            int count = 0;
            float x, y;
            while (!AggBasics.IsStop(gen.Vertex(out x, out y)))
            {
                count++;
                Assert.True(count < 1000);
            }
            // 100 units / 1 per dash entry: one vertex per dash boundary (plus the start)
            Assert.InRange(count, 100, 102);
        }

        [Fact]
        public void ShortenTrimsTheEndOfTheLine()
        {
            ConvDash dash = new ConvDash(Line(0, 0, 20, 0));
            dash.AddDash(100);
            dash.AddDash(1);
            dash.DashStart(0);
            dash.Shorten = 5;
            List<float[]> v = AggTestUtil.Collect(dash);
            Assert.Equal(15f, v[v.Count - 1][1], 3);
        }
    }
}
