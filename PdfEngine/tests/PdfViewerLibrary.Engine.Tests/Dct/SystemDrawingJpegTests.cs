#if !ENGINE_NO_GDI
// Compares the ported decoder with the System.Drawing (GDI+) decoder on JPEGs encoded by System.Drawing.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Dct
{
    public class SystemDrawingJpegTests
    {
        private static ImageCodecInfo JpegCodec
        {
            get { return ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid); }
        }

        private static byte[] Encode(Bitmap bmp, long quality)
        {
            using (var ms = new MemoryStream())
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bmp.Save(ms, JpegCodec, ep);
                return ms.ToArray();
            }
        }

        private static Bitmap RgbGradient(int w, int h)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bmp.SetPixel(x, y, System.Drawing.Color.FromArgb(
                        80 + (x * 60 / Math.Max(1, w - 1)),
                        100 + (y * 60 / Math.Max(1, h - 1)),
                        120 + ((x + y) * 60 / Math.Max(1, w + h - 2))));
                }
            }
            return bmp;
        }

        private static Bitmap GrayGradient(int w, int h)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format8bppIndexed);
            ColorPalette pal = bmp.Palette;
            for (int i = 0; i < 256; i++) pal.Entries[i] = System.Drawing.Color.FromArgb(i, i, i);
            bmp.Palette = pal;
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            var row = new byte[Math.Abs(bd.Stride)];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) row[x] = (byte)((x * 3 + y * 2 + ((x / 4 + y / 4) % 2) * 20) % 256);
                System.Runtime.InteropServices.Marshal.Copy(row, 0, bd.Scan0 + y * bd.Stride, w);
            }
            bmp.UnlockBits(bd);
            return bmp;
        }

        private static void Compare(byte[] jpeg, int w, int h, int comps, double maxMean, int maxDiff)
        {
            var img = new JpegImage();
            img.Parse(jpeg);
            Assert.Equal(w, img.Width);
            Assert.Equal(h, img.Height);
            Assert.Equal(comps, img.NumComponents);
            byte[] ours = img.GetData(w, h, forceRGB: true, isSourcePDF: true);

            long sum = 0;
            int max = 0;
            using (var ms = new MemoryStream(jpeg))
            using (var reference = new Bitmap(ms))
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int o = (y * w + x) * 3;
                        int d = Math.Max(Math.Abs(c.R - ours[o]), Math.Max(Math.Abs(c.G - ours[o + 1]), Math.Abs(c.B - ours[o + 2])));
                        sum += d;
                        if (d > max) max = d;
                    }
                }
            }
            double mean = (double)sum / (w * h);
            Assert.True(max <= maxDiff, "max difference " + max + " > " + maxDiff);
            Assert.True(mean <= maxMean, "mean difference " + mean + " > " + maxMean);
        }

        [Theory]
        [InlineData(8, 8)]
        [InlineData(16, 16)]
        [InlineData(17, 13)]
        [InlineData(33, 31)]
        [InlineData(100, 75)]
        [InlineData(1, 1)]
        public void Gray_MatchesSystemDrawing(int w, int h)
        {
            using (Bitmap bmp = GrayGradient(w, h))
            {
                byte[] jpeg = Encode(bmp, 90);
                // GDI+ writes gray bitmaps as three-component YCbCr JPEGs (1-component gray JPEGs come from the corpus).
                Compare(jpeg, w, h, 3, 1.0, 6);
            }
        }

        [Theory]
        [InlineData(8, 8)]
        [InlineData(16, 16)]
        [InlineData(17, 13)]
        [InlineData(33, 31)]
        [InlineData(100, 75)]
        [InlineData(1, 1)]
        public void Rgb_MatchesSystemDrawing(int w, int h)
        {
            using (Bitmap bmp = RgbGradient(w, h))
            {
                byte[] jpeg = Encode(bmp, 90);
                Compare(jpeg, w, h, 3, 3.5, 10);
            }
        }

        [Fact]
        public void Rgb_LowQuality_MatchesSystemDrawing()
        {
            using (Bitmap bmp = RgbGradient(64, 48))
            {
                Compare(Encode(bmp, 20), 64, 48, 3, 3.0, 12);
            }
        }
    }
}
#endif
