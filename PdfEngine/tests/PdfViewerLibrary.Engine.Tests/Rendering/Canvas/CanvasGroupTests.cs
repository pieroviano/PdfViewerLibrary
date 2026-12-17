// Tests of groups, blend modes, soft masks, tiling patterns and shadings in the page renderer. The shading painter and
// soft mask compositor are replaced by test doubles (the real ones are separate ports).
using System.Collections.Generic;
using NSubstitute;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Shading;
using Xunit;
using GroupOptions = PdfViewerLibrary.Engine.Rendering.Canvas.GroupOptions;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class CanvasGroupTests
    {
        private sealed class RecordingShadingPainter : IShadingPainter
        {
            public readonly List<CfxMatrix> Matrices = new List<CfxMatrix>();
            public readonly List<FxRect> ClipBoxes = new List<FxRect>();
            public readonly List<double> Alphas = new List<double>();
            public readonly List<ShadingIR> Shadings = new List<ShadingIR>();
            public uint Color = 0xFF00FF00;

            public void PaintShading(DibBitmap target, ShadingIR shading, CfxMatrix userToDevice, AggClipRgn clip, double alpha, bool antiAlias)
            {
                Matrices.Add(userToDevice);
                ClipBoxes.Add(clip.Box);
                Alphas.Add(alpha);
                Shadings.Add(shading);
                // Paints the colour over the clip box, honouring the clip mask.
                for (int y = clip.Box.Top; y < clip.Box.Bottom; y++)
                {
                    for (int x = clip.Box.Left; x < clip.Box.Right; x++)
                    {
                        if (clip.Mask != null && Px.Get(clip.Mask, x - clip.Box.Left, y - clip.Box.Top) == 0) continue;
                        Px.Set(target, x, y, Color);
                    }
                }
            }
        }

        private static GroupOptions Isolated()
        {
            return new GroupOptions { Isolated = true, NeedsIsolation = true };
        }

        // ---- Blend modes and groups ----

        [Fact]
        public void MultiplyBlendModeBlendsWithTheBackdrop()
        {
            var list = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 10, 10, 40, 40)
                .GState(OpBuilder.G("BM", "multiply")).Fill("#00ff00").Rect(Ops.Fill, 30, 30, 40, 40);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 20, 20));
            // Red x green is black where they overlap; green over white (multiply with white) stays green.
            Assert.Equal(K.Black, K.Cell(bmp, 40, 40));
            Assert.Equal(K.Green, K.Cell(bmp, 60, 60));
            Assert.Equal(20 * 20, K.Histogram(bmp)[K.Black]);
        }

        [Fact]
        public void BlendModeOfOneElementDoesNotLeakToTheOthers()
        {
            var list = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 10, 10, 40, 40)
                .Save().GState(OpBuilder.G("BM", "multiply")).Fill("#00ff00").Rect(Ops.Fill, 30, 30, 40, 40).Restore()
                .Fill("#0000ff").Rect(Ops.Fill, 20, 20, 20, 20);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Blue, K.Cell(bmp, 35, 35));
        }

        [Fact]
        public void GroupIsCompositedWithTheAlphaOfTheParentState()
        {
            // Inside the group two opaque rectangles overlap; the group as a whole is drawn at 50 percent, so the overlap
            // shows only the top rectangle (blue) at 50 percent, not a blend of both.
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5))
                .Op(Ops.BeginGroup, Isolated())
                .Fill("#ff0000").Rect(Ops.Fill, 10, 10, 40, 40)
                .Fill("#0000ff").Rect(Ops.Fill, 30, 30, 40, 40)
                .Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(K.Cell(bmp, 40, 40), 0xFF8080FF, 3), K.Cell(bmp, 40, 40).ToString("X"));
            Assert.True(K.Near(K.Cell(bmp, 15, 15), 0xFFFF8080, 3), K.Cell(bmp, 15, 15).ToString("X"));
            Assert.True(K.Near(K.Cell(bmp, 65, 65), 0xFF8080FF, 3));
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
        }

        [Fact]
        public void GroupBBoxClipsItsContent()
        {
            var group = new GroupOptions { Isolated = true, NeedsIsolation = true, BBox = new double[] { 20, 20, 40, 40 } };
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5)).Op(Ops.BeginGroup, group).Fill("#000000").Rect(Ops.Fill, 0, 0, 100, 100)
                .Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(K.Cell(bmp, 30, 30), 0xFF808080, 3));
            Assert.Equal(K.White, K.Cell(bmp, 10, 10));
            Assert.Equal(K.White, K.Cell(bmp, 40, 40));
        }

        [Fact]
        public void SimpleGroupPaintsDirectlyAndRestoresTheClip()
        {
            var group = new GroupOptions { BBox = new double[] { 10, 10, 30, 30 } };
            var list = new OpBuilder().Op(Ops.BeginGroup, group).Fill("#ff0000").Rect(Ops.Fill, 0, 0, 100, 100).Op(Ops.EndGroup)
                .Fill("#0000ff").Rect(Ops.Fill, 50, 50, 10, 10);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(400, K.Histogram(bmp)[K.Red]);
            Assert.Equal(K.Blue, K.Cell(bmp, 55, 55));
        }

        [Fact]
        public void GrayGroupIsConvertedToGrey()
        {
            var group = new GroupOptions { Isolated = true, NeedsIsolation = true, IsGray = true };
            var list = new OpBuilder().Op(Ops.BeginGroup, group).Fill("#ff0000").Rect(Ops.Fill, 10, 10, 20, 20).Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            // 0.2126 * 255 = 54.
            Assert.True(K.Near(K.Cell(bmp, 15, 15), 0xFF363636, 1), K.Cell(bmp, 15, 15).ToString("X"));
        }

        [Fact]
        public void GroupBlendModeIsAppliedToTheWholeGroup()
        {
            var list = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 50, 100)
                .GState(OpBuilder.G("BM", "multiply")).Op(Ops.BeginGroup, Isolated()).Fill("#00ffff").Rect(Ops.Fill, 25, 0, 50, 100).Op(Ops.EndGroup);
            DibBitmap bmp = K.Render(list);
            // Red x cyan = black; cyan x white = cyan.
            Assert.Equal(K.Black, K.Cell(bmp, 30, 50));
            Assert.Equal(0xFF00FFFF, K.Cell(bmp, 60, 50));
            Assert.Equal(K.Red, K.Cell(bmp, 10, 50));
        }

        [Fact]
        public void UnbalancedGroupIsClosedAtTheEnd()
        {
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5)).Op(Ops.BeginGroup, Isolated()).Fill("#000000").Rect(Ops.Fill, 10, 10, 20, 20);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(K.Cell(bmp, 15, 15), 0xFF808080, 3));
        }

        // ---- Soft masks ----

        private static OpBuilder SoftMasked(SoftMaskGroupInfo info, string maskFill, bool useMask = true)
        {
            var group = new GroupOptions { Isolated = true, NeedsIsolation = true, HasSoftMask = true, Smask = info };
            var b = new OpBuilder().Save().Op(Ops.BeginGroup, group).Fill(maskFill).Rect(Ops.Fill, 20, 20, 40, 40).Op(Ops.EndGroup);
            b.GState(OpBuilder.G("SMask", useMask));
            b.Fill("#ff0000").Rect(Ops.Fill, 0, 0, 100, 100);
            return b;
        }

        [Fact]
        public void LuminositySoftMaskLimitsPaintingToTheBrightArea()
        {
            DibBitmap bmp = K.Render(SoftMasked(new SoftMaskGroupInfo { Subtype = "Luminosity" }, "#ffffff"));
            Assert.Equal(K.Red, K.Cell(bmp, 30, 30));
            Assert.Equal(K.White, K.Cell(bmp, 10, 10));
            Assert.Equal(K.White, K.Cell(bmp, 70, 70));
            Assert.Equal(1600, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void LuminosityOfAGreyMaskScalesThePainting()
        {
            DibBitmap bmp = K.Render(SoftMasked(new SoftMaskGroupInfo { Subtype = "Luminosity" }, "#808080"));
            // 50 percent grey: the red is half transparent over white.
            Assert.True(K.Near(K.Cell(bmp, 30, 30), 0xFFFF7F7F, 4), K.Cell(bmp, 30, 30).ToString("X"));
        }

        [Fact]
        public void AlphaSoftMaskUsesTheGroupAlphaNotItsColour()
        {
            DibBitmap bmp = K.Render(SoftMasked(new SoftMaskGroupInfo { Subtype = "Alpha" }, "#000000"));
            Assert.Equal(K.Red, K.Cell(bmp, 30, 30));
            Assert.Equal(K.White, K.Cell(bmp, 10, 10));
        }

        [Fact]
        public void LuminosityBackdropColourAppliesOutsideTheMaskContent()
        {
            // A white backdrop makes the empty part of the mask group fully opaque for painting.
            var info = new SoftMaskGroupInfo { Subtype = "Luminosity", Backdrop = new byte[] { 255, 255, 255 } };
            DibBitmap bmp = K.Render(SoftMasked(info, "#000000"));
            Assert.Equal(K.White, K.Cell(bmp, 30, 30));
            Assert.Equal(K.Red, K.Cell(bmp, 10, 10));
        }

        [Fact]
        public void TransferMapIsAppliedToTheMask()
        {
            byte[] invert = new byte[256];
            for (int i = 0; i < 256; i++) invert[i] = (byte)(255 - i);
            DibBitmap bmp = K.Render(SoftMasked(new SoftMaskGroupInfo { Subtype = "Luminosity", TransferMap = invert }, "#ffffff"));
            Assert.Equal(K.White, K.Cell(bmp, 30, 30));
            Assert.Equal(K.Red, K.Cell(bmp, 10, 10));
        }

        [Fact]
        public void SoftMaskNoneDisablesTheMaskAgain()
        {
            var group = new GroupOptions { Isolated = true, NeedsIsolation = true, HasSoftMask = true, Smask = new SoftMaskGroupInfo { Subtype = "Luminosity" } };
            var list = new OpBuilder().Save().Op(Ops.BeginGroup, group).Fill("#ffffff").Rect(Ops.Fill, 20, 20, 40, 40).Op(Ops.EndGroup)
                .GState(OpBuilder.G("SMask", true)).Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10)
                .GState(OpBuilder.G("SMask", false)).Fill("#0000ff").Rect(Ops.Fill, 80, 80, 10, 10);
            DibBitmap bmp = K.Render(list);
            // The first rectangle is outside the mask: nothing; the second is painted normally.
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
            Assert.Equal(K.Blue, K.Cell(bmp, 85, 85));
        }

        [Fact]
        public void SoftMaskAppliesToImagesAndText()
        {
            var img = new PdfViewerLibrary.Engine.Images.ImageData { Width = 1, Height = 1, Kind = PdfViewerLibrary.Engine.Images.ImageKind.Rgb24Bpp, Data = new byte[] { 0, 0, 255 } };
            var list = SoftMasked(new SoftMaskGroupInfo { Subtype = "Luminosity" }, "#ffffff");
            list.Save().Cm(100, 0, 0, 100, 0, 0).Op(Ops.PaintInlineImageXObject, img).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Blue, K.Cell(bmp, 30, 30));
            Assert.Equal(K.White, K.Cell(bmp, 10, 10));
        }

        [Fact]
        public void InjectedCompositorReceivesTheGroupAndTheMask()
        {
            var compositor = Substitute.For<ISoftMaskCompositor>();
            DibBitmap builtMask = new DibBitmap();
            builtMask.Create(100, 100, FxDibFormat.Mask8bpp);
            compositor.BuildMask(Arg.Any<DibBitmap>(), Arg.Any<bool>(), Arg.Any<uint>(), Arg.Any<byte[]>()).Returns(builtMask);
            var info = new SoftMaskGroupInfo { Subtype = "Luminosity", Backdrop = new double[] { 255, 0, 0 }, TransferMap = new byte[256] };
            var list = SoftMasked(info, "#ffffff");
            K.Render(list, 100, 100, null, new CanvasRenderServices { SoftMaskCompositor = compositor, ThrowOnError = true });
            compositor.Received(1).BuildMask(Arg.Is<DibBitmap>(g => g.Width == 100 && g.Height == 100), true, 0xFFFF0000u, info.TransferMap);
            // The red rectangle is one element composited with the mask, normal blending and no extra alpha.
            compositor.Received(1).CompositeGroup(Arg.Any<DibBitmap>(), Arg.Any<DibBitmap>(), 0, 0, builtMask, BlendMode.Normal, 1.0,
                Arg.Any<AggClipRgn>());
        }

        [Fact]
        public void InjectedCompositorReceivesTheBlendModeOfAGroup()
        {
            var compositor = Substitute.For<ISoftMaskCompositor>();
            var list = new OpBuilder().GState(OpBuilder.G("BM", "screen"), OpBuilder.G("ca", 0.25)).Op(Ops.BeginGroup, Isolated())
                .Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10).Op(Ops.EndGroup);
            K.Render(list, 100, 100, null, new CanvasRenderServices { SoftMaskCompositor = compositor, ThrowOnError = true });
            compositor.Received(1).CompositeGroup(Arg.Any<DibBitmap>(), Arg.Any<DibBitmap>(), 0, 0, Arg.Is<DibBitmap>(x => x == null), BlendMode.Screen, 0.25,
                Arg.Any<AggClipRgn>());
        }

        // ---- Tiling patterns ----

        private static TilingPatternIR Tile(int paintType, object color = null)
        {
            // A 5 x 5 square in a 10 x 10 cell, coloured red (paint type 1) or in the given colour (type 2).
            var ops = new OpBuilder();
            if (paintType == 1) ops.Fill("#ff0000");
            ops.Rect(Ops.Fill, 0, 0, 5, 5);
            return new TilingPatternIR
            {
                Color = color,
                OperatorList = ops.List,
                Matrix = new double[] { 1, 0, 0, 1, 0, 0 },
                Bbox = new double[] { 0, 0, 10, 10 },
                XStep = 10,
                YStep = 10,
                PaintType = paintType,
                TilingType = 1,
                NeedsIsolation = false,
            };
        }

        [Fact]
        public void TilingPatternRepeatsOverTheFilledPath()
        {
            var list = new OpBuilder().Op(Ops.SetFillColorN, Tile(1)).Rect(Ops.Fill, 5, 5, 50, 50);
            DibBitmap bmp = K.Render(list);
            // Tiles at multiples of 10; the first fully visible square is at (10,10)..(15,15).
            Assert.Equal(K.Red, K.Cell(bmp, 10, 10));
            Assert.Equal(K.Red, K.Cell(bmp, 14, 14));
            Assert.Equal(K.White, K.Cell(bmp, 15, 10));
            Assert.Equal(K.White, K.Cell(bmp, 10, 15));
            Assert.Equal(K.Red, K.Cell(bmp, 20, 10));
            Assert.Equal(K.Red, K.Cell(bmp, 50, 50));
            // Clipped to the path 5..55: the square at 0..4 is outside, the squares at 10, 20, ..., 50 are inside.
            Assert.Equal(K.White, K.Cell(bmp, 4, 4));
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
            Assert.Equal(K.White, K.Cell(bmp, 60, 60));
            Assert.Equal(25 * 25, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void SmallStepTilingPatternOverAPageStillPaintsTheFarCorners()
        {
            // 3 x 3 cells over 300 x 300 pt: 10000 tiles.
            var ops = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 2, 2);
            var t = new TilingPatternIR
            {
                OperatorList = ops.List,
                Matrix = new double[] { 1, 0, 0, 1, 0, 0 },
                Bbox = new double[] { 0, 0, 3, 3 },
                XStep = 3,
                YStep = 3,
                PaintType = 1,
                TilingType = 1,
            };
            var list = new OpBuilder().Op(Ops.SetFillColorN, t).Rect(Ops.Fill, 0, 0, 300, 300);
            DibBitmap bmp = K.Render(list, 300, 300);
            Assert.Equal(K.Red, K.Cell(bmp, 0, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 297, 297));
            Assert.Equal(K.Red, K.Cell(bmp, 297, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 0, 297));
            Assert.Equal(K.White, K.Cell(bmp, 2, 2));
            Assert.Equal(K.White, K.Cell(bmp, 299, 299));
        }

        [Fact]
        public void TinyStepTilingCostDoesNotDependOnTheTileCount()
        {
            // 0.05 pt steps over 300 x 300 pt would be 36 million tiles.
            var ops = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 0.05f, 0.05f);
            var t = new TilingPatternIR
            {
                OperatorList = ops.List,
                Matrix = new double[] { 1, 0, 0, 1, 0, 0 },
                Bbox = new double[] { 0, 0, 0.05, 0.05 },
                XStep = 0.05,
                YStep = 0.05,
                PaintType = 1,
                TilingType = 1,
            };
            var list = new OpBuilder().Op(Ops.SetFillColorN, t).Rect(Ops.Fill, 0, 0, 300, 300);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            DibBitmap bmp = K.Render(list, 300, 300);
            sw.Stop();
            Assert.True(sw.Elapsed.TotalSeconds < 2, "took " + sw.Elapsed);
            Assert.Equal(K.Red, K.Cell(bmp, 0, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 299, 299));
            Assert.Equal(K.Red, K.Cell(bmp, 299, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 0, 299));
        }

        [Fact]
        public void SolidTilesAtFractionalDeviceStepsLeaveNoSeams()
        {
            var ops = new OpBuilder().Fill("#ff0000").Rect(Ops.Fill, 0, 0, 2.5f, 2.5f);
            var t = new TilingPatternIR
            {
                OperatorList = ops.List,
                Matrix = new double[] { 1, 0, 0, 1, 0, 0 },
                Bbox = new double[] { 0, 0, 2.5, 2.5 },
                XStep = 2.5,
                YStep = 2.5,
                PaintType = 1,
                TilingType = 1,
            };
            var list = new OpBuilder().Op(Ops.SetFillColorN, t).Rect(Ops.Fill, 0, 0, 30, 30);
            DibBitmap bmp = K.Render(list, 30, 30);
            Assert.Equal(30 * 30, K.Histogram(bmp)[K.Red]);
        }

        private sealed class CountingCompositor : ISoftMaskCompositor
        {
            private readonly BasicSoftMaskCompositor _inner = new BasicSoftMaskCompositor();
            public readonly List<DibBitmap> Groups = new List<DibBitmap>();

            public DibBitmap BuildMask(DibBitmap maskGroup, bool luminosity, uint backdropArgb, byte[] transfer)
            {
                Groups.Add(maskGroup);
                return _inner.BuildMask(maskGroup, luminosity, backdropArgb, transfer);
            }

            public void CompositeGroup(DibBitmap target, DibBitmap group, int left, int top, DibBitmap softMask, BlendMode blendMode,
                double alpha, AggClipRgn clip)
            {
                _inner.CompositeGroup(target, group, left, top, softMask, blendMode, alpha, clip);
            }
        }

        [Fact]
        public void SoftMaskGroupLayersAreReusedAcrossMasks()
        {
            var group = new GroupOptions { Isolated = true, NeedsIsolation = true, HasSoftMask = true, Smask = new SoftMaskGroupInfo { Subtype = "Luminosity" } };
            var b = new OpBuilder();
            for (int i = 0; i < 10; i++)
            {
                b.Save().Op(Ops.BeginGroup, group).Fill("#ffffff").Rect(Ops.Fill, 20, 20, 40, 40).Op(Ops.EndGroup)
                    .GState(OpBuilder.G("SMask", true)).Fill("#ff0000").Rect(Ops.Fill, 0, 0, 10, 10).Restore();
            }
            var comp = new CountingCompositor();
            K.Render(b, 100, 100, null, new CanvasRenderServices { ThrowOnError = true, SoftMaskCompositor = comp });
            Assert.Equal(10, comp.Groups.Count);
            Assert.True(new HashSet<DibBitmap>(comp.Groups).Count <= 2, "layers are returned to the pool after the mask is built");
        }

        [Fact]
        public void TilingPatternMatrixScalesTheTiles()
        {
            TilingPatternIR t = Tile(1);
            t.Matrix = new double[] { 2, 0, 0, 2, 0, 0 };
            var list = new OpBuilder().Op(Ops.SetFillColorN, t).Rect(Ops.Fill, 0, 0, 100, 100);
            DibBitmap bmp = K.Render(list);
            // Cell 20 x 20 with a 10 x 10 square.
            Assert.Equal(K.Red, K.Cell(bmp, 0, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 9, 9));
            Assert.Equal(K.White, K.Cell(bmp, 10, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 20, 0));
            Assert.Equal(25 * 100, K.Histogram(bmp)[K.Red]);
        }

        [Fact]
        public void PatternMatrixIsRelativeToTheBaseTransformNotTheCtm()
        {
            TilingPatternIR t = Tile(1);
            // The CTM scale does not move or scale the tiles (PDF 8.7.2: the pattern space is the page's default space).
            var list = new OpBuilder().Op(Ops.SetFillColorN, t).Cm(1, 0, 0, 1, 3, 0).Rect(Ops.Fill, 0, 0, 50, 50);
            DibBitmap bmp = K.Render(list);
            // The path starts at x = 3 (the CTM translation) but the tiles stay on the page grid.
            Assert.Equal(K.Red, K.Cell(bmp, 4, 4));
            Assert.Equal(K.Red, K.Cell(bmp, 3, 3));
            Assert.Equal(K.White, K.Cell(bmp, 2, 2));
            Assert.Equal(K.White, K.Cell(bmp, 5, 0));
            Assert.Equal(K.Red, K.Cell(bmp, 10, 0));
        }

        [Fact]
        public void UncolouredTilingPatternUsesTheGivenColour()
        {
            TilingPatternIR t = Tile(2, "#00ff00");
            var list = new OpBuilder().Op(Ops.SetFillColorN, t).Rect(Ops.Fill, 0, 0, 20, 20);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(4 * 25, K.Histogram(bmp)[K.Green]);
        }

        [Fact]
        public void TilingPatternAcceptsTheIrArrayForm()
        {
            TilingPatternIR t = Tile(1);
            object[] args =
            {
                "TilingPattern", null, t.OperatorList, new double[] { 1, 0, 0, 1, 0, 0 }, new double[] { 0, 0, 10, 10 }, 10.0, 10.0, 1.0, 1.0, false,
            };
            var list = new OpBuilder().Op(Ops.SetFillColorN, args).Rect(Ops.Fill, 0, 0, 20, 20);
            Assert.Equal(100, K.Histogram(K.Render(list))[K.Red]);
        }

        [Fact]
        public void TilingPatternStrokePaintsThroughTheStrokeOutline()
        {
            var list = new OpBuilder().Op(Ops.SetStrokeColorN, Tile(1)).Width(10).Line(Ops.Stroke, 0, 50, 100, 50);
            DibBitmap bmp = K.Render(list);
            // The stroke covers y 45..55; the tile squares are at y 40..45, 50..55 within it.
            Assert.Equal(K.Red, K.Cell(bmp, 0, 50));
            Assert.Equal(K.White, K.Cell(bmp, 0, 40));
            Assert.Equal(K.White, K.Cell(bmp, 7, 50));
            Assert.Equal(K.White, K.Cell(bmp, 0, 56));
        }

        [Fact]
        public void TilingWithFillAlpha()
        {
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5)).Op(Ops.SetFillColorN, Tile(1)).Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(K.Cell(bmp, 2, 2), 0xFFFF8080, 3), K.Cell(bmp, 2, 2).ToString("X"));
            Assert.Equal(K.White, K.Cell(bmp, 7, 7));
        }

        // ---- Shading ----

        private static DictionaryObjectStore ShadingStore(out RadialAxialShadingIR ir)
        {
            ir = new RadialAxialShadingIR { Type = "axial", P0 = new double[] { 0, 0 }, P1 = new double[] { 1, 0 }, ColorStops = new List<ColorStop>() };
            var store = new DictionaryObjectStore();
            store.Set("shading_1", ir);
            return store;
        }

        [Fact]
        public void ShadingFillPaintsThroughTheCurrentClipWithTheCtm()
        {
            RadialAxialShadingIR ir;
            var store = ShadingStore(out ir);
            var painter = new RecordingShadingPainter();
            var list = new OpBuilder().Op(Ops.Clip).Rect(Ops.EndPath, 20, 20, 30, 30).Cm(2, 0, 0, 2, 5, 5).Op(Ops.ShadingFill, "shading_1");
            DibBitmap bmp = K.Render(list, 100, 100, null,
                new CanvasRenderServices { Objects = store, ShadingPainter = painter, ThrowOnError = true });
            Assert.Single(painter.Matrices);
            Assert.Same(ir, painter.Shadings[0]);
            // User space to device: scale 2, translate (5, 5), flipped y (page height 100).
            CfxMatrix m = painter.Matrices[0];
            Assert.Equal(2f, m.A, 4);
            Assert.Equal(-2f, m.D, 4);
            Assert.Equal(5f, m.E, 4);
            Assert.Equal(95f, m.F, 4);
            Assert.Equal(new FxRect(20, 50, 50, 80), painter.ClipBoxes[0]);
            Assert.Equal(1.0, painter.Alphas[0], 6);
            Assert.Equal(K.Green, K.Cell(bmp, 20, 20));
            Assert.Equal(K.Green, K.Cell(bmp, 49, 49));
            Assert.Equal(K.White, K.Cell(bmp, 50, 50));
            Assert.Equal(900, K.Histogram(bmp)[K.Green]);
        }

        [Fact]
        public void ShadingPatternFillUsesTheBaseTransformTimesThePatternMatrixAndTheFillAlpha()
        {
            RadialAxialShadingIR ir;
            var store = ShadingStore(out ir);
            var painter = new RecordingShadingPainter();
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5))
                .Op(Ops.SetFillColorN, "Shading", "shading_1", new object[] { 1.0, 0.0, 0.0, 1.0, 10.0, 20.0 })
                .Cm(3, 0, 0, 3, 0, 0).Rect(Ops.Fill, 5, 5, 10, 10);
            DibBitmap bmp = K.Render(list, 100, 100, null,
                new CanvasRenderServices { Objects = store, ShadingPainter = painter, ThrowOnError = true });
            Assert.Single(painter.Matrices);
            CfxMatrix m = painter.Matrices[0];
            // Base (page) transform: [1 0 0 -1 0 100]; the pattern matrix translates by (10, 20) before it.
            Assert.Equal(1f, m.A, 4);
            Assert.Equal(-1f, m.D, 4);
            Assert.Equal(10f, m.E, 4);
            Assert.Equal(80f, m.F, 4);
            Assert.Equal(0.5, painter.Alphas[0], 6);
            // Clipped to the (scaled) path 15..45.
            Assert.Equal(new FxRect(15, 55, 45, 85), painter.ClipBoxes[0]);
            Assert.Equal(900, K.Histogram(bmp)[K.Green]);
        }

        [Fact]
        public void ShadingStrokePatternIsClippedToTheStroke()
        {
            RadialAxialShadingIR ir;
            var store = ShadingStore(out ir);
            var painter = new RecordingShadingPainter();
            var list = new OpBuilder().Op(Ops.SetStrokeColorN, "Shading", "shading_1", null).Width(10).Line(Ops.Stroke, 10, 50, 90, 50);
            DibBitmap bmp = K.Render(list, 100, 100, null,
                new CanvasRenderServices { Objects = store, ShadingPainter = painter, ThrowOnError = true });
            Assert.Equal(K.Green, K.Cell(bmp, 50, 50));
            Assert.Equal(K.White, K.Cell(bmp, 50, 56));
            // The test painter ignores coverage, so the one-pixel rasteriser fringe of the clip mask is painted too.
            int green = K.Histogram(bmp)[K.Green];
            Assert.InRange(green, 800, 900);
            Assert.Equal(K.White, K.Cell(bmp, 50, 57));
            Assert.Equal(K.White, K.Cell(bmp, 50, 43));
        }

        [Fact]
        public void DummyShadingPaintsNothing()
        {
            var store = new DictionaryObjectStore();
            store.Set("d", new DummyShadingIR());
            var painter = Substitute.For<IShadingPainter>();
            var list = new OpBuilder().Op(Ops.ShadingFill, "d").Op(Ops.SetFillColorN, "Shading", "d", null).Rect(Ops.Fill, 0, 0, 10, 10);
            DibBitmap bmp = K.Render(list, 100, 100, null, new CanvasRenderServices { Objects = store, ShadingPainter = painter, ThrowOnError = true });
            painter.DidNotReceiveWithAnyArgs().PaintShading(null, null, default(CfxMatrix), null, 0, false);
            Assert.Equal(10000, K.Histogram(bmp)[K.White]);
        }

        [Fact]
        public void ShadingWithoutAPainterIsSkipped()
        {
            RadialAxialShadingIR ir;
            var store = ShadingStore(out ir);
            var list = new OpBuilder().Op(Ops.ShadingFill, "shading_1");
            DibBitmap bmp = K.Render(list, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            Assert.Equal(10000, K.Histogram(bmp)[K.White]);
        }

        [Fact]
        public void ShadingInsideHiddenContentIsNotPainted()
        {
            RadialAxialShadingIR ir;
            var store = ShadingStore(out ir);
            var painter = new RecordingShadingPainter();
            var oc = Substitute.For<IOptionalContentVisibility>();
            oc.IsVisible(Arg.Any<object>()).Returns(false);
            var list = new OpBuilder().Op(Ops.BeginMarkedContentProps, "OC", "x").Op(Ops.ShadingFill, "shading_1").Op(Ops.EndMarkedContent);
            K.Render(list, 100, 100, null,
                new CanvasRenderServices { Objects = store, ShadingPainter = painter, OptionalContent = oc, ThrowOnError = true });
            Assert.Empty(painter.Matrices);
        }
    }
}
