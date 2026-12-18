// Tests of the managed PNG and baseline JPEG encoders: the JPEGs are decoded by the engine's own DCT decoder and the PNGs
// parsed back with its Flate decoder (no System.Drawing involved).
using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Export;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    public class ManagedEncodersTests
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

        private static byte[] GrayImage(int w, int h)
        {
            byte[] px = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) px[y * w + x] = (byte)(30 + x * 3 / 2 + y + (((x / 8) + (y / 8)) % 2) * 15);
            }
            return px;
        }

        private static double Psnr(byte[] a, byte[] b)
        {
            Assert.Equal(a.Length, b.Length);
            double sum = 0;
            for (int i = 0; i < a.Length; i++)
            {
                double d = a[i] - b[i];
                sum += d * d;
            }
            double mse = sum / a.Length;
            return mse == 0 ? 99 : 10 * Math.Log10(255.0 * 255.0 / mse);
        }

        private static byte[] DecodeJpeg(byte[] jpeg, int w, int h, int comps)
        {
            var img = new JpegImage();
            img.Parse(jpeg);
            Assert.Equal(w, img.Width);
            Assert.Equal(h, img.Height);
            Assert.Equal(comps, img.NumComponents);
            return img.GetData(w, h, forceRGB: true, isSourcePDF: true);
        }

        [Theory]
        [InlineData(10, 26.0)]
        [InlineData(50, 36.0)]
        [InlineData(75, 38.0)]
        [InlineData(90, 41.0)]
        [InlineData(100, 46.0)]
        public void Jpeg_ColorRoundTrip_MeetsPsnr(int quality, double minPsnr)
        {
            const int w = 61, h = 47; // not multiples of 8 or 16
            byte[] src = RgbImage(w, h);
            byte[] jpeg = JpegEncoder.Encode(src, w, h, w * 3, 3, false, quality);
            Assert.Equal(0xFF, jpeg[0]);
            Assert.Equal(0xD8, jpeg[1]);
            Assert.Equal(0xD9, jpeg[jpeg.Length - 1]);
            double psnr = Psnr(src, DecodeJpeg(jpeg, w, h, 3));
            Assert.True(psnr >= minPsnr, "quality " + quality + " PSNR " + psnr);
        }

        [Theory]
        [InlineData(10, 28.0)]
        [InlineData(50, 36.0)]
        [InlineData(90, 44.0)]
        [InlineData(100, 50.0)]
        public void Jpeg_GrayRoundTrip_MeetsPsnr(int quality, double minPsnr)
        {
            const int w = 45, h = 33;
            byte[] src = GrayImage(w, h);
            byte[] jpeg = JpegEncoder.Encode(src, w, h, w, 1, false, quality);
            var img = new JpegImage();
            img.Parse(jpeg);
            Assert.Equal(1, img.NumComponents);
            byte[] ours = img.GetData(w, h, forceRGB: false, isSourcePDF: true);
            Assert.Equal(w * h, ours.Length);
            double psnr = Psnr(src, ours);
            Assert.True(psnr >= minPsnr, "quality " + quality + " PSNR " + psnr);
        }

        [Fact]
        public void Jpeg_HigherQualityGivesLargerFileAndBetterPsnr()
        {
            const int w = 64, h = 64;
            byte[] src = RgbImage(w, h);
            int lastLength = 0;
            double lastPsnr = 0;
            foreach (int q in new[] { 5, 25, 50, 75, 95 })
            {
                byte[] jpeg = JpegEncoder.Encode(src, w, h, w * 3, 3, false, q);
                double psnr = Psnr(src, DecodeJpeg(jpeg, w, h, 3));
                Assert.True(jpeg.Length > lastLength, "size at " + q);
                Assert.True(psnr > lastPsnr, "psnr at " + q);
                lastLength = jpeg.Length;
                lastPsnr = psnr;
            }
        }

        [Fact]
        public void Jpeg_BgraInputGivesTheSameImageAsRgb()
        {
            const int w = 20, h = 17;
            byte[] rgb = RgbImage(w, h);
            byte[] bgra = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                bgra[i * 4] = rgb[i * 3 + 2];
                bgra[i * 4 + 1] = rgb[i * 3 + 1];
                bgra[i * 4 + 2] = rgb[i * 3];
                bgra[i * 4 + 3] = 7;
            }
            Assert.Equal(JpegEncoder.Encode(rgb, w, h, w * 3, 3, false, 80), JpegEncoder.Encode(bgra, w, h, w * 4, 4, true, 80));
        }

        [Fact]
        public void Jpeg_SolidColorsAndTinyImages()
        {
            foreach (int size in new[] { 1, 2, 7, 16, 17 })
            {
                byte[] src = new byte[size * size * 3];
                for (int i = 0; i < src.Length; i += 3)
                {
                    src[i] = 200;
                    src[i + 1] = 30;
                    src[i + 2] = 90;
                }
                byte[] ours = DecodeJpeg(JpegEncoder.Encode(src, size, size, size * 3, 3, false, 95), size, size, 3);
                Assert.True(Psnr(src, ours) > 35, "size " + size);
            }
        }

        [Fact]
        public void Jpeg_IsDeterministic()
        {
            byte[] src = RgbImage(33, 21);
            Assert.Equal(JpegEncoder.Encode(src, 33, 21, 99, 3, false, 75), JpegEncoder.Encode(src, 33, 21, 99, 3, false, 75));
        }

        [Fact]
        public void Jpeg_RejectsBadArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => JpegEncoder.Encode(new byte[12], 0, 1, 12, 3, false, 50));
            Assert.Throws<ArgumentOutOfRangeException>(() => JpegEncoder.Encode(new byte[12], 2, 2, 3, 3, false, 50));
            Assert.Throws<ArgumentException>(() => JpegEncoder.Encode(new byte[5], 2, 2, 6, 3, false, 50));
        }

        // ---- PNG ----

        private static byte[] ParsePng(byte[] png, out int w, out int h, out int colorType, out int idatChunks)
        {
            byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            for (int i = 0; i < 8; i++) Assert.Equal(sig[i], png[i]);
            int pos = 8;
            w = h = colorType = idatChunks = 0;
            var idat = new System.IO.MemoryStream();
            bool end = false;
            while (pos < png.Length)
            {
                int len = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
                string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
                byte[] body = new byte[len];
                Array.Copy(png, pos + 8, body, 0, len);
                byte[] forCrc = new byte[4 + len];
                Array.Copy(png, pos + 4, forCrc, 0, 4 + len);
                uint crc = (uint)((png[pos + 8 + len] << 24) | (png[pos + 9 + len] << 16) | (png[pos + 10 + len] << 8) | png[pos + 11 + len]);
                Assert.Equal(crc, PngEncoder.Crc32(forCrc));
                if (type == "IHDR")
                {
                    w = (body[0] << 24) | (body[1] << 16) | (body[2] << 8) | body[3];
                    h = (body[4] << 24) | (body[5] << 16) | (body[6] << 8) | body[7];
                    Assert.Equal(8, body[8]);
                    colorType = body[9];
                    Assert.Equal(0, body[10]);
                    Assert.Equal(0, body[11]);
                    Assert.Equal(0, body[12]);
                }
                else if (type == "IDAT")
                {
                    idat.Write(body, 0, len);
                    idatChunks++;
                }
                else if (type == "IEND")
                {
                    end = true;
                }
                pos += 12 + len;
            }
            Assert.True(end);
            Assert.Equal(png.Length, pos);
            byte[] zlib = idat.ToArray();
            byte[] raw = new FlateStream(new Stream(zlib), 0).GetBytes();
            int n = zlib.Length;
            uint adler = (uint)((zlib[n - 4] << 24) | (zlib[n - 3] << 16) | (zlib[n - 2] << 8) | zlib[n - 1]);
            Assert.Equal(PsEncoders.Adler32(raw), adler);
            return raw;
        }

        private static byte[] Unfilter(byte[] raw, int w, int h, int bpp)
        {
            int rowBytes = w * bpp;
            Assert.Equal((rowBytes + 1) * h, raw.Length);
            byte[] px = new byte[rowBytes * h];
            for (int y = 0; y < h; y++)
            {
                int f = raw[y * (rowBytes + 1)];
                Assert.InRange(f, 0, 4);
                for (int i = 0; i < rowBytes; i++)
                {
                    int a = i >= bpp ? px[y * rowBytes + i - bpp] : 0;
                    int b = y > 0 ? px[(y - 1) * rowBytes + i] : 0;
                    int c = i >= bpp && y > 0 ? px[(y - 1) * rowBytes + i - bpp] : 0;
                    int p;
                    switch (f)
                    {
                        case 1: p = a; break;
                        case 2: p = b; break;
                        case 3: p = (a + b) / 2; break;
                        case 4:
                        {
                            int pp = a + b - c, pa = Math.Abs(pp - a), pb = Math.Abs(pp - b), pc = Math.Abs(pp - c);
                            p = pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
                            break;
                        }
                        default: p = 0; break;
                    }
                    px[y * rowBytes + i] = (byte)(raw[y * (rowBytes + 1) + 1 + i] + p);
                }
            }
            return px;
        }

        [Fact]
        public void Png_RgbRoundTrip()
        {
            const int w = 37, h = 29;
            byte[] src = RgbImage(w, h);
            byte[] png = PngEncoder.Encode(src, w, h, w * 3, RawImageFormat.Rgb24);
            int rw, rh, ct, chunks;
            byte[] raw = ParsePng(png, out rw, out rh, out ct, out chunks);
            Assert.Equal(w, rw);
            Assert.Equal(h, rh);
            Assert.Equal(2, ct);
            Assert.Equal(src, Unfilter(raw, w, h, 3));
        }

        [Fact]
        public void Png_GrayRoundTripWithPadding()
        {
            const int w = 13, h = 9, stride = 20;
            byte[] src = new byte[stride * h];
            byte[] expected = new byte[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) src[y * stride + x] = expected[y * w + x] = (byte)(x * 19 + y * 7);
            }
            byte[] png = PngEncoder.Encode(src, w, h, stride, RawImageFormat.Gray8);
            int rw, rh, ct, chunks;
            byte[] raw = ParsePng(png, out rw, out rh, out ct, out chunks);
            Assert.Equal(0, ct);
            Assert.Equal(expected, Unfilter(raw, w, h, 1));
        }

        [Fact]
        public void Png_BgraIsWrittenAsRgba()
        {
            const int w = 5, h = 4;
            byte[] bgra = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                bgra[i * 4] = (byte)(i * 3);
                bgra[i * 4 + 1] = (byte)(i * 5);
                bgra[i * 4 + 2] = (byte)(i * 11);
                bgra[i * 4 + 3] = (byte)(255 - i);
            }
            byte[] png = PngEncoder.EncodeBgra(bgra, w, h, w * 4);
            int rw, rh, ct, chunks;
            byte[] px = Unfilter(ParsePng(png, out rw, out rh, out ct, out chunks), w, h, 4);
            Assert.Equal(6, ct);
            for (int i = 0; i < w * h; i++)
            {
                Assert.Equal(bgra[i * 4 + 2], px[i * 4]);
                Assert.Equal(bgra[i * 4 + 1], px[i * 4 + 1]);
                Assert.Equal(bgra[i * 4], px[i * 4 + 2]);
                Assert.Equal(bgra[i * 4 + 3], px[i * 4 + 3]);
            }
        }

        [Fact]
        public void Png_IsDeterministic_AndCrcMatchesKnownValue()
        {
            byte[] src = RgbImage(16, 16);
            Assert.Equal(PngEncoder.Encode(src, 16, 16, 48, RawImageFormat.Rgb24), PngEncoder.Encode(src, 16, 16, 48, RawImageFormat.Rgb24));
            // CRC-32 check value of "123456789".
            Assert.Equal(0xCBF43926u, PngEncoder.Crc32(System.Text.Encoding.ASCII.GetBytes("123456789")));
        }

        [Fact]
        public void RawImageData_ConvertsToPngAndJpeg()
        {
            byte[] src = RgbImage(12, 10);
            var image = new RawImageData(12, 10, 36, RawImageFormat.Rgb24, src);
            Assert.Equal(PngEncoder.Encode(src, 12, 10, 36, RawImageFormat.Rgb24), image.ToPng());
            Assert.Equal(JpegEncoder.Encode(src, 12, 10, 36, 3, false, 70), image.ToJpeg(70));
            Assert.Throws<ArgumentException>(() => new RawImageData(12, 10, 36, RawImageFormat.Rgb24, new byte[10]));
        }

#if NET9_0_OR_GREATER
        // The bytes of the encoder before the rows were streamed, on the zlib-ng DeflateStream: a change in the chunking of the
        // compressor input (it changes the output) or in the filter choice is caught here.
        [Theory]
        [InlineData(RawImageFormat.Gray8, 300, 400, 1, "0D31C235618F449B08A19F52B1E7DE58D23D0B5F62B4A089FD77066BD896573D")]
        [InlineData(RawImageFormat.Rgb24, 1000, 700, 3, "063C30AFF731D894BA8B7D9728AA0403D82652B76EA69A27A6A474FC70F033D1")]
        public void PngEncoder_SmoothImage_PinnedBytes(RawImageFormat format, int w, int h, int bpp, string sha256)
        {
            byte[] px = new byte[w * h * bpp];
            for (int i = 0; i < px.Length; i++) px[i] = (byte)((i / 7) % 256);
            byte[] png = PngEncoder.Encode(px, w, h, w * bpp, format);
            Assert.Equal(sha256, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png)));
        }
#endif
    }
}
