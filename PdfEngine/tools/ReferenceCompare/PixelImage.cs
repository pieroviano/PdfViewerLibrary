// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>An opaque RGB image (3 bytes per pixel, row-major, no padding). Transparency is composited on white.</summary>
    public sealed class PixelImage
    {
        public PixelImage(int width, int height)
            : this(width, height, new byte[checked(width * height * 3)])
        {
        }

        public PixelImage(int width, int height, byte[] rgb)
        {
            if (width < 0 || height < 0) throw new ArgumentOutOfRangeException("width");
            if (rgb == null || rgb.Length != width * height * 3) throw new ArgumentException("rgb has the wrong length", "rgb");
            Width = width; Height = height; Rgb = rgb;
        }

        public int Width { get; private set; }
        public int Height { get; private set; }
        public byte[] Rgb { get; private set; }

        public static PixelImage Solid(int width, int height, byte r, byte g, byte b)
        {
            var img = new PixelImage(width, height);
            for (int i = 0; i < img.Rgb.Length; i += 3) { img.Rgb[i] = r; img.Rgb[i + 1] = g; img.Rgb[i + 2] = b; }
            return img;
        }

        public void SetPixel(int x, int y, byte r, byte g, byte b)
        {
            int i = (y * Width + x) * 3;
            Rgb[i] = r; Rgb[i + 1] = g; Rgb[i + 2] = b;
        }

        public byte[] GetPixel(int x, int y)
        {
            int i = (y * Width + x) * 3;
            return new[] { Rgb[i], Rgb[i + 1], Rgb[i + 2] };
        }

        /// <summary>Luminance (Rec. 601 weights) in 0..255, one value per pixel.</summary>
        public double[] Luminance()
        {
            var l = new double[Width * Height];
            for (int p = 0, i = 0; p < l.Length; p++, i += 3)
                l[p] = 0.299 * Rgb[i] + 0.587 * Rgb[i + 1] + 0.114 * Rgb[i + 2];
            return l;
        }

        public static PixelImage Load(string path)
        {
            using (var ms = new MemoryStream(File.ReadAllBytes(path))) return Load(ms);
        }

        public static PixelImage Load(Stream stream)
        {
            using (var bmp = new Bitmap(stream))
            {
                int w = bmp.Width, h = bmp.Height;
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var rgb = new byte[w * h * 3];
                    var row = new byte[w * 4];
                    for (int y = 0; y < h; y++)
                    {
                        Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                        int o = y * w * 3;
                        for (int x = 0; x < w; x++)
                        {
                            int a = row[x * 4 + 3];
                            for (int c = 0; c < 3; c++)
                            {
                                int v = row[x * 4 + 2 - c];
                                rgb[o + x * 3 + c] = (byte)(a == 255 ? v : (v * a + 255 * (255 - a) + 127) / 255);
                            }
                        }
                    }
                    return new PixelImage(w, h, rgb);
                }
                finally { bmp.UnlockBits(data); }
            }
        }

        public void SavePng(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var bmp = new Bitmap(Width, Height, PixelFormat.Format24bppRgb))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                try
                {
                    var row = new byte[Width * 3];
                    for (int y = 0; y < Height; y++)
                    {
                        for (int x = 0; x < Width; x++)
                        {
                            int i = (y * Width + x) * 3;
                            row[x * 3] = Rgb[i + 2]; row[x * 3 + 1] = Rgb[i + 1]; row[x * 3 + 2] = Rgb[i];
                        }
                        Marshal.Copy(row, 0, new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row.Length);
                    }
                }
                finally { bmp.UnlockBits(data); }
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }
}
