using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering.Agg;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Agg
{
    public class AggPathTests
    {
        // ---- curves ---------------------------------------------------------------------

        private static double BezierDistance(float[] c, double px, double py)
        {
            double best = double.MaxValue;
            for (int i = 0; i <= 4000; i++)
            {
                double t = i / 4000.0, u = 1 - t;
                double x = u * u * u * c[0] + 3 * u * u * t * c[2] + 3 * u * t * t * c[4] + t * t * t * c[6];
                double y = u * u * u * c[1] + 3 * u * u * t * c[3] + 3 * u * t * t * c[5] + t * t * t * c[7];
                double d = Math.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                if (d < best) best = d;
            }
            return best;
        }

        [Fact]
        public void CurveStartsWithMoveToAndEndsAtTheLastControlPoint()
        {
            Curve4 curve = new Curve4(10, 10, 10, 50, 50, 50, 50, 10);
            List<float[]> v = AggTestUtil.Collect(curve);
            Assert.True(v.Count > 8);
            Assert.Equal(AggBasics.PathCmdMoveTo, (uint)v[0][0]);
            Assert.Equal(10f, v[0][1]);
            Assert.Equal(10f, v[0][2]);
            for (int i = 1; i < v.Count; i++)
            {
                Assert.Equal(AggBasics.PathCmdLineTo, (uint)v[i][0]);
            }
            Assert.Equal(50f, v[v.Count - 1][1]);
            Assert.Equal(10f, v[v.Count - 1][2]);
        }

        [Fact]
        public void FlattenedCurvePointsStayCloseToTheCurve()
        {
            float[][] curves =
            {
                new float[] { 10, 10, 10, 50, 50, 50, 50, 10 },
                new float[] { 0, 0, 100, 0, 0, 100, 100, 100 },
                new float[] { 0, 0, 200, 150, -100, 150, 100, 0 },
                new float[] { 5, 5, 6, 5.5f, 7, 5.5f, 8, 5 },
            };
            foreach (float[] c in curves)
            {
                Curve4 curve = new Curve4(c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7]);
                foreach (float[] p in AggTestUtil.Collect(curve))
                {
                    // vertices are curve points or control-polygon midpoints within the flatness bound
                    Assert.True(BezierDistance(c, p[1], p[2]) < 1.0, "vertex " + p[1] + "," + p[2]);
                }
            }
        }

        [Fact]
        public void FlattenedPolylineApproximatesTheCurveWithinAFewTenthsOfAPixel()
        {
            float[] c = { 0, 0, 0, 100, 100, 100, 100, 0 };
            Curve4 curve = new Curve4(c[0], c[1], c[2], c[3], c[4], c[5], c[6], c[7]);
            List<float[]> v = AggTestUtil.Collect(curve);
            double worst = 0;
            for (int i = 0; i + 1 < v.Count; i++)
            {
                // distance of curve samples to the polyline segment i..i+1 is bounded by the
                // curve's distance to the polyline; check segment midpoints against the curve
                double mx = (v[i][1] + v[i + 1][1]) / 2, my = (v[i][2] + v[i + 1][2]) / 2;
                worst = Math.Max(worst, BezierDistance(c, mx, my));
            }
            Assert.True(worst < 0.5, "worst chord midpoint distance " + worst);
        }

        [Fact]
        public void StraightCurveFlattensToFewPoints()
        {
            Curve4 curve = new Curve4(0, 0, 10, 10, 20, 20, 30, 30);
            List<float[]> v = AggTestUtil.Collect(curve);
            Assert.InRange(v.Count, 2, 4);
            Assert.Equal(30f, v[v.Count - 1][1]);
        }

        [Fact]
        public void CurvedSegmentUsesMorePointsWhenItIsBigger()
        {
            int small = AggTestUtil.Collect(new Curve4(0, 0, 0, 10, 10, 10, 10, 0)).Count;
            int big = AggTestUtil.Collect(new Curve4(0, 0, 0, 1000, 1000, 1000, 1000, 0)).Count;
            Assert.True(big > small * 4);
        }

        [Fact]
        public void DegenerateCurveWithCoincidentPointsTerminates()
        {
            List<float[]> v = AggTestUtil.Collect(new Curve4(5, 5, 5, 5, 5, 5, 5, 5));
            Assert.InRange(v.Count, 2, 4);
            Assert.Equal(5f, v[0][1]);
        }

        [Fact]
        public void HugeCurveRespectsTheRecursionLimit()
        {
            List<float[]> v = AggTestUtil.Collect(new Curve4(0, 0, 1e7f, 1e7f, -1e7f, 1e7f, 0, 0));
            // 2^17 points at most
            Assert.True(v.Count <= (1 << 17) + 2);
            Assert.True(v.Count > 1000);
        }

        [Fact]
        public void CurveVertexSourceCanBeRewound()
        {
            Curve4 curve = new Curve4(0, 0, 0, 10, 10, 10, 10, 0);
            int a = AggTestUtil.Collect(curve).Count;
            int b = AggTestUtil.Collect(curve).Count;
            Assert.Equal(a, b);
            curve.Reset();
            Assert.Empty(AggTestUtil.Collect(curve));
        }

        // ---- path storage ---------------------------------------------------------------

        [Fact]
        public void PathStorageStoresVerticesAndCommands()
        {
            PathStorage p = new PathStorage();
            p.MoveTo(1, 2);
            p.LineTo(3, 4);
            p.Curve4(5, 6, 7, 8, 9, 10);
            Assert.Equal(5, p.TotalVertices);
            float x, y;
            Assert.Equal(AggBasics.PathCmdMoveTo, p.Vertex(0, out x, out y));
            Assert.Equal(1f, x);
            Assert.Equal(2f, y);
            Assert.Equal(AggBasics.PathCmdCurve4, p.Vertex(4, out x, out y));
            Assert.Equal(9f, x);
            Assert.Equal(AggBasics.PathCmdLineTo, p.Command(1));
            Assert.Equal(AggBasics.PathCmdCurve4, p.LastVertex(out x, out y));
            Assert.Equal(10f, y);
            Assert.Equal(AggBasics.PathCmdCurve4, p.PrevVertex(out x, out y));
            Assert.Equal(7f, x);
        }

        [Fact]
        public void PathStorageIteratesAndRewinds()
        {
            PathStorage p = AggTestUtil.Poly(0, 0, 4, 0, 4, 4);
            List<float[]> v = AggTestUtil.Collect(p);
            // 3 vertices + end_poly
            Assert.Equal(4, v.Count);
            Assert.True(AggBasics.IsClose((uint)v[3][0]));
            Assert.Equal(4, AggTestUtil.Collect(p).Count);
            float x, y;
            PathStorage.VertexSource src = new PathStorage.VertexSource(p);
            src.Rewind(2);
            Assert.Equal(AggBasics.PathCmdLineTo, src.Vertex(out x, out y));
            Assert.Equal(4f, x);
            Assert.Equal(4f, y);
        }

        [Fact]
        public void PathStorageGrowsPastItsInitialCapacity()
        {
            PathStorage p = new PathStorage();
            for (int i = 0; i < 5000; i++)
            {
                p.AddVertex(i, -i, i == 0 ? AggBasics.PathCmdMoveTo : AggBasics.PathCmdLineTo);
            }
            Assert.Equal(5000, p.TotalVertices);
            float x, y;
            p.Vertex(4999, out x, out y);
            Assert.Equal(4999f, x);
            Assert.Equal(-4999f, y);
        }

        [Fact]
        public void EndPolyIsOnlyAddedAfterAVertex()
        {
            PathStorage p = new PathStorage();
            p.EndPoly();
            Assert.Equal(0, p.TotalVertices);
            p.MoveTo(1, 1);
            p.EndPoly();
            Assert.Equal(2, p.TotalVertices);
            Assert.True(AggBasics.IsClose(p.Command(1)));
            p.EndPoly();
            Assert.Equal(2, p.TotalVertices);
        }

        [Fact]
        public void AddPathTurnsInnerMoveToIntoLineToWhenSolid()
        {
            PathStorage a = new PathStorage();
            a.MoveTo(0, 0);
            a.LineTo(1, 1);
            PathStorage b = new PathStorage();
            b.MoveTo(5, 5);
            b.LineTo(6, 6);
            a.AddPath(b);
            Assert.Equal(4, a.TotalVertices);
            Assert.Equal(AggBasics.PathCmdLineTo, a.Command(2));

            PathStorage c = new PathStorage();
            c.MoveTo(0, 0);
            c.AddPath(b, 0, false);
            Assert.Equal(AggBasics.PathCmdMoveTo, c.Command(1));

            PathStorage d = new PathStorage();
            d.AddPath(b);
            Assert.Equal(AggBasics.PathCmdMoveTo, d.Command(0));
        }

        // ---- clipping -------------------------------------------------------------------

        private static readonly RectInt Box = new RectInt(0, 0, 100, 100);

        private static uint Clip(int x1, int y1, int x2, int y2, int[] x, int[] y)
        {
            return ClipLiangBarsky.Clip(x1, y1, x2, y2, Box, x, y);
        }

        [Fact]
        public void ClippingFlagsMarkTheOutsideSides()
        {
            Assert.Equal(0u, ClipLiangBarsky.ClippingFlags(50, 50, Box));
            Assert.Equal(1u, ClipLiangBarsky.ClippingFlags(101, 50, Box));
            Assert.Equal(2u, ClipLiangBarsky.ClippingFlags(50, 101, Box));
            Assert.Equal(4u, ClipLiangBarsky.ClippingFlags(-1, 50, Box));
            Assert.Equal(8u, ClipLiangBarsky.ClippingFlags(50, -1, Box));
            Assert.Equal(9u, ClipLiangBarsky.ClippingFlags(101, -1, Box));
            Assert.Equal(0u, ClipLiangBarsky.ClippingFlags(0, 100, Box));
        }

        [Fact]
        public void LiangBarskyEntersFromTheLeft()
        {
            int[] x = new int[4], y = new int[4];
            Assert.Equal(2u, Clip(-100, 50, 50, 50, x, y));
            Assert.Equal(0, x[0]);
            Assert.Equal(50, y[0]);
            Assert.Equal(50, x[1]);
            Assert.Equal(50, y[1]);
        }

        [Fact]
        public void LiangBarskyCrossingTheWholeBox()
        {
            int[] x = new int[4], y = new int[4];
            Assert.Equal(2u, Clip(-10, 50, 110, 50, x, y));
            Assert.Equal(0, x[0]);
            Assert.Equal(100, x[1]);
            Assert.Equal(50, y[0]);
            Assert.Equal(50, y[1]);
        }

        [Fact]
        public void LiangBarskyDiagonalHitsBothSides()
        {
            int[] x = new int[4], y = new int[4];
            // entering exactly through the corner (0,0): AGG emits the corner twice, then the exit
            Assert.Equal(3u, Clip(-50, -50, 150, 150, x, y));
            Assert.Equal(0, x[0]);
            Assert.Equal(0, y[0]);
            Assert.Equal(0, x[1]);
            Assert.Equal(0, y[1]);
            Assert.Equal(100, x[2]);
            Assert.Equal(100, y[2]);
        }

        [Fact]
        public void LiangBarskyInsideSegmentReturnsTheEndPoint()
        {
            int[] x = new int[4], y = new int[4];
            Assert.Equal(1u, Clip(10, 10, 20, 20, x, y));
            Assert.Equal(20, x[0]);
            Assert.Equal(20, y[0]);
        }

        [Fact]
        public void LiangBarskyOutsideSegmentsReturnNothing()
        {
            int[] x = new int[4], y = new int[4];
            Assert.Equal(0u, Clip(-100, -100, -50, -50, x, y));
            Assert.Equal(0u, Clip(-100, 50, -1, 50, x, y));
            Assert.Equal(0u, Clip(150, 0, 150, 100, x, y));
        }

        [Fact]
        public void LiangBarskyCornerCutGivesTheCornerPoint()
        {
            int[] x = new int[4], y = new int[4];
            // the line grazes the box corner (0,100): both clipped points are that corner
            Assert.Equal(2u, Clip(-50, 50, 50, 150, x, y));
            Assert.Equal(0, x[0]);
            Assert.Equal(100, y[0]);
            Assert.Equal(0, x[1]);
            Assert.Equal(100, y[1]);
        }

        [Fact]
        public void LiangBarskyHandlesExtremeCoordinates()
        {
            int[] x = new int[4], y = new int[4];
            // the difference of the extremes is finite as a float: still clipped
            Assert.Equal(2u, Clip(int.MinValue, 50, int.MaxValue, 50, x, y));
            Assert.Equal(0, x[0]);
            Assert.Equal(100, x[1]);
        }

        [Fact]
        public void LiangBarskyVerticalAndHorizontalSegments()
        {
            int[] x = new int[4], y = new int[4];
            Assert.Equal(2u, Clip(40, -20, 40, 120, x, y));
            Assert.Equal(40, x[0]);
            Assert.Equal(0, y[0]);
            Assert.Equal(40, x[1]);
            Assert.Equal(100, y[1]);
        }

        // ---- vertex sequence / shorten / math -------------------------------------------

        [Fact]
        public void VertexSequenceDropsCoincidentVertices()
        {
            VertexSequence<VertexDist> vs = new VertexSequence<VertexDist>();
            vs.Add(new VertexDist(0, 0));
            vs.Add(new VertexDist(0, 0));
            vs.Add(new VertexDist(3, 4));
            vs.Add(new VertexDist(3, 4));
            vs.Add(new VertexDist(6, 8));
            vs.Close(false);
            Assert.Equal(3, vs.Size);
            Assert.Equal(5f, vs[0].Dist, 4);
            Assert.Equal(5f, vs[1].Dist, 4);
        }

        [Fact]
        public void VertexSequenceCloseRemovesALastVertexEqualToTheFirst()
        {
            VertexSequence<VertexDist> vs = new VertexSequence<VertexDist>();
            vs.Add(new VertexDist(0, 0));
            vs.Add(new VertexDist(10, 0));
            vs.Add(new VertexDist(10, 10));
            vs.Add(new VertexDist(0, 0));
            vs.Close(true);
            Assert.Equal(3, vs.Size);
            Assert.Equal(14.142136f, vs[2].Dist, 3);
        }

        [Fact]
        public void ShortenPathRemovesLengthFromTheEnd()
        {
            VertexSequence<VertexDist> vs = new VertexSequence<VertexDist>();
            vs.Add(new VertexDist(0, 0));
            vs.Add(new VertexDist(10, 0));
            vs.Add(new VertexDist(20, 0));
            vs.Close(false);
            ShortenPath.Apply(vs, 15, 0);
            Assert.Equal(2, vs.Size);
            Assert.Equal(5f, vs[1].X, 4);
        }

        [Fact]
        public void ShortenPathWithMoreThanTheLengthEmptiesTheSequence()
        {
            VertexSequence<VertexDist> vs = new VertexSequence<VertexDist>();
            vs.Add(new VertexDist(0, 0));
            vs.Add(new VertexDist(10, 0));
            vs.Close(false);
            // s > 0 and the single segment is shortened past its start
            ShortenPath.Apply(vs, 10, 0);
            Assert.True(vs.Size <= 1);
        }

        [Fact]
        public void PodDequeIndexesNextAndPreviousWrapAround()
        {
            PodDeque<int> d = new PodDeque<int>();
            for (int i = 0; i < 200; i++) d.Add(i);
            Assert.Equal(200, d.Size);
            Assert.Equal(199, d.Prev(0));
            Assert.Equal(0, d.Next(199));
            Assert.Equal(199, d.Last());
            d.ModifyLast(7);
            Assert.Equal(7, d.Last());
            d.CutAt(10);
            Assert.Equal(10, d.Size);
            d.RemoveAll();
            Assert.Equal(0, d.Size);
            d.RemoveLast();
            Assert.Equal(0, d.Size);
        }

        [Fact]
        public void MathHelpers()
        {
            Assert.Equal(5f, AggMath.CalcDistance(0, 0, 3, 4), 5);
            Assert.Equal(5f, AggMath.Sqrt2(3, 4), 5);
            float x, y;
            Assert.True(AggMath.CalcIntersection(0, 0, 10, 10, 0, 10, 10, 0, out x, out y));
            Assert.Equal(5f, x, 4);
            Assert.Equal(5f, y, 4);
            Assert.False(AggMath.CalcIntersection(0, 0, 10, 0, 0, 5, 10, 5, out x, out y));
            Assert.Equal(2f, AggMath.CalcLinePointDistance(0, 0, 10, 0, 5, 2) * -1, 4);
            Assert.Equal(5f, AggMath.CalcLinePointDistance(1, 1, 1, 1, 4, 5), 4);
            // positive on one side of the line, negative on the other
            Assert.True(AggMath.CalcPointLocation(0, 0, 10, 0, 5, 5) * AggMath.CalcPointLocation(0, 0, 10, 0, 5, -5) < 0);
        }

        [Fact]
        public void PathCommandPredicates()
        {
            Assert.True(AggBasics.IsVertex(AggBasics.PathCmdMoveTo));
            Assert.True(AggBasics.IsVertex(AggBasics.PathCmdCurve4));
            Assert.False(AggBasics.IsVertex(AggBasics.PathCmdStop));
            Assert.False(AggBasics.IsVertex(AggBasics.PathCmdEndPoly));
            Assert.True(AggBasics.IsDrawing(AggBasics.PathCmdLineTo));
            Assert.False(AggBasics.IsDrawing(AggBasics.PathCmdMoveTo));
            Assert.True(AggBasics.IsStop(AggBasics.PathCmdStop | AggBasics.PathFlagsJr));
            Assert.True(AggBasics.IsEndPoly(AggBasics.PathCmdEndPoly | AggBasics.PathFlagsClose));
            uint closeCw = AggBasics.PathCmdEndPoly | AggBasics.PathFlagsClose | AggBasics.PathFlagsCw;
            Assert.True(AggBasics.IsClose(closeCw));
            Assert.True(AggBasics.IsCw(closeCw));
            Assert.False(AggBasics.IsCcw(closeCw));
            Assert.True(AggBasics.IsOriented(closeCw));
            Assert.Equal(AggBasics.PathFlagsCw, AggBasics.GetOrientation(closeCw));
            Assert.Equal(AggBasics.PathCmdEndPoly | AggBasics.PathFlagsClose, AggBasics.ClearOrientation(closeCw));
            Assert.False(AggBasics.IsClose(AggBasics.PathCmdEndPoly));
            Assert.True(AggBasics.IsNextPoly(AggBasics.PathCmdMoveTo));
            Assert.False(AggBasics.IsNextPoly(AggBasics.PathCmdLineTo));
            Assert.Equal(AggBasics.PathFlagsClose, AggBasics.GetCloseFlag(closeCw));
            Assert.True(AggBasics.IsCurve(AggBasics.PathCmdCurve3));
            Assert.True(AggBasics.IsCurve4(AggBasics.PathCmdCurve4));
        }

        [Fact]
        public void RectHelpers()
        {
            RectInt r = new RectInt(10, 10, 0, 0);
            Assert.False(r.IsValid());
            r.Normalize();
            Assert.Equal(new RectInt(0, 0, 10, 10), r);
            RectInt c = new RectInt(5, 5, 20, 20);
            Assert.True(c.Clip(r));
            Assert.Equal(new RectInt(5, 5, 10, 10), c);
            RectInt far = new RectInt(50, 50, 60, 60);
            Assert.False(far.Clip(r));
            Assert.Equal(new RectInt(0, 0, 20, 20), RectInt.Unite(new RectInt(0, 0, 10, 10), new RectInt(5, 5, 20, 20)));
            Assert.Equal(new RectInt(5, 5, 10, 10), RectInt.Intersect(new RectInt(0, 0, 10, 10), new RectInt(5, 5, 20, 20)));
            RectFloat f = new RectFloat(2.5f, 2.5f, 1f, 1f);
            f.Normalize();
            Assert.Equal(1f, f.X1);
            Assert.Equal(2.5f, f.X2);
        }
    }
}
