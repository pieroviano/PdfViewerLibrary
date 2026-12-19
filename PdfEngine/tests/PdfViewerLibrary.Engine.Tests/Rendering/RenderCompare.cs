// Original test helper (Apache-2.0): compares a render with a reference PNG by SSIM and by the share of pixels that differ.
using System;
#if !ENGINE_NO_GDI
using System.Drawing;
using System.Drawing.Imaging;
#endif
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    internal static class RenderCompare
    {
        /// <summary>The corpus gate: at most this share of pixels differ by more than <see cref="PixelThreshold"/>.</summary>
        public const double MaxDifferingPercent = 0.5;

        public const double MinSsim = 0.98;

        public const int PixelThreshold = 16;

        public sealed class Result
        {
            public bool SizeMismatch;
            /// <summary>Percent of pixels with any channel differing by more than 16/255.</summary>
            public double DifferingPercent;
            public double Ssim;

            public bool WithinTolerance
            {
                get { return !SizeMismatch && DifferingPercent <= MaxDifferingPercent && Ssim >= MinSsim; }
            }
        }

        /// <summary>The RGB (alpha composited over white) of a BGRA render, 3 bytes per pixel.</summary>
        public static byte[] ToRgb(DibBitmap bitmap)
        {
            byte[] bgra = bitmap.ToBgraBytes();
            var rgb = new byte[bitmap.Width * bitmap.Height * 3];
            for (int i = 0, n = bitmap.Width * bitmap.Height; i < n; i++)
            {
                int a = bgra[i * 4 + 3];
                rgb[i * 3] = (byte)((bgra[i * 4 + 2] * a + 255 * (255 - a)) / 255);
                rgb[i * 3 + 1] = (byte)((bgra[i * 4 + 1] * a + 255 * (255 - a)) / 255);
                rgb[i * 3 + 2] = (byte)((bgra[i * 4] * a + 255 * (255 - a)) / 255);
            }
            return rgb;
        }

        public static byte[] LoadRgb(string png, out int width, out int height)
        {
#if ENGINE_NO_GDI
            using (var image = new RefImage(png))
            {
                width = image.Width;
                height = image.Height;
                var rgb = new byte[width * height * 3];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        RefColor c = image.GetPixel(x, y);
                        int o = (y * width + x) * 3;
                        rgb[o] = (byte)((c.R * c.A + 255 * (255 - c.A)) / 255);
                        rgb[o + 1] = (byte)((c.G * c.A + 255 * (255 - c.A)) / 255);
                        rgb[o + 2] = (byte)((c.B * c.A + 255 * (255 - c.A)) / 255);
                    }
                }
                return rgb;
            }
#else
            using (var bmp = new Bitmap(png))
            {
                width = bmp.Width;
                height = bmp.Height;
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var rgb = new byte[width * height * 3];
                    var row = new byte[Math.Abs(data.Stride)];
                    for (int y = 0; y < height; y++)
                    {
                        System.Runtime.InteropServices.Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, width * 4);
                        for (int x = 0; x < width; x++)
                        {
                            int a = row[x * 4 + 3];
                            int o = (y * width + x) * 3;
                            rgb[o] = (byte)((row[x * 4 + 2] * a + 255 * (255 - a)) / 255);
                            rgb[o + 1] = (byte)((row[x * 4 + 1] * a + 255 * (255 - a)) / 255);
                            rgb[o + 2] = (byte)((row[x * 4] * a + 255 * (255 - a)) / 255);
                        }
                    }
                    return rgb;
                }
                finally
                {
                    bmp.UnlockBits(data);
                }
            }
#endif
        }

        public static Result Compare(byte[] a, byte[] b, int width, int height)
        {
            if (a.Length != width * height * 3 || b.Length != a.Length) throw new ArgumentException("The images differ in size.");
            long differing = 0;
            for (int i = 0, n = width * height; i < n; i++)
            {
                int o = i * 3;
                if (Math.Abs(a[o] - b[o]) > PixelThreshold || Math.Abs(a[o + 1] - b[o + 1]) > PixelThreshold
                    || Math.Abs(a[o + 2] - b[o + 2]) > PixelThreshold)
                {
                    differing++;
                }
            }
            return new Result { DifferingPercent = 100.0 * differing / Math.Max(1, (long)width * height), Ssim = Ssim(a, b, width, height) };
        }

        public static Result Compare(DibBitmap ours, string referencePng)
        {
            int rw, rh;
            byte[] reference = LoadRgb(referencePng, out rw, out rh);
            if (rw != ours.Width || rh != ours.Height) return new Result { SizeMismatch = true, DifferingPercent = 100, Ssim = 0 };
            return Compare(ToRgb(ours), reference, rw, rh);
        }

        // Mean SSIM of the luma over 8x8 windows at a stride of 4 (Wang et al. constants); 1 for identical images.
        public static double Ssim(byte[] a, byte[] b, int width, int height)
        {
            double[] ga = Luma(a, width, height), gb = Luma(b, width, height);
            const int W = 8, S = 4;
            const double C1 = 6.5025, C2 = 58.5225;
            if (width < W || height < W) return ga.Length == 0 || Equal(ga, gb) ? 1 : 0;
            double sum = 0;
            long count = 0;
            for (int y = 0; y + W <= height; y += S)
            {
                for (int x = 0; x + W <= width; x += S)
                {
                    double ma = 0, mb = 0;
                    for (int j = 0; j < W; j++)
                        for (int i = 0; i < W; i++)
                        {
                            int p = (y + j) * width + x + i;
                            ma += ga[p];
                            mb += gb[p];
                        }
                    ma /= W * W;
                    mb /= W * W;
                    double va = 0, vb = 0, cov = 0;
                    for (int j = 0; j < W; j++)
                        for (int i = 0; i < W; i++)
                        {
                            int p = (y + j) * width + x + i;
                            double da = ga[p] - ma, db = gb[p] - mb;
                            va += da * da;
                            vb += db * db;
                            cov += da * db;
                        }
                    va /= W * W - 1;
                    vb /= W * W - 1;
                    cov /= W * W - 1;
                    sum += ((2 * ma * mb + C1) * (2 * cov + C2)) / ((ma * ma + mb * mb + C1) * (va + vb + C2));
                    count++;
                }
            }
            return sum / count;
        }

        private static bool Equal(double[] a, double[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static double[] Luma(byte[] rgb, int width, int height)
        {
            var g = new double[width * height];
            for (int i = 0; i < g.Length; i++) g[i] = 0.299 * rgb[i * 3] + 0.587 * rgb[i * 3 + 1] + 0.114 * rgb[i * 3 + 2];
            return g;
        }
    }
}
