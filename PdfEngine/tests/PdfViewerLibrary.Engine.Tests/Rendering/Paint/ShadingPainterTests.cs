using System.Collections.Generic;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using PdfViewerLibrary.Engine.Shading;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Rendering.Paint.PaintTestUtil;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Paint
{
    public class ShadingPainterTests
    {
        private static readonly CfxMatrix Id = CfxMatrix.Identity;

        private static List<ColorStop> Stops(string from, string to, bool extend, string bg = "transparent")
        {
            var l = new List<ColorStop>();
            l.Add(new ColorStop(0, extend ? from : bg));
            l.Add(new ColorStop(extend ? 0 : 1e-6, from));
            l.Add(new ColorStop(extend ? 1 : 1 - 1e-6, to));
            l.Add(new ColorStop(1, extend ? to : bg));
            return l;
        }

        private static RadialAxialShadingIR Axial(double x0, double y0, double x1, double y1, List<ColorStop> stops)
        {
            return new RadialAxialShadingIR { Type = "axial", ColorStops = stops, P0 = new[] { x0, y0 }, P1 = new[] { x1, y1 } };
        }

        private static RadialAxialShadingIR Radial(double x0, double y0, double r0, double x1, double y1, double r1,
            List<ColorStop> stops)
        {
            return new RadialAxialShadingIR
            {
                Type = "radial", ColorStops = stops, P0 = new[] { x0, y0 }, P1 = new[] { x1, y1 }, R0 = r0, R1 = r1
            };
        }

        private static DibBitmap Paint(ShadingIR ir, int w, int h, bool bg = false, double alpha = 1, bool aa = true,
            CfxMatrix? m = null, AggClipRgn clip = null, FxDibFormat format = FxDibFormat.Bgra)
        {
            DibBitmap t = Bitmap(w, h, format, White);
            new ShadingPainter().PaintShading(t, ir, m ?? Id, clip ?? PaintTestUtil.Clip(t), alpha, aa, bg);
            return t;
        }

        [Fact]
        public void AxialExtendedInterpolatesStops()
        {
            DibBitmap t = Paint(Axial(0, 0, 10, 0, Stops("#ff0000", "#0000ff", true)), 10, 2);
            // pixel centre 0.5 -> t 0.05: 255 * 0.95 = 242.25, 255 * 0.05 = 12.75.
            Assert.Equal(0xFFF2000Du, Px(t, 0, 0));
            Assert.Equal(0xFFF2000Du, Px(t, 0, 1));
            Assert.Equal(0xFF0D00F2u, Px(t, 9, 0));
            // t 0.45 and 0.55
            AssertPx(0xFF8C0073, Px(t, 4, 0), 1, "mid left");
        }

        [Fact]
        public void AxialExtendRepeatsEndColoursOutsideTheAxis()
        {
            DibBitmap t = Paint(Axial(4, 0, 6, 0, Stops("#ff0000", "#0000ff", true)), 10, 1);
            Assert.Equal(0xFFFF0000u, Px(t, 0, 0));
            Assert.Equal(0xFFFF0000u, Px(t, 3, 0));
            Assert.Equal(0xFF0000FFu, Px(t, 6, 0));
            Assert.Equal(0xFF0000FFu, Px(t, 9, 0));
            // pixel 4: t = 0.25, pixel 5: t = 0.75
            AssertPx(0xFFBF0040, Px(t, 4, 0), 1, "t .25");
            AssertPx(0xFF4000BF, Px(t, 5, 0), 1, "t .75");
        }

        [Fact]
        public void AxialWithoutExtendLeavesOutsidePixelsUntouched()
        {
            DibBitmap t = Paint(Axial(4, 0, 6, 0, Stops("#ff0000", "#0000ff", false)), 10, 1);
            for (int x = 0; x < 4; x++) Assert.Equal(White, Px(t, x, 0));
            for (int x = 6; x < 10; x++) Assert.Equal(White, Px(t, x, 0));
            AssertPx(0xFFBF0040, Px(t, 4, 0), 1, "t .25");
        }

        [Fact]
        public void AxialWithoutExtendPaintsTheBackgroundOutside()
        {
            DibBitmap t = Paint(Axial(4, 0, 6, 0, Stops("#ff0000", "#0000ff", false, "#00ff00")), 10, 1);
            Assert.Equal(0xFF00FF00u, Px(t, 1, 0));
            Assert.Equal(0xFF00FF00u, Px(t, 8, 0));
            AssertPx(0xFF4000BF, Px(t, 5, 0), 1, "inside");
        }

        [Fact]
        public void AxialUnderRotationFollowsTheTransformedAxis()
        {
            // Axis along y in user space, mapped to x in device space by a reflection about the diagonal.
            var rot = new CfxMatrix(0, 1, 1, 0, 0, 0);
            DibBitmap t = Paint(Axial(0, 0, 0, 10, Stops("#000000", "#ffffff", true)), 10, 10, m: rot);
            // device x -> user y
            AssertPx(0xFF0D0D0D, Px(t, 0, 3), 1, "x 0");
            AssertPx(0xFFF2F2F2, Px(t, 9, 3), 1, "x 9");
        }

        [Fact]
        public void DegenerateAxisPaintsNothing()
        {
            DibBitmap t = Paint(Axial(3, 3, 3, 3, Stops("#ff0000", "#0000ff", true)), 4, 4);
            Assert.Equal(White, Px(t, 1, 1));
        }

        [Fact]
        public void RadialFromPointExtendedAndNot()
        {
            // centre (5, 5), r 0 -> 5, black -> white.
            DibBitmap ext = Paint(Radial(5, 5, 0, 5, 5, 5, Stops("#000000", "#ffffff", true)), 10, 10);
            // pixel (5, 5): centre (5.5, 5.5), distance 0.7071 -> t 0.1414 -> 36.06
            AssertPx(0xFF242424, Px(ext, 5, 5), 1, "near centre");
            // corner pixel is outside the circle -> clamped to white (extend)
            Assert.Equal(0xFFFFFFFFu, Px(ext, 0, 0));
            DibBitmap no = Paint(Radial(5, 5, 0, 5, 5, 5, Stops("#000000", "#ffffff", false, "#ff0000")), 10, 10);
            Assert.Equal(0xFFFF0000u, Px(no, 0, 0));
            AssertPx(0xFF242424, Px(no, 5, 5), 1, "near centre");
        }

        [Fact]
        public void RadialWithInnerRadiusExtendsBothWays()
        {
            // concentric circles r 2 -> 4: t = (d - 2) / 2
            DibBitmap t = Paint(Radial(5, 5, 2, 5, 5, 4, Stops("#000000", "#ffffff", true)), 10, 10);
            // inside the inner circle (d 0.7071): t < 0 -> first colour
            Assert.Equal(0xFF000000u, Px(t, 5, 5));
            // pixel (8, 5): centre (8.5, 5.5), d 3.5355 -> t 0.7678 -> 195.8
            AssertPx(0xFFC4C4C4, Px(t, 8, 5), 1, "ring");
            Assert.Equal(0xFFFFFFFFu, Px(t, 0, 0));
        }

        [Fact]
        public void RadialFocalOutsideLeavesTheConeOutsideUntouched()
        {
            // circles (12.5, 0.5, r 1) -> (22.5, 0.5, r 3): the cone's apex is at x 7.5; the circles are not nested.
            var stops = Stops("#ff0000", "#0000ff", true);
            DibBitmap t = Paint(Radial(12.5, 0.5, 1, 22.5, 0.5, 3, stops), 40, 1);
            Assert.Equal(White, Px(t, 5, 0));           // behind the apex
            Assert.Equal(White, Px(t, 6, 0));
            Assert.Equal(0xFFFF0000u, Px(t, 7, 0));     // x 7.5 is the apex itself (radius 0 is allowed)
            Assert.Equal(0xFFFF0000u, Px(t, 8, 0));     // t -0.375: start colour (extend)
            Assert.Equal(0xFF0000FFu, Px(t, 25, 0));    // t 1: end colour
            Assert.Equal(0xFF0000FFu, Px(t, 30, 0));
        }

        [Fact]
        public void ConicRadialPaintsTheReversedGradientUnderTheNormalOne()
        {
            // Two circles side by side that do not contain each other (areConic).
            var ir = Radial(5, 5, 1, 11, 5, 1.5, Stops("#ff0000", "#0000ff", false));
            Assert.True(GradientRaster.AreConic(ir));
            DibBitmap t = Paint(ir, 20, 10);
            // Both circle centres are painted opaque; the far corner is outside the cone.
            Assert.Equal(0xFFu, Px(t, 5, 5) >> 24);
            Assert.NotEqual(White, Px(t, 5, 5));
            Assert.Equal(0xFFu, Px(t, 11, 5) >> 24);
            Assert.NotEqual(White, Px(t, 11, 5));
            // Without the reversed pre-pass the pixel inside the start circle gets t = 0.14: red dominates.
            Assert.True(((Px(t, 5, 5) >> 16) & 0xff) > (Px(t, 5, 5) & 0xff));
            Assert.Equal(White, Px(t, 18, 9));
        }

        [Fact]
        public void NestedRadialIsNotConic()
        {
            Assert.False(GradientRaster.AreConic(Radial(5, 5, 1, 5, 5, 4, Stops("#000000", "#ffffff", true))));
            Assert.False(GradientRaster.AreConic(Axial(0, 0, 1, 1, Stops("#000000", "#ffffff", true))));
        }

        [Fact]
        public void IdenticalCirclesPaintNothing()
        {
            DibBitmap t = Paint(Radial(5, 5, 2, 5, 5, 2, Stops("#ff0000", "#0000ff", true)), 10, 10);
            Assert.Equal(White, Px(t, 5, 5));
        }

        [Fact]
        public void BboxClipsTheShading()
        {
            RadialAxialShadingIR ir = Axial(0, 0, 10, 0, Stops("#ff0000", "#ff0000", true));
            ir.Bbox = new double[] { 2, 0, 5, 10 };
            DibBitmap t = Paint(ir, 10, 3, aa: false);
            Assert.Equal(White, Px(t, 1, 1));
            Assert.Equal(0xFFFF0000u, Px(t, 2, 1));
            Assert.Equal(0xFFFF0000u, Px(t, 4, 1));
            Assert.Equal(White, Px(t, 5, 1));
        }

        [Fact]
        public void BboxEdgeIsCoverageWeightedWhenAntiAliased()
        {
            RadialAxialShadingIR ir = Axial(0, 0, 10, 0, Stops("#000000", "#000000", true));
            ir.Bbox = new double[] { 2.5, 0, 6, 10 };
            DibBitmap aa = Paint(ir, 10, 1, aa: true);
            // pixel 2 is half covered: white * 0.5
            AssertPx(0xFF808080, Px(aa, 2, 0), 2, "half covered");
            Assert.Equal(0xFF000000u, Px(aa, 3, 0));
            DibBitmap hard = Paint(ir, 10, 1, aa: false);
            Assert.Equal(0xFF000000u, Px(hard, 2, 0));   // centre 2.5 is on the edge: inside
        }

        [Fact]
        public void AlphaAndClipAreApplied()
        {
            RadialAxialShadingIR ir = Axial(0, 0, 10, 0, Stops("#000000", "#000000", true));
            DibBitmap half = Paint(ir, 4, 1, alpha: 0.5);
            AssertPx(0xFF808080, Px(half, 1, 0), 2, "alpha 0.5");

            DibBitmap t = Bitmap(6, 4, FxDibFormat.Bgra, White);
            AggClipRgn clip = new AggClipRgn(6, 4);
            clip.IntersectRect(new FxRect(1, 1, 3, 3));
            new ShadingPainter().PaintShading(t, ir, Id, clip, 1, true);
            Assert.Equal(White, Px(t, 0, 1));
            Assert.Equal(0xFF000000u, Px(t, 1, 1));
            Assert.Equal(0xFF000000u, Px(t, 2, 2));
            Assert.Equal(White, Px(t, 3, 1));
            Assert.Equal(White, Px(t, 1, 3));
        }

        [Fact]
        public void ClipMaskWeightsCoverage()
        {
            RadialAxialShadingIR ir = Axial(0, 0, 10, 0, Stops("#000000", "#000000", true));
            DibBitmap t = Bitmap(4, 1, FxDibFormat.Bgra, White);
            AggClipRgn clip = new AggClipRgn(4, 1);
            DibBitmap mask = Bitmap(4, 1, FxDibFormat.Mask8bpp, 0);
            Set8(mask, 0, 0); Set8(mask, 1, 255); Set8(mask, 2, 128); Set8(mask, 3, 0);
            clip.IntersectMask(0, 0, mask);
            new ShadingPainter().PaintShading(t, ir, Id, clip, 1, true);
            Assert.Equal(White, Px(t, 0, 0));
            Assert.Equal(0xFF000000u, Px(t, 1, 0));
            AssertPx(0xFF7F7F7F, Px(t, 2, 0), 2, "half mask");
            Assert.Equal(White, Px(t, 3, 0));
        }

        private static void Set8(DibBitmap m, int x, byte v)
        {
            int o;
            m.GetScanline(0, out o)[o + x] = v;
        }

        [Fact]
        public void PaintsOntoRgbTargets()
        {
            RadialAxialShadingIR ir = Axial(0, 0, 10, 0, Stops("#ff0000", "#ff0000", true));
            DibBitmap t = Paint(ir, 4, 1, format: FxDibFormat.Bgr);
            Assert.Equal(0xFFFF0000u, Px(t, 1, 0));
            t = Paint(ir, 4, 1, format: FxDibFormat.Bgrx);
            Assert.Equal(0xFFFF0000u, Px(t, 1, 0));
        }

        [Fact]
        public void ScaleTransformMapsShadingSpaceToDevice()
        {
            // user space 0..2 mapped to 10 px: axial 0 -> 2 gives t = x / 10
            DibBitmap t = Paint(Axial(0, 0, 2, 0, Stops("#000000", "#ffffff", true)), 10, 1, m: new CfxMatrix(5, 0, 0, 5, 0, 0));
            AssertPx(0xFF0D0D0D, Px(t, 0, 0), 1, "t .05");
            AssertPx(0xFFF2F2F2, Px(t, 9, 0), 1, "t .95");
        }

        [Fact]
        public void DummyPaintsNothingAndTilingIsRejected()
        {
            DibBitmap t = Paint(new DummyShadingIR(), 3, 3);
            Assert.Equal(White, Px(t, 1, 1));
            Assert.Throws<System.ArgumentException>(() => Paint(new TilingPatternIR(), 3, 3));
            Assert.Throws<System.ArgumentNullException>(() => new ShadingPainter().PaintShading(t, null, Id, Clip(t), 1, true));
            // zero alpha and a singular matrix paint nothing
            Assert.Equal(White, Px(Paint(Axial(0, 0, 1, 0, Stops("#000000", "#000000", true)), 2, 2, alpha: 0), 0, 0));
            Assert.Equal(White, Px(Paint(Axial(0, 0, 1, 0, Stops("#000000", "#000000", true)), 2, 2, m: new CfxMatrix(0, 0, 0, 0, 0, 0)), 0, 0));
        }

        // ---- meshes

        private static MeshShadingIR Mesh(float[] pos, byte[] col, double[] bounds, byte[] bg = null)
        {
            return new MeshShadingIR
            {
                ShadingType = ShadingType.FreeFormMesh, PosData = pos, ColData = col, VertexCount = pos.Length / 2,
                Bounds = bounds, Bbox = null, Background = bg
            };
        }

        [Fact]
        public void DrawTriangleInterpolatesColoursLikePdfJs()
        {
            // (0,0) red, (10,0) green, (0,10) blue on an 11 x 11 raster.
            float[] coords = { 0, 0, 10, 0, 0, 10 };
            byte[] colors = { 255, 0, 0, 0, 0, 255, 0, 0, 0, 0, 255, 0 };
            var px = new byte[11 * 11 * 4];
            MeshCanvas.DrawTriangle(px, 11, 11, coords, colors, 0, 0, 1, 1, 0, 1, 2, 0, 1, 2);
            // row 0: x 0 red, x 5 (127, 127, 0), x 10 green
            Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(px, 11, 0, 0));
            Assert.Equal(new byte[] { 127, 127, 0, 255 }, Pixel(px, 11, 5, 0));
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, Pixel(px, 11, 10, 0));
            // row 5: x 0 (127, 0, 127), x 5 (0, 127, 127), nothing right of the hypotenuse
            Assert.Equal(new byte[] { 127, 0, 127, 255 }, Pixel(px, 11, 0, 5));
            Assert.Equal(new byte[] { 0, 127, 127, 255 }, Pixel(px, 11, 5, 5));
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, Pixel(px, 11, 8, 5));
            // row 10: the blue vertex
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(px, 11, 0, 10));
        }

        [Fact]
        public void DrawTriangleSkipsDegenerateTriangles()
        {
            float[] coords = { 0, 3, 5, 3, 9, 3 };
            byte[] colors = { 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0 };
            var px = new byte[11 * 11 * 4];
            MeshCanvas.DrawTriangle(px, 11, 11, coords, colors, 0, 0, 1, 1, 0, 1, 2, 0, 1, 2);
            Assert.All(px, b => Assert.Equal(0, b));
        }

        private static byte[] Pixel(byte[] data, int w, int x, int y)
        {
            int o = (y * w + x) * 4;
            return new[] { data[o], data[o + 1], data[o + 2], data[o + 3] };
        }

        [Fact]
        public void MeshOfOneColourPaintsThatColourInside()
        {
            float[] pos = { 0, 0, 8, 0, 0, 8, 8, 0, 8, 8, 0, 8 };
            byte[] c = { 10, 20, 30, 0, 10, 20, 30, 0, 10, 20, 30, 0, 10, 20, 30, 0, 10, 20, 30, 0, 10, 20, 30, 0 };
            DibBitmap t = Paint(Mesh(pos, c, new double[] { 0, 0, 8, 8 }), 12, 12);
            Assert.Equal(0xFF0A141Eu, Px(t, 4, 4));
            Assert.Equal(0xFF0A141Eu, Px(t, 3, 5));
            Assert.Equal(White, Px(t, 10, 10));
        }

        [Fact]
        public void MeshBackgroundOnlyPaintsForPatternFills()
        {
            MeshShadingIR ir = Mesh(new float[0], new byte[0], new double[] { 0, 0, 8, 8 }, new byte[] { 1, 2, 3 });
            Assert.Equal(0xFF010203u, Px(Paint(ir, 12, 12, bg: true), 4, 4));
            Assert.Equal(White, Px(Paint(ir, 12, 12, bg: false), 4, 4));
            Assert.Equal(White, Px(Paint(ir, 12, 12, bg: true), 10, 10));
        }

        [Fact]
        public void LatticeMeshCornersAreTheVertexColours()
        {
            // 2 x 2 lattice over (0,0)-(10,10): red, green / blue, white.
            float[] coords = { 0, 0, 10, 0, 0, 10, 10, 10 };
            byte[] colors = { 255, 0, 0, 0, 0, 255, 0, 0, 0, 0, 255, 0, 255, 255, 255, 0 };
            var indices = new[] { 0, 1, 2, 3 };
            var figures = new List<MeshFigure>
            {
                new MeshFigure { Type = MeshFigureType.Lattice, Coords = indices, Colors = indices, VerticesPerRow = 2 }
            };
            MeshShadingIR ir = MeshShading.BuildMeshVertexData(coords, colors, figures);
            ir.Bounds = new double[] { 0, 0, 10, 10 };
            MeshCanvas c = MeshCanvas.Create(ir.PosData, ir.ColData, ir.VertexCount, ir.Bounds, 1, 1, null);
            int b = MeshCanvas.BorderSize, w = c.PaddedWidth, h = c.PaddedHeight;
            AssertCorner(c, b, b, 255, 0, 0);
            AssertCorner(c, w - b - 1, b, 0, 255, 0);
            AssertCorner(c, b, h - b - 1, 0, 0, 255);
            AssertCorner(c, w - b - 1, h - b - 1, 255, 255, 255);
            // the border stays transparent
            Assert.Equal(0, c.Data[3]);

            DibBitmap t = Paint(ir, 12, 12);
            Assert.True(Px(t, 1, 1) >> 16 << 24 >> 24 > 200);                 // reddish top left
            Assert.True(((Px(t, 8, 1) >> 8) & 0xff) > 200);                   // greenish top right
            Assert.True((Px(t, 1, 8) & 0xff) > 200 && ((Px(t, 1, 8) >> 16) & 0xff) < 80);   // blueish bottom left
        }

        private static void AssertCorner(MeshCanvas c, int x, int y, int r, int g, int b)
        {
            int o = (y * c.PaddedWidth + x) * 4;
            Assert.InRange(c.Data[o], r == 255 ? 180 : 0, r == 255 ? 255 : 70);
            Assert.InRange(c.Data[o + 1], g == 255 ? 180 : 0, g == 255 ? 255 : 70);
            Assert.InRange(c.Data[o + 2], b == 255 ? 180 : 0, b == 255 ? 255 : 70);
            Assert.Equal(255, c.Data[o + 3]);
        }

        [Fact]
        public void MeshBboxClips()
        {
            float[] pos = { 0, 0, 8, 0, 0, 8, 8, 0, 8, 8, 0, 8 };
            var c = new byte[24];
            for (int i = 0; i < 24; i += 4) { c[i] = 200; }
            MeshShadingIR ir = Mesh(pos, c, new double[] { 0, 0, 8, 8 });
            ir.Bbox = new double[] { 0, 0, 4, 8 };
            DibBitmap t = Paint(ir, 10, 10, aa: false);
            Assert.Equal(0xFFC80000u, Px(t, 2, 4));
            Assert.Equal(White, Px(t, 6, 4));
        }
    }
}
