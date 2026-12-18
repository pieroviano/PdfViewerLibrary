#if !ENGINE_NO_GDI
// Independent check of the managed encoders: GDI+ (not the engine's own decoders) reads the output back.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using PdfViewerLibrary.Engine.Export;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    public class GdiDecoderTests
    {
        private static byte[] RgbImage(int w, int h)
        {
            byte[] px = new byte[w * h * 3];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 3;
                    px[i] = (byte)(40 + x * 150 / Math.Max(1, w - 1));
                    px[i + 1] = (byte)(60 + y * 130 / Math.Max(1, h - 1));
                    px[i + 2] = (byte)(100 + ((x + y) * 80 / Math.Max(1, w + h - 2)) + (((x / 8) + (y / 8)) % 2) * 10);
                }
            }
            return px;
        }

        // Decodes with GDI+ and returns the pixels as tightly packed RGB (GDI+ itself hands out BGR).
        private static byte[] DecodeRgb(byte[] data, int w, int h)
        {
            using (var stream = new MemoryStream(data))
            using (var decoded = new Bitmap(stream))
            {
                Assert.Equal(w, decoded.Width);
                Assert.Equal(h, decoded.Height);
                var rect = new Rectangle(0, 0, w, h);
                BitmapData bits = decoded.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    byte[] result = new byte[w * h * 3];
                    byte[] row = new byte[w * 3];
                    for (int y = 0; y < h; y++)
                    {
                        System.Runtime.InteropServices.Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row, 0, row.Length);
                        for (int x = 0; x < w; x++)
                        {
                            result[(y * w + x) * 3] = row[x * 3 + 2];
                            result[(y * w + x) * 3 + 1] = row[x * 3 + 1];
                            result[(y * w + x) * 3 + 2] = row[x * 3];
                        }
                    }
                    return result;
                }
                finally
                {
                    decoded.UnlockBits(bits);
                }
            }
        }

        private static double Psnr(byte[] a, byte[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++)
            {
                double d = a[i] - b[i];
                sum += d * d;
            }
            double mse = sum / a.Length;
            return mse == 0 ? 99 : 10 * Math.Log10(255.0 * 255.0 / mse);
        }

        [Theory]
        [InlineData(50, 34.0)]
        [InlineData(90, 40.0)]
        [InlineData(100, 44.0)]
        public void Jpeg_DecodedByGdiPlus_MatchesTheSourceWithinTolerance(int quality, double minPsnr)
        {
            const int w = 61, h = 47;
            byte[] src = RgbImage(w, h);
            byte[] jpeg = JpegEncoder.Encode(src, w, h, w * 3, 3, false, quality);
            double psnr = Psnr(src, DecodeRgb(jpeg, w, h));
            Assert.True(psnr >= minPsnr, "quality " + quality + " PSNR " + psnr);
        }

        [Fact]
        public void Png_DecodedByGdiPlus_IsExact()
        {
            const int w = 37, h = 29;
            byte[] src = RgbImage(w, h);
            byte[] png = PngEncoder.Encode(src, w, h, w * 3, RawImageFormat.Rgb24);
            Assert.Equal(src, DecodeRgb(png, w, h));
        }

        [Fact]
        public void Png_BgraDecodedByGdiPlus_KeepsColorAndAlpha()
        {
            const int w = 9, h = 7;
            byte[] bgra = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                bgra[i * 4] = (byte)(i * 3);
                bgra[i * 4 + 1] = (byte)(i * 5);
                bgra[i * 4 + 2] = (byte)(i * 11);
                bgra[i * 4 + 3] = (byte)(255 - i);
            }
            byte[] png = PngEncoder.EncodeBgra(bgra, w, h, w * 4);
            using (var decoded = new Bitmap(new MemoryStream(png)))
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        System.Drawing.Color c = decoded.GetPixel(x, y);
                        Assert.Equal(bgra[i * 4 + 3], c.A);
                        Assert.Equal(bgra[i * 4 + 2], c.R);
                        Assert.Equal(bgra[i * 4 + 1], c.G);
                        Assert.Equal(bgra[i * 4], c.B);
                    }
                }
            }
        }

        [Fact]
        public void Png_LargeImageStreamedThroughTheCompressor_IsExact()
        {
            // Many rows, so the compressor sees several blocks; every filter type is likely to be chosen.
            const int w = 300, h = 400;
            byte[] src = new byte[w * h * 3];
            var random = new Random(7);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 3;
                    int noise = y % 5 == 0 ? random.Next(256) : 0;
                    src[i] = (byte)(x + noise);
                    src[i + 1] = (byte)(y * 2);
                    src[i + 2] = (byte)((x ^ y) + noise);
                }
            }
            byte[] png = PngEncoder.Encode(src, w, h, w * 3, RawImageFormat.Rgb24);
            Assert.Equal(src, DecodeRgb(png, w, h));
        }
    }
}
#endif
