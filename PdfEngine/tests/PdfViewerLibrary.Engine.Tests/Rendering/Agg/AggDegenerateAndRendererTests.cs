using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering.Agg;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Agg
{
    public class AggDegenerateAndRendererTests
    {
        // ---- degenerate and hostile input -----------------------------------------------

        [Fact]
        public void ZeroLengthAndEmptyPathsProduceNoScanlines()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            Assert.False(ras.RewindScanlines());

            PathStorage point = new PathStorage();
            point.MoveTo(5, 5);
            point.LineTo(5, 5);
            point.EndPoly();
            Assert.Equal(0.0, AggTestUtil.Fill(point, FillingRule.NonZero, 10, 10).Area());

            // a polygon with zero area (collinear points)
            Assert.Equal(0.0, AggTestUtil.Fill(AggTestUtil.Poly(1, 1, 5, 5, 9, 9), FillingRule.NonZero, 10, 10).Area(), 3);
        }

        [Fact]
        public void StrokingAZeroLengthSegmentProducesNothing()
        {
            PathStorage p = new PathStorage();
            p.MoveTo(5, 5);
            p.LineTo(5, 5);
            ConvStroke stroke = new ConvStroke(p);
            stroke.Width = 4;
            stroke.LineCap = LineCap.Round;
            Assert.Empty(AggTestUtil.Collect(stroke));
        }

        [Fact]
        public void BuildAggPathWidensALoneZeroLengthLine()
        {
            List<AggPathPoint> pts = new List<AggPathPoint>
            {
                new AggPathPoint(5, 5, AggPathPointType.Move, false),
                new AggPathPoint(5, 5, AggPathPointType.Line, false),
            };
            PathStorage p = AggPathHelpers.BuildAggPath(pts, null);
            Assert.Equal(2, p.TotalVertices);
            float x, y;
            p.Vertex(1, out x, out y);
            Assert.Equal(6f, x);
            Assert.Equal(5f, y);

            // not alone (followed by another segment): left as is
            pts.Add(new AggPathPoint(8, 8, AggPathPointType.Line, false));
            p = AggPathHelpers.BuildAggPath(pts, null);
            p.Vertex(1, out x, out y);
            Assert.Equal(5f, x);

            ConvStroke stroke = new ConvStroke(AggPathHelpers.BuildAggPath(new AggPathPoint[]
            {
                new AggPathPoint(5, 5, AggPathPointType.Move, false),
                new AggPathPoint(5, 5, AggPathPointType.Line, false),
            }, null));
            stroke.Width = 2;
            Assert.InRange(AggTestUtil.Fill(stroke, FillingRule.NonZero, 12, 12).Area(), 1.9, 2.1);
        }

        [Fact]
        public void BuildAggPathClampsCoordinatesAndTransforms()
        {
            List<AggPathPoint> pts = new List<AggPathPoint>
            {
                new AggPathPoint(-1e9f, 1e9f, AggPathPointType.Move, false),
                new AggPathPoint(float.PositiveInfinity, 3, AggPathPointType.Line, false),
            };
            PathStorage p = AggPathHelpers.BuildAggPath(pts, null);
            float x, y;
            p.Vertex(0, out x, out y);
            Assert.Equal(-32000f, x);
            Assert.Equal(32000f, y);
            p.Vertex(1, out x, out y);
            Assert.Equal(32000f, x);

            p = AggPathHelpers.BuildAggPath(new AggPathPoint[]
            {
                new AggPathPoint(1, 2, AggPathPointType.Move, false),
                new AggPathPoint(3, 4, AggPathPointType.Line, true),
            }, new AggMatrix(2, 0, 0, 3, 10, 20));
            p.Vertex(0, out x, out y);
            Assert.Equal(12f, x);
            Assert.Equal(26f, y);
            p.Vertex(1, out x, out y);
            Assert.Equal(16f, x);
            Assert.Equal(32f, y);
            // close_figure_ appends an end_poly
            Assert.Equal(3, p.TotalVertices);
            Assert.True(AggBasics.IsClose(p.Command(2)));
        }

        [Fact]
        public void BuildAggPathFlattensBeziersAndDropsIncompleteOnes()
        {
            List<AggPathPoint> pts = new List<AggPathPoint>
            {
                new AggPathPoint(0, 0, AggPathPointType.Move, false),
                new AggPathPoint(0, 10, AggPathPointType.Bezier, false),
                new AggPathPoint(10, 10, AggPathPointType.Bezier, false),
                new AggPathPoint(10, 0, AggPathPointType.Bezier, true),
            };
            PathStorage p = AggPathHelpers.BuildAggPath(pts, null);
            Assert.True(p.TotalVertices > 6);
            float x, y;
            // end_poly was appended after the curve's last point
            Assert.True(AggBasics.IsClose(p.Command(p.TotalVertices - 1)));
            p.Vertex(p.TotalVertices - 2, out x, out y);
            Assert.Equal(10f, x);
            Assert.Equal(0f, y);

            // a bezier point without its two companions is skipped
            pts.RemoveAt(3);
            p = AggPathHelpers.BuildAggPath(pts, null);
            Assert.Equal(1, p.TotalVertices);
        }

        [Fact]
        public void NaNCoordinatesAreTreatedAsZero()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Poly(float.NaN, 10, 10, 10, 10, 20), FillingRule.NonZero, 30, 30);
            // (0,10) (10,10) (10,20): right triangle with legs of 10
            Assert.InRange(s.Area(), 49.7, 50.3);
            Assert.Equal(0.0, AggTestUtil.Fill(AggTestUtil.Poly(float.NaN, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN), FillingRule.NonZero, 30, 30).Area());
        }

        [Fact]
        public void InfiniteCoordinatesSaturateAndAreClippedToTheBox()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Rect(float.NegativeInfinity, float.NegativeInfinity, float.PositiveInfinity, float.PositiveInfinity), FillingRule.NonZero, 20, 20);
            Assert.Equal(400.0, s.Area(), 3);
        }

        [Fact]
        public void VeryLargePathIsClippedToTheBox()
        {
            CoverageSink s = AggTestUtil.Fill(AggTestUtil.Rect(-1e30f, -1e30f, 1e30f, 1e30f), FillingRule.NonZero, 20, 20);
            Assert.Equal(400.0, s.Area(), 3);
            s = AggTestUtil.Fill(AggTestUtil.Poly(-1e9f, 5, 1e9f, 5, 1e9f, 9, -1e9f, 9), FillingRule.NonZero, 20, 20);
            Assert.Equal(80.0, s.Area(), 3);
        }

        [Fact]
        public void VeryLargeUnclippedPathDoesNotHangOrThrow()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Poly(0, 0, 1e9f, 0, 1e9f, 1e9f));
            // the cell table cannot be built for such a range: nothing is rendered
            CoverageSink sink = new CoverageSink(4, 4);
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), sink, false);
            Assert.Equal(0.0, sink.Area());
        }

        [Fact]
        public void LargeButSortableUnclippedPathRenders()
        {
            // 40000 pixels wide fits the 24.8 range; lines longer than the dx limit are split
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Poly(0, 0, 30000, 0, 30000, 3, 0, 3));
            Assert.True(ras.RewindScanlines());
            Assert.Equal(0, ras.MinX);
            Assert.Equal(30000, ras.MaxX);
        }

        [Fact]
        public void StrokeOfHugeAndNaNPathsTerminates()
        {
            PathStorage p = new PathStorage();
            p.MoveTo(0, 0);
            p.LineTo(1e30f, 1e30f);
            p.LineTo(float.NaN, 5);
            p.LineTo(10, 10);
            ConvStroke stroke = new ConvStroke(p);
            stroke.Width = 5;
            stroke.LineJoin = LineJoin.Round;
            stroke.LineCap = LineCap.Round;
            List<float[]> v = AggTestUtil.Collect(stroke);
            Assert.NotNull(v);
        }

        [Fact]
        public void ThinStrokeWidthZeroIsWidenedToOneDevicePixel()
        {
            AggStrokeState state = new AggStrokeState { LineWidth = 0 };
            PathStorage path = AggTestUtil.Poly(5, 10, 25, 10);
            // open the polygon: a plain line
            path = new PathStorage();
            path.MoveTo(5, 10);
            path.LineTo(25, 10);
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, 40, 20);
            AggPathHelpers.RasterizeStroke(ras, path, new AggMatrix(1, 0, 0, 1, 0, 0), state, 1, false);
            // width 1 straddles two pixel rows (half covered each): 20 x 1
            Assert.InRange(AggTestUtil.FillRasterizer(ras, 40, 20).Area(), 19.9, 20.2);
        }

        [Fact]
        public void RasterizeStrokeAppliesTheMatrixToTheOutline()
        {
            AggStrokeState state = new AggStrokeState { LineWidth = 2 };
            PathStorage path = new PathStorage();
            path.MoveTo(5, 10);
            path.LineTo(25, 10);
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            AggPathHelpers.RasterizeStroke(ras, path, new AggMatrix(1, 0, 0, 1, 0, 30), state, 1, false);
            CoverageSink s = AggTestUtil.FillRasterizer(ras, 40, 50);
            Assert.Equal(40.0, s.Area(), 1);
            Assert.Equal(255, s.At(10, 40));
            Assert.Equal(0, s.At(10, 10));
        }

        [Fact]
        public void RasterizeStrokeIgnoresTinyOrNonFiniteDashCycles()
        {
            PathStorage path = new PathStorage();
            path.MoveTo(5, 10);
            path.LineTo(35, 10);
            double solid = StrokeArea(path, new AggStrokeState { LineWidth = 2 });
            Assert.Equal(60.0, solid, 1);
            Assert.Equal(solid, StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[] { 0.01f, 0.01f } }), 1);
            Assert.Equal(solid, StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[] { float.NaN, 3 } }), 1);
            Assert.Equal(solid, StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[] { 3, float.PositiveInfinity } }), 1);
            Assert.Equal(solid, StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[0] }), 1);
        }

        [Fact]
        public void RasterizeStrokeDashesAndHandlesZeroLengthEntries()
        {
            PathStorage path = new PathStorage();
            path.MoveTo(0, 10);
            path.LineTo(40, 10);
            // 4 on, 4 off over 40 units: 20 units drawn
            Assert.Equal(40.0, StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[] { 4, 4 } }), 1);
            // zero-length "on" entries are replaced by 0.1 so the pattern still terminates
            double zero = StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[] { 0, 4 } });
            Assert.InRange(zero, 0.5, 4);
            // negative entries are made positive (fabs); phase applies
            double neg = StrokeArea(path, new AggStrokeState { LineWidth = 2, DashArray = new float[] { 4, -4 }, DashPhase = 2 });
            Assert.True(neg > 0);
        }

        [Fact]
        public void RasterizeStrokeMapsCapsAndJoins()
        {
            PathStorage path = new PathStorage();
            path.MoveTo(10, 10);
            path.LineTo(30, 10);
            double butt = StrokeArea(path, new AggStrokeState { LineWidth = 4, LineCap = AggStrokeCap.Butt });
            double square = StrokeArea(path, new AggStrokeState { LineWidth = 4, LineCap = AggStrokeCap.Square });
            double round = StrokeArea(path, new AggStrokeState { LineWidth = 4, LineCap = AggStrokeCap.Round });
            Assert.Equal(80.0, butt, 1);
            Assert.Equal(96.0, square, 1);
            Assert.True(round > butt && round < square);

            PathStorage elbow = new PathStorage();
            elbow.MoveTo(10, 10);
            elbow.LineTo(30, 10);
            elbow.LineTo(30, 30);
            double miter = StrokeArea(elbow, new AggStrokeState { LineWidth = 4, LineJoin = AggStrokeJoin.Miter });
            double roundJ = StrokeArea(elbow, new AggStrokeState { LineWidth = 4, LineJoin = AggStrokeJoin.Round });
            double bevel = StrokeArea(elbow, new AggStrokeState { LineWidth = 4, LineJoin = AggStrokeJoin.Bevel });
            Assert.Equal(160.0, miter, 1);
            Assert.True(roundJ < miter && roundJ > bevel);
        }

        private static double StrokeArea(PathStorage path, AggStrokeState state)
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, 60, 60);
            AggPathHelpers.RasterizeStroke(ras, path, null, state, 1, false);
            return AggTestUtil.FillRasterizer(ras, 60, 60).Area();
        }

        // ---- renderers ------------------------------------------------------------------

        [Fact]
        public void RenderingBufferRowsFollowTheStride()
        {
            byte[] buf = new byte[40];
            RenderingBuffer rb = new RenderingBuffer(buf, 8, 4, 10);
            Assert.Equal(0, rb.Row(0));
            Assert.Equal(30, rb.Row(3));
            Assert.Equal(10u, rb.StrideAbs);
            RenderingBuffer flipped = new RenderingBuffer(buf, 8, 4, -10);
            Assert.Equal(30, flipped.Row(0));
            Assert.Equal(0, flipped.Row(3));
            Assert.Equal(10u, flipped.StrideAbs);
            Assert.Equal(8u, rb.Width);
            Assert.Equal(4u, rb.Height);
        }

        [Fact]
        public void Gray8BlendFormula()
        {
            byte[] buf = new byte[4 * 4];
            PixfmtGray8 pix = new PixfmtGray8(new RenderingBuffer(buf, 4, 4, 4));
            pix.BlendPixel(1, 1, new Gray8(255), 255);
            Assert.Equal(255, buf[5]);
            pix.BlendPixel(2, 1, new Gray8(255), 128);
            // alpha = (255 * 129) >> 8 = 128; v = (255 * 128) >> 8 = 127
            Assert.Equal(127, buf[6]);
            pix.BlendPixel(3, 1, new Gray8(255), 0);
            Assert.Equal(0, buf[7]);
            pix.BlendPixel(0, 1, new Gray8(255, 0), 255);
            Assert.Equal(0, buf[4]);
            pix.CopyPixel(0, 0, new Gray8(77));
            Assert.Equal(77, pix.Pixel(0, 0).V);
        }

        [Fact]
        public void RendererBaseClipsHlinesAndSpans()
        {
            byte[] buf = new byte[10 * 4];
            PixfmtGray8 pix = new PixfmtGray8(new RenderingBuffer(buf, 10, 4, 10));
            RendererBase<PixfmtGray8, Gray8> ren = new RendererBase<PixfmtGray8, Gray8>(pix);
            Assert.Equal(new RectInt(0, 0, 9, 3), ren.ClipBox);
            ren.BlendHline(-5, 1, 3, new Gray8(255), 255);
            for (int x = 0; x < 10; x++) Assert.Equal(x <= 3 ? 255 : 0, buf[10 + x]);
            ren.BlendHline(8, 2, 20, new Gray8(255), 255);
            Assert.Equal(0, buf[27]);
            Assert.Equal(255, buf[28]);
            Assert.Equal(255, buf[29]);
            // out of vertical range or fully outside horizontally: ignored
            ren.BlendHline(0, 4, 5, new Gray8(255), 255);
            ren.BlendHline(0, -1, 5, new Gray8(255), 255);
            ren.BlendHline(12, 0, 15, new Gray8(255), 255);
            for (int x = 0; x < 10; x++) Assert.Equal(0, buf[x]);

            byte[] covers = { 255, 255, 255, 255, 255, 255 };
            ren.BlendSolidHspan(-2, 3, 6, new Gray8(255), covers, 0);
            for (int x = 0; x < 10; x++) Assert.Equal(x < 4 ? 255 : 0, buf[30 + x]);
            ren.BlendSolidHspan(8, 0, 6, new Gray8(255), covers, 0);
            Assert.Equal(255, buf[8]);
            Assert.Equal(255, buf[9]);
            ren.BlendSolidHspan(-9, 0, 3, new Gray8(1), covers, 0);
            Assert.Equal(0, buf[0]);
        }

        [Fact]
        public void Gray8OffsetRendererBuildsAClipMask()
        {
            // PDFium renders clip paths into a mask covering only the path bounds
            int left = 4, top = 6;
            byte[] mask = new byte[8 * 6];
            PixfmtGray8 pix = new PixfmtGray8(new RenderingBuffer(mask, 8, 6, 8));
            RendererBase<PixfmtGray8, Gray8> baseRen = new RendererBase<PixfmtGray8, Gray8>(pix);
            RendererScanLineAaOffset<PixfmtGray8, Gray8> ren =
                new RendererScanLineAaOffset<PixfmtGray8, Gray8>(baseRen, (uint)left, (uint)top);
            ren.Color = new Gray8(255);
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, 30, 30);
            ras.AddPath(AggTestUtil.Rect(5, 7, 9.5f, 11));
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), ren, false);
            // device x 5..9.5 -> mask x 1..5.5, device y 7..11 -> mask y 1..5
            Assert.Equal(255, mask[1 * 8 + 1]);
            Assert.Equal(255, mask[4 * 8 + 4]);
            Assert.InRange((int)mask[2 * 8 + 5], 120, 130);
            Assert.Equal(0, mask[1 * 8 + 6]);
            Assert.Equal(0, mask[0 * 8 + 1]);
            Assert.Equal(0, mask[5 * 8 + 1]);
            Assert.Equal(0, mask[1 * 8 + 0]);
        }

        [Fact]
        public void BgraRendererCompositesOverTheBackground()
        {
            int w = 20, h = 20;
            byte[] buf = new byte[w * h * 4];
            BgraSolidRenderer ren = new BgraSolidRenderer(buf, w, h);
            ren.Clear(255, 255, 255, 255);
            ren.SetColor(255, 0, 0, 255);
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.ClipBox(0, 0, w, h);
            ras.AddPath(AggTestUtil.Rect(2, 2, 10.5f, 8));
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), ren, false);

            int p = (4 * w + 4) * 4;
            Assert.Equal(0, buf[p]);
            Assert.Equal(0, buf[p + 1]);
            Assert.Equal(255, buf[p + 2]);
            Assert.Equal(255, buf[p + 3]);
            // half covered pixel at x=10: red over white at 50%
            p = (4 * w + 10) * 4;
            Assert.InRange((int)buf[p + 1], 126, 129);
            Assert.Equal(255, buf[p + 2]);
            Assert.Equal(255, buf[p + 3]);
            // outside: untouched white
            p = (4 * w + 12) * 4;
            Assert.Equal(255, buf[p]);
            Assert.Equal(255, buf[p + 1]);
            p = (10 * w + 4) * 4;
            Assert.Equal(255, buf[p + 1]);
        }

        [Fact]
        public void BgraRendererOnATransparentBackgroundKeepsTheSourceAlpha()
        {
            int w = 8, h = 8;
            byte[] buf = new byte[w * h * 4];
            BgraSolidRenderer ren = new BgraSolidRenderer(buf, w, h);
            ren.SetColor(10, 20, 30, 128);
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(1, 1, 4, 4));
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), ren, false);
            int p = (2 * w + 2) * 4;
            Assert.Equal(30, buf[p]);
            Assert.Equal(20, buf[p + 1]);
            Assert.Equal(10, buf[p + 2]);
            Assert.Equal(128, buf[p + 3]);
        }

        [Fact]
        public void BgraRendererClipsToTheBuffer()
        {
            int w = 8, h = 8;
            byte[] buf = new byte[w * h * 4];
            BgraSolidRenderer ren = new BgraSolidRenderer(buf, w, h);
            ren.SetColor(1, 2, 3, 255);
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(-5, -5, 20, 20));
            AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), ren, false);
            for (int i = 0; i < w * h; i++)
            {
                Assert.Equal(255, buf[i * 4 + 3]);
            }
            Assert.Throws<ArgumentException>(() => new BgraSolidRenderer(new byte[10], 8, 8));
            Assert.Throws<ArgumentNullException>(() => new BgraSolidRenderer(null, 8, 8));
        }

        [Fact]
        public void BgraOverCompositeOfTwoTranslucentShapes()
        {
            int w = 8, h = 8;
            byte[] buf = new byte[w * h * 4];
            BgraSolidRenderer ren = new BgraSolidRenderer(buf, w, h);
            ren.SetColor(255, 0, 0, 128);
            for (int k = 0; k < 2; k++)
            {
                RasterizerScanlineAa ras = new RasterizerScanlineAa();
                ras.AddPath(AggTestUtil.Rect(0, 0, 8, 8));
                AggRenderScanlines.RenderScanlines(ras, new ScanlineU8(), ren, false);
            }
            // alpha: 128 then 128 over 128 -> 128 + 128*(127/255) = 192
            Assert.InRange((int)buf[3], 191, 193);
            Assert.Equal(255, buf[2]);
            Assert.Equal(0, buf[0]);
        }

        // ---- scanline -------------------------------------------------------------------

        [Fact]
        public void ScanlineMergesAdjacentCellsAndSpans()
        {
            ScanlineU8 sl = new ScanlineU8();
            sl.Reset(0, 20);
            sl.ResetSpans();
            sl.AddCell(2, 10);
            sl.AddCell(3, 20);
            sl.AddSpan(4, 3, 255);
            sl.AddCell(10, 7);
            sl.Finalize(5);
            Assert.Equal(2u, sl.NumSpans);
            Assert.Equal(5, sl.Y);
            ScanlineU8.Span a = sl.Spans[sl.Begin];
            Assert.Equal(2, a.X);
            Assert.Equal(5, a.Len);
            Assert.Equal(10, sl.Covers[a.CoversOffset]);
            Assert.Equal(20, sl.Covers[a.CoversOffset + 1]);
            Assert.Equal(255, sl.Covers[a.CoversOffset + 2]);
            Assert.Equal(255, sl.Covers[a.CoversOffset + 4]);
            ScanlineU8.Span b = sl.Spans[sl.Begin + 1];
            Assert.Equal(10, b.X);
            Assert.Equal(1, b.Len);
            Assert.Equal(7, sl.Covers[b.CoversOffset]);
            sl.ResetSpans();
            Assert.Equal(0u, sl.NumSpans);
        }

        [Fact]
        public void ScanlineAddCellsCopiesCovers()
        {
            ScanlineU8 sl = new ScanlineU8();
            sl.Reset(10, 30);
            sl.ResetSpans();
            sl.AddCells(12, 3, new byte[] { 1, 2, 3, 4 }, 1);
            ScanlineU8.Span s = sl.Spans[sl.Begin];
            Assert.Equal(12, s.X);
            Assert.Equal(3, s.Len);
            Assert.Equal(2, sl.Covers[s.CoversOffset]);
            Assert.Equal(4, sl.Covers[s.CoversOffset + 2]);
        }

        [Fact]
        public void RenderScanlinesStopsWhenThePathIsEmpty()
        {
            CoverageSink sink = new CoverageSink(4, 4);
            AggRenderScanlines.RenderScanlines(new RasterizerScanlineAa(), new ScanlineU8(), sink, false);
            Assert.Equal(0, sink.Scanlines);
        }

        [Fact]
        public void SpansAreDeliveredTopToBottom()
        {
            RasterizerScanlineAa ras = new RasterizerScanlineAa();
            ras.AddPath(AggTestUtil.Rect(2, 2, 6, 6));
            ras.AddPath(AggTestUtil.Rect(10, 8, 14, 12));
            List<int> ys = new List<int>();
            ras.RewindScanlines();
            ScanlineU8 sl = new ScanlineU8();
            sl.Reset(ras.MinX, ras.MaxX);
            while (ras.SweepScanline(sl, false))
            {
                ys.Add(sl.Y);
            }
            // rows 2..5 and 8..11 (empty rows 6, 7 are skipped)
            Assert.Equal(new[] { 2, 3, 4, 5, 8, 9, 10, 11 }, ys.ToArray());
        }
    }
}
