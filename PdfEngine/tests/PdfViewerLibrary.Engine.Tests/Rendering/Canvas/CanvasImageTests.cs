// Tests of image painting in the page renderer: placement with flipped and rotated matrices, masks, the grouped and
// repeated variants, alpha, and the System.Drawing / raw byte outputs.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Canvas
{
    public class CanvasImageTests
    {
        /// <summary>2x2 image: top left red, top right green, bottom left blue, bottom right yellow.</summary>
        private static ImageData Quad(bool interpolate = false)
        {
            return new ImageData
            {
                Width = 2,
                Height = 2,
                Kind = ImageKind.Rgba32Bpp,
                Interpolate = interpolate,
                Data = new byte[]
                {
                    255, 0, 0, 255, 0, 255, 0, 255,
                    0, 0, 255, 255, 255, 255, 0, 255,
                },
            };
        }

        private static OpBuilder Paint(double a, double b, double c, double d, double e, double f)
        {
            return new OpBuilder().Save().Cm(a, b, c, d, e, f).Op(Ops.PaintInlineImageXObject, Quad()).Restore();
        }

        [Fact]
        public void ImageIsPlacedOnTheUnitSquareTopRowUp()
        {
            DibBitmap bmp = K.Render(Paint(40, 0, 0, 40, 10, 10));
            Assert.Equal(K.Red, K.Cell(bmp, 15, 45));
            Assert.Equal(K.Green, K.Cell(bmp, 35, 45));
            Assert.Equal(K.Blue, K.Cell(bmp, 15, 15));
            Assert.Equal(K.Yellow, K.Cell(bmp, 35, 15));
            // The edges are on pixel boundaries: the replaced engine's rectangle [ceil(left) - 1, floor(right) + 1) covers
            // one more pixel on each side, 42 x 42 pixels (see ImageScalingTests).
            Assert.Equal(K.Red, K.Cell(bmp, 9, 50));
            Assert.Equal(K.White, K.Cell(bmp, 8, 50));
            Assert.Equal(K.Yellow, K.Cell(bmp, 50, 9));
            Assert.Equal(K.White, K.Cell(bmp, 51, 9));
            Assert.Equal(K.White, K.Cell(bmp, 50, 8));
            Assert.Equal(K.White, K.Cell(bmp, 50, 51));
            // The seam between the two source columns: floor(d * 2 / 42) switches at the 22nd pixel.
            Assert.Equal(K.Red, K.Cell(bmp, 29, 45));
            Assert.Equal(K.Green, K.Cell(bmp, 30, 45));
            Assert.Equal(42 * 42, CountNot(bmp, K.White));
        }

        private static int CountNot(DibBitmap bmp, uint color)
        {
            int n = 0;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (Px.Get(bmp, x, y) != color) n++;
            return n;
        }

        [Fact]
        public void NegativeHeightFlipsTheImageVertically()
        {
            DibBitmap bmp = K.Render(Paint(40, 0, 0, -40, 10, 50));
            Assert.Equal(K.Blue, K.Cell(bmp, 15, 45));
            Assert.Equal(K.Yellow, K.Cell(bmp, 35, 45));
            Assert.Equal(K.Red, K.Cell(bmp, 15, 15));
            Assert.Equal(K.Green, K.Cell(bmp, 35, 15));
        }

        [Fact]
        public void NegativeWidthFlipsTheImageHorizontally()
        {
            DibBitmap bmp = K.Render(Paint(-40, 0, 0, 40, 50, 10));
            Assert.Equal(K.Green, K.Cell(bmp, 15, 45));
            Assert.Equal(K.Red, K.Cell(bmp, 35, 45));
            Assert.Equal(K.Yellow, K.Cell(bmp, 15, 15));
            Assert.Equal(K.Blue, K.Cell(bmp, 35, 15));
        }

        [Fact]
        public void NinetyDegreeRotation()
        {
            // [0 40 -40 0 50 10]: x axis up, y axis left. Image top left (unit 0,1) -> (10,10) bottom left.
            DibBitmap bmp = K.Render(Paint(0, 40, -40, 0, 50, 10));
            Assert.Equal(K.Red, K.Cell(bmp, 15, 15));
            Assert.Equal(K.Green, K.Cell(bmp, 15, 45));
            Assert.Equal(K.Blue, K.Cell(bmp, 35, 15));
            Assert.Equal(K.Yellow, K.Cell(bmp, 35, 45));
            Assert.Equal(K.White, K.Cell(bmp, 9, 30));
            Assert.Equal(K.White, K.Cell(bmp, 50, 30));
        }

        [Fact]
        public void RotationByThirtyDegreesPaintsARotatedSquare()
        {
            double c = 40 * System.Math.Cos(System.Math.PI / 6), s = 40 * System.Math.Sin(System.Math.PI / 6);
            DibBitmap bmp = K.Render(Paint(c, s, -s, c, 50, 20));
            // The unit square centre is at (50 + (-s + c) / 2, 20 + (c + s) / 2) = about (56.8, 47.3).
            double cx = 50 + (-s + c) / 2, cy = 20 + (c + s) / 2;
            uint centre = K.Cell(bmp, (int)cx, (int)cy);
            Assert.NotEqual(K.White, centre);
            // A cell far from the square stays white; the lower-left corner of the square is the origin (50, 20).
            Assert.Equal(K.White, K.Cell(bmp, 5, 5));
            Assert.NotEqual(K.White, K.Cell(bmp, 51, 21));
            // The four quadrants carry the four colours (rotated by 30 degrees counter-clockwise).
            uint near0 = K.Cell(bmp, (int)(50 + 0.15 * c - 0.85 * s), (int)(20 + 0.15 * s + 0.85 * c)); // unit (0.15, 0.85): red
            uint near1 = K.Cell(bmp, (int)(50 + 0.85 * c - 0.85 * s), (int)(20 + 0.85 * s + 0.85 * c)); // unit (0.85, 0.85): green
            uint near2 = K.Cell(bmp, (int)(50 + 0.15 * c - 0.15 * s), (int)(20 + 0.15 * s + 0.15 * c)); // unit (0.15, 0.15): blue
            uint near3 = K.Cell(bmp, (int)(50 + 0.85 * c - 0.15 * s), (int)(20 + 0.85 * s + 0.15 * c)); // unit (0.85, 0.15): yellow
            Assert.True(K.Near(near0, K.Red, 40), near0.ToString("X"));
            Assert.True(K.Near(near1, K.Green, 40), near1.ToString("X"));
            Assert.True(K.Near(near2, K.Blue, 40), near2.ToString("X"));
            Assert.True(K.Near(near3, K.Yellow, 40), near3.ToString("X"));
        }

        [Fact]
        public void DownscaledImageIsSmoothed()
        {
            // A 64x64 checkerboard of single black and white pixels shrunk to 8x8: the result is grey, not black/white.
            byte[] data = new byte[64 * 64 * 3];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    byte v = (byte)(((x + y) & 1) == 0 ? 0 : 255);
                    int o = (y * 64 + x) * 3;
                    data[o] = data[o + 1] = data[o + 2] = v;
                }
            var img = new ImageData { Width = 64, Height = 64, Kind = ImageKind.Rgb24Bpp, Data = data };
            var list = new OpBuilder().Save().Cm(8, 0, 0, 8, 10, 10).Op(Ops.PaintInlineImageXObject, img).Restore();
            DibBitmap bmp = K.Render(list);
            uint p = K.Cell(bmp, 13, 13);
            Assert.InRange(K.Channel(p, 8), 100, 156);
        }

        private static int CountBlendedCentrePixels(double scalePerPixel)
        {
            // 20 x 20 image of alternating black/white columns, centred at (50,50).
            var data = new byte[20 * 20 * 3];
            for (int y = 0; y < 20; y++)
                for (int x = 0; x < 20; x++)
                    if (x % 2 == 0) data[(y * 20 + x) * 3] = data[(y * 20 + x) * 3 + 1] = data[(y * 20 + x) * 3 + 2] = 255;
            var img = new ImageData { Width = 20, Height = 20, Kind = ImageKind.Rgb24Bpp, Data = data };
            double s = 20 * scalePerPixel;
            var list = new OpBuilder().Save().Cm(s, 0, 0, s, 50 - s / 2, 50 - s / 2).Op(Ops.PaintInlineImageXObject, img).Restore();
            DibBitmap bmp = K.Render(list);
            int blended = 0;
            for (int y = 45; y < 55; y++)
                for (int x = 45; x < 55; x++)
                {
                    uint p = K.Cell(bmp, x, y);
                    if (p != K.White && p != K.Black) blended++;
                }
            return blended;
        }

        [Fact]
        public void ImageMagnifiedUpToFourThirdsStaysBlockyLikeTheReference()
        {
            // pdf.js smooths up to 4/3; the replaced engine never smooths an upscale (nearest pixel), which is what is matched.
            Assert.Equal(0, CountBlendedCentrePixels(1.2));
        }

        [Fact]
        public void ImageMagnifiedMoreThanFourThirdsStaysBlocky()
        {
            Assert.Equal(0, CountBlendedCentrePixels(1.5));
        }

        [Fact]
        public void InterpolateFlagDoesNotSmoothAMagnifiedImageLikeTheReference()
        {
            var plain = new OpBuilder().Save().Cm(40, 0, 0, 40, 10, 10).Op(Ops.PaintInlineImageXObject, Quad(false)).Restore();
            var smooth = new OpBuilder().Save().Cm(40, 0, 0, 40, 10, 10).Op(Ops.PaintInlineImageXObject, Quad(true)).Restore();
            // Just left and right of the vertical seam at x = 30: blocky has pure red/green; interpolated has a blend.
            DibBitmap a = K.Render(plain);
            Assert.Equal(K.Red, K.Cell(a, 29, 45));
            Assert.Equal(K.Green, K.Cell(a, 30, 45));
            // The replaced engine ignores /Interpolate (recorded with synthetic pages): the same blocky result.
            DibBitmap b = K.Render(smooth);
            Assert.Equal(K.Red, K.Cell(b, 29, 45));
            Assert.Equal(K.Green, K.Cell(b, 30, 45));
        }

        [Fact]
        public void GrayscaleOneBitImage()
        {
            // 2x2, row 0 = 10 (white black), row 1 = 01 (black white).
            var img = new ImageData { Width = 2, Height = 2, Kind = ImageKind.Grayscale1Bpp, Data = new byte[] { 0x80, 0x40 } };
            var list = new OpBuilder().Save().Cm(20, 0, 0, 20, 10, 10).Op(Ops.PaintInlineImageXObject, img).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.White, K.Cell(bmp, 12, 25));
            Assert.Equal(K.Black, K.Cell(bmp, 22, 25));
            Assert.Equal(K.Black, K.Cell(bmp, 12, 12));
            Assert.Equal(K.White, K.Cell(bmp, 22, 12));
        }

        [Fact]
        public void ImageAlphaChannelAndFillAlpha()
        {
            var img = new ImageData
            {
                Width = 2,
                Height = 1,
                Kind = ImageKind.Rgba32Bpp,
                Data = new byte[] { 255, 0, 0, 255, 255, 0, 0, 0 },
            };
            var list = new OpBuilder().Save().Cm(20, 0, 0, 10, 10, 10).Op(Ops.PaintInlineImageXObject, img).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 12, 12));
            Assert.Equal(K.White, K.Cell(bmp, 22, 12));

            var half = new OpBuilder().GState(OpBuilder.G("ca", 0.5)).Save().Cm(20, 0, 0, 10, 10, 10)
                .Op(Ops.PaintInlineImageXObject, img).Restore();
            DibBitmap bmpHalf = K.Render(half);
            Assert.True(K.Near(K.Cell(bmpHalf, 12, 12), 0xFFFF8080, 3), K.Cell(bmpHalf, 12, 12).ToString("X"));
        }

        [Fact]
        public void ImageXObjectIsLookedUpInTheObjectStore()
        {
            var store = new DictionaryObjectStore();
            store.Set("img_1", Quad());
            var list = new OpBuilder().Save().Cm(40, 0, 0, 40, 10, 10).Op(Ops.PaintImageXObject, "img_1").Restore();
            DibBitmap bmp = K.Render(list, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            Assert.Equal(K.Red, K.Cell(bmp, 15, 45));
            Assert.Equal(K.Yellow, K.Cell(bmp, 35, 15));
        }

        [Fact]
        public void MissingImageObjectPaintsNothing()
        {
            var list = new OpBuilder().Save().Cm(40, 0, 0, 40, 10, 10).Op(Ops.PaintImageXObject, "nope").Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(10000, K.Histogram(bmp)[K.White]);
        }

        /// <summary>2x2 mask: row 0 = 01 (left painted), row 1 = 10 (right painted); a 0 bit is painted.</summary>
        private static ImageMaskData Mask()
        {
            return new ImageMaskData { Width = 2, Height = 2, Data = new byte[] { 0x40, 0x80 } };
        }

        [Fact]
        public void ImageMaskPaintsTheFillColourWhereBitsAreZero()
        {
            var list = new OpBuilder().Fill("#00ff00").Save().Cm(40, 0, 0, 40, 10, 10).Op(Ops.PaintImageMaskXObject, Mask()).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Green, K.Cell(bmp, 15, 45));
            Assert.Equal(K.White, K.Cell(bmp, 35, 45));
            Assert.Equal(K.White, K.Cell(bmp, 15, 15));
            Assert.Equal(K.Green, K.Cell(bmp, 35, 15));
            Assert.Equal(2 * 21 * 21, K.Histogram(bmp)[K.Green]); // 42 x 42 pixels, two diagonal quarters
        }

        [Fact]
        public void ImageMaskUsesFillAlphaAndTheCurrentColour()
        {
            var list = new OpBuilder().GState(OpBuilder.G("ca", 0.5)).Fill("#000000").Save().Cm(40, 0, 0, 40, 10, 10)
                .Op(Ops.PaintImageMaskXObject, Mask()).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.True(K.Near(K.Cell(bmp, 15, 45), 0xFF808080, 3), K.Cell(bmp, 15, 45).ToString("X"));
        }

        [Fact]
        public void SinglePixelMaskFillsTheUnitSquare()
        {
            var list = new OpBuilder().Fill("#0000ff").Save().Cm(30, 0, 0, 30, 10, 10)
                .Op(Ops.PaintImageMaskXObject, new ImageMaskData { IsSingleOpaquePixel = true }).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(900, K.Histogram(bmp)[K.Blue]);
        }

        [Fact]
        public void SolidColourImageMask()
        {
            var list = new OpBuilder().Fill("#ff0000").Save().Cm(20, 0, 0, 20, 30, 30).Op(Ops.PaintSolidColorImageMask).Restore();
            DibBitmap bmp = K.Render(list);
            Assert.Equal(400, K.Histogram(bmp)[K.Red]);
            Assert.Equal(K.Red, K.Cell(bmp, 30, 30));
        }

        [Fact]
        public void ImageMaskRepeatDrawsOneCopyPerPosition()
        {
            var list = new OpBuilder().Fill("#00ff00").Op(Ops.PaintImageMaskXObjectRepeat, Mask(), 20.0, 0.0, 0.0, 20.0, new double[] { 10, 10, 50, 50 });
            DibBitmap bmp = K.Render(list);
            // Each copy is 22 x 22 pixels and paints 2 of its 4 quarters (11 x 11 each).
            Assert.Equal(2 * 2 * 11 * 11, K.Histogram(bmp)[K.Green]);
            Assert.Equal(K.Green, K.Cell(bmp, 10, 20));
            Assert.Equal(K.Green, K.Cell(bmp, 50, 60));
            Assert.Equal(K.White, K.Cell(bmp, 50, 50));
        }

        [Fact]
        public void ImageMaskGroupDrawsEachItemWithItsTransform()
        {
            var items = new List<ImageMaskGroupItem>
            {
                new ImageMaskGroupItem { Data = Mask().Data, Width = 2, Height = 2, Transform = new object[] { 20.0, 0.0, 0.0, 20.0, 10.0, 10.0 } },
                new ImageMaskGroupItem { Data = Mask().Data, Width = 2, Height = 2, Transform = new object[] { 20.0, 0.0, 0.0, 20.0, 60.0, 60.0 } },
            };
            var list = new OpBuilder().Fill("#0000ff").Op(Ops.PaintImageMaskXObjectGroup, items);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(2 * 2 * 11 * 11, K.Histogram(bmp)[K.Blue]);
            Assert.Equal(K.Blue, K.Cell(bmp, 60, 70));
        }

        [Fact]
        public void ImageXObjectRepeat()
        {
            var store = new DictionaryObjectStore();
            store.Set("img_1", Quad());
            var list = new OpBuilder().Op(Ops.PaintImageXObjectRepeat, "img_1", 20.0, 20.0, new double[] { 10, 10, 60, 60 });
            DibBitmap bmp = K.Render(list, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            Assert.Equal(K.Red, K.Cell(bmp, 10, 29));
            Assert.Equal(K.Yellow, K.Cell(bmp, 29, 10));
            Assert.Equal(K.Red, K.Cell(bmp, 60, 79));
            Assert.Equal(K.Yellow, K.Cell(bmp, 79, 60));
            Assert.Equal(K.White, K.Cell(bmp, 40, 40));
        }

        [Fact]
        public void InlineImageGroupDrawsSubRectanglesOfTheAtlas()
        {
            // An atlas of 4x2: left half the red/green quad's first row repeated, right half blue.
            byte[] data = new byte[4 * 2 * 4];
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 4; x++)
                {
                    int o = (y * 4 + x) * 4;
                    bool left = x < 2;
                    data[o] = (byte)(left ? 255 : 0);
                    data[o + 2] = (byte)(left ? 0 : 255);
                    data[o + 3] = 255;
                }
            var atlas = new ImageData { Width = 4, Height = 2, Kind = ImageKind.Rgba32Bpp, Data = data };
            var map = new List<InlineImageGroupItem>
            {
                new InlineImageGroupItem { X = 0, Y = 0, W = 2, H = 2, Transform = new object[] { 20.0, 0.0, 0.0, 20.0, 10.0, 10.0 } },
                new InlineImageGroupItem { X = 2, Y = 0, W = 2, H = 2, Transform = new object[] { 20.0, 0.0, 0.0, 20.0, 50.0, 50.0 } },
            };
            var list = new OpBuilder().Op(Ops.PaintInlineImageXObjectGroup, atlas, map);
            DibBitmap bmp = K.Render(list);
            Assert.Equal(K.Red, K.Cell(bmp, 15, 15));
            Assert.Equal(K.Blue, K.Cell(bmp, 55, 55));
            Assert.Equal(2 * 22 * 22, CountNot(bmp, K.White));
        }

        [Fact]
        public void RawBytesAndSystemDrawingBitmapMatch()
        {
            DibBitmap bmp = K.Render(new OpBuilder().Fill("#336699").Rect(Ops.Fill, 0, 0, 5, 5), 8, 6);
            byte[] bytes = bmp.ToBgraBytes();
            Assert.Equal(8 * 6 * 4, bytes.Length);
            // Bottom left cell: row 5.
            int o = (5 * 8 + 0) * 4;
            Assert.Equal(new byte[] { 0x99, 0x66, 0x33, 0xFF }, new[] { bytes[o], bytes[o + 1], bytes[o + 2], bytes[o + 3] });
            Assert.Equal(new byte[] { 255, 255, 255, 255 }, new[] { bytes[7 * 4], bytes[7 * 4 + 1], bytes[7 * 4 + 2], bytes[7 * 4 + 3] });
            using (System.Drawing.Bitmap gdi = bmp.ToBitmap())
            {
                Assert.Equal(8, gdi.Width);
                Assert.Equal(6, gdi.Height);
                Assert.Equal(System.Drawing.Color.FromArgb(255, 0x33, 0x66, 0x99), gdi.GetPixel(0, 5));
                Assert.Equal(System.Drawing.Color.FromArgb(255, 255, 255, 255), gdi.GetPixel(7, 0));
            }
        }

        [Fact(Skip = "TODO: needs the evaluator (PdfPage.GetOperatorList) from the parallel evaluator task; once merged render a corpus page with OperatorListRenderer.Render(page.GetOperatorList(), page, options, services) and compare it with the reference PNG.")]
        public void RendersAnOperatorListFromThePageEvaluator()
        {
        }
    }
}
