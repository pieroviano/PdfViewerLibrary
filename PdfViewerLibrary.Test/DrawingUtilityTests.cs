using System.Drawing;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of the GDI drawing helpers, checked on real bitmaps.
    /// </summary>
    public class DrawingUtilityTests
    {
        [Theory]
        [InlineData(AnchorPosition.Left, "red")]
        [InlineData(AnchorPosition.Right, "blue")]
        public void Crop_WideImage_KeepsTheAnchoredSide(AnchorPosition anchor, string expected)
        {
            using (var source = TwoColourImage(200, 100, horizontal: true))
            using (var cropped = (Bitmap)GdiUtils.Crop(source, 100, 100, anchor))
            {
                var colour = expected == "red" ? Color.Red : Color.Blue;
                Assert.Equal(new Size(100, 100), cropped.Size);
                Assert.True(ImageAssert.IsUniform(cropped, new Rectangle(5, 5, 90, 90), colour));
            }
        }

        [Fact]
        public void Crop_WideImage_CenteredShowsBothHalves()
        {
            using (var source = TwoColourImage(200, 100, horizontal: true))
            using (var cropped = (Bitmap)GdiUtils.Crop(source, 100, 100, AnchorPosition.Center))
            {
                Assert.True(ImageAssert.IsUniform(cropped, new Rectangle(5, 5, 40, 90), Color.Red));
                Assert.True(ImageAssert.IsUniform(cropped, new Rectangle(55, 5, 40, 90), Color.Blue));
            }
        }

        [Theory]
        [InlineData(AnchorPosition.Top, "red")]
        [InlineData(AnchorPosition.Bottom, "blue")]
        public void Crop_TallImage_KeepsTheAnchoredSide(AnchorPosition anchor, string expected)
        {
            using (var source = TwoColourImage(100, 200, horizontal: false))
            using (var cropped = (Bitmap)GdiUtils.Crop(source, 100, 100, anchor))
            {
                var colour = expected == "red" ? Color.Red : Color.Blue;
                Assert.True(ImageAssert.IsUniform(cropped, new Rectangle(5, 5, 90, 90), colour));
            }
        }

        [Fact]
        public void Crop_TallImage_CenteredShowsBothHalves()
        {
            using (var source = TwoColourImage(100, 200, horizontal: false))
            using (var cropped = (Bitmap)GdiUtils.Crop(source, 100, 100, AnchorPosition.Center))
            {
                Assert.True(ImageAssert.IsUniform(cropped, new Rectangle(5, 5, 90, 40), Color.Red));
                Assert.True(ImageAssert.IsUniform(cropped, new Rectangle(5, 55, 90, 40), Color.Blue));
            }
        }

        [Fact]
        public void DrawShadow_PaintsBelowAndRightOfTheRectangleOnly()
        {
            using (var bitmap = new Bitmap(120, 120))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.White);

                ShadowDrawing.DrawShadow(graphics, new Rectangle(10, 10, 80, 80));

                // The rectangle is offset by the 5px shadow size: the bottom band is y 90..95, the right band x 90..95.
                Assert.False(ImageAssert.IsUniform(bitmap, new Rectangle(22, 90, 60, 5), Color.White));
                Assert.False(ImageAssert.IsUniform(bitmap, new Rectangle(90, 22, 5, 60), Color.White));
                Assert.True(ImageAssert.IsUniform(bitmap, new Rectangle(0, 0, 120, 10), Color.White));
                Assert.True(ImageAssert.IsUniform(bitmap, new Rectangle(0, 0, 10, 120), Color.White));
            }
        }

        [Fact]
        public void ShadowBorderMethods_DoNotDraw()
        {
            using (var bitmap = new Bitmap(20, 20))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.White);
                var point = new Point(5, 5);

                ShadowDrawing.DrawBorderBottom(graphics, point);
                ShadowDrawing.DrawBorderDownRight(graphics, point);
                ShadowDrawing.DrawBorderLeft(graphics, point);
                ShadowDrawing.DrawBorderRight(graphics, point);
                ShadowDrawing.DrawBorderTopRight(graphics, point);

                Assert.True(ImageAssert.IsUniform(bitmap, new Rectangle(0, 0, 20, 20), Color.White));
            }
        }

        [Fact]
        public void Rgb_PacksTheComponentsAsAColorRef()
        {
            Assert.Equal(0x00332211, GdiInterop.Rgb(0x11, 0x22, 0x33));
        }

        [Fact]
        public void DrawLine_DrawsBetweenTheTwoPoints()
        {
            // Regression: the line used to end at (p2.X, p2.X) instead of (p2.X, p2.Y).
            using (var bitmap = new Bitmap(100, 100, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.White);
                var hdc = graphics.GetHdc();
                try
                {
                    new GdiInterop(hdc).DrawLine(Color.Red, new Point(10, 50), new Point(90, 50));
                }
                finally
                {
                    graphics.ReleaseHdc(hdc);
                }

                // Along the horizontal line the pixels change; the old diagonal end point stays untouched.
                Assert.NotEqual(Color.White.ToArgb(), bitmap.GetPixel(50, 50).ToArgb());
                Assert.NotEqual(Color.White.ToArgb(), bitmap.GetPixel(85, 50).ToArgb());
                Assert.Equal(Color.White.ToArgb(), bitmap.GetPixel(85, 85).ToArgb());
            }
        }

        private static Bitmap TwoColourImage(int width, int height, bool horizontal)
        {
            var bitmap = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                if (horizontal)
                {
                    graphics.FillRectangle(Brushes.Red, 0, 0, width / 2, height);
                    graphics.FillRectangle(Brushes.Blue, width / 2, 0, width - width / 2, height);
                }
                else
                {
                    graphics.FillRectangle(Brushes.Red, 0, 0, width, height / 2);
                    graphics.FillRectangle(Brushes.Blue, 0, height / 2, width, height - height / 2);
                }
            }

            return bitmap;
        }
    }
}
