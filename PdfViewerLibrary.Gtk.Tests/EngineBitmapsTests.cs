using System.Drawing;
using System.Drawing.Imaging;
using PdfViewerLibrary.Engine.Export;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Wrapping.Managed;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The conversion of the engine output (<see cref="DibBitmap" /> and raw image data) into Gtk.Drawing bitmaps.
    /// </summary>
    public class EngineBitmapsTests
    {
        [Fact]
        public void ToBitmap_OfABgraDib_KeepsEveryPixelAndTheAlpha()
        {
            var dib = new DibBitmap();
            Assert.True(dib.Create(3, 2, FxDibFormat.Bgra));
            var buffer = dib.GetBuffer();
            var pitch = (int)dib.Pitch;
            SetBgra(buffer, 0, 0, pitch, 10, 20, 30, 255);   // blue, green, red, alpha
            SetBgra(buffer, 1, 0, pitch, 0, 0, 255, 255);
            SetBgra(buffer, 2, 1, pitch, 255, 128, 0, 128);

            using (var bitmap = EngineBitmaps.ToBitmap(dib))
            {
                Assert.Equal(new Size(3, 2), bitmap.Size);
                Assert.Equal(Color.FromArgb(255, 30, 20, 10), bitmap.GetPixel(0, 0));
                Assert.Equal(Color.FromArgb(255, 255, 0, 0), bitmap.GetPixel(1, 0));
                var translucent = bitmap.GetPixel(2, 1);
                Assert.Equal(128, translucent.A);
                Assert.Equal(0, translucent.R);
                Assert.Equal(128, translucent.G);
                Assert.Equal(255, translucent.B);
            }
        }

        [Fact]
        public void ToBitmap_OfRgb24RawData_SwapsTheChannelsToGdiOrder()
        {
            // 2x1 pixels, red then green, with a stride that has padding.
            var data = new byte[] { 255, 0, 0, 0, 255, 0, 99, 99 };
            var raw = new RawImageData(2, 1, 8, RawImageFormat.Rgb24, data);

            using (var bitmap = EngineBitmaps.ToBitmap(raw))
            {
                Assert.Equal(new Size(2, 1), bitmap.Size);
                Assert.Equal(Color.FromArgb(255, 255, 0, 0), bitmap.GetPixel(0, 0));
                Assert.Equal(Color.FromArgb(255, 0, 255, 0), bitmap.GetPixel(1, 0));
            }
        }

        [Fact]
        public void ToBitmap_OfGray8RawData_IsAnEightBitIndexedGrayImage()
        {
            var raw = new RawImageData(3, 1, 3, RawImageFormat.Gray8, new byte[] { 0, 128, 255 });

            using (var bitmap = EngineBitmaps.ToBitmap(raw))
            {
                Assert.Equal(PixelFormat.Format8bppIndexed, bitmap.PixelFormat);
                Assert.Equal(0, bitmap.GetPixel(0, 0).R);
                Assert.Equal(128, bitmap.GetPixel(1, 0).R);
                Assert.Equal(255, bitmap.GetPixel(2, 0).R);
            }
        }

        private static void SetBgra(byte[] buffer, int x, int y, int pitch, byte b, byte g, byte r, byte a)
        {
            var offset = y * pitch + x * 4;
            buffer[offset] = b;
            buffer[offset + 1] = g;
            buffer[offset + 2] = r;
            buffer[offset + 3] = a;
        }
    }
}
