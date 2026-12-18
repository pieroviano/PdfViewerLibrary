// Test helper: decodes the reference PNGs (8 bit gray, RGB or RGBA, not interlaced) and JPEGs of the engine's own decoders,
// so the comparisons with the reference renders do not need System.Drawing and run on every platform.
using System;
using System.IO;
using PdfViewerLibrary.Engine.Filters;

namespace PdfViewerLibrary.Engine.Tests
{
    internal struct RefColor
    {
        public int R, G, B, A;
    }

    internal sealed class RefImage : IDisposable
    {
        private readonly byte[] _rgba;

        private RefImage(int width, int height, byte[] rgba)
        {
            Width = width;
            Height = height;
            _rgba = rgba;
        }

        public RefImage(string pngPath) : this(FromPng(File.ReadAllBytes(pngPath)))
        {
        }

        private RefImage(RefImage other) : this(other.Width, other.Height, other._rgba)
        {
        }

        public int Width { get; private set; }

        public int Height { get; private set; }

        public RefColor GetPixel(int x, int y)
        {
            int i = (y * Width + x) * 4;
            return new RefColor { R = _rgba[i], G = _rgba[i + 1], B = _rgba[i + 2], A = _rgba[i + 3] };
        }

        public void Dispose()
        {
        }

        public static RefImage FromJpeg(byte[] jpeg)
        {
            var img = new JpegImage();
            img.Parse(jpeg);
            byte[] rgb = img.GetData(img.Width, img.Height, forceRGB: true, isSourcePDF: true);
            byte[] rgba = new byte[img.Width * img.Height * 4];
            for (int i = 0, s = 0, d = 0; i < img.Width * img.Height; i++, s += 3, d += 4)
            {
                rgba[d] = rgb[s];
                rgba[d + 1] = rgb[s + 1];
                rgba[d + 2] = rgb[s + 2];
                rgba[d + 3] = 255;
            }
            return new RefImage(img.Width, img.Height, rgba);
        }

        public static RefImage FromPng(byte[] png)
        {
            if (png.Length < 33 || png[1] != 'P' || png[2] != 'N' || png[3] != 'G') throw new InvalidDataException("Not a PNG.");
            int pos = 8, width = 0, height = 0, colorType = 0;
            var idat = new MemoryStream();
            while (pos + 8 <= png.Length)
            {
                int len = (png[pos] << 24) | (png[pos + 1] << 16) | (png[pos + 2] << 8) | png[pos + 3];
                string type = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
                if (type == "IHDR")
                {
                    width = (png[pos + 8] << 24) | (png[pos + 9] << 16) | (png[pos + 10] << 8) | png[pos + 11];
                    height = (png[pos + 12] << 24) | (png[pos + 13] << 16) | (png[pos + 14] << 8) | png[pos + 15];
                    if (png[pos + 16] != 8 || png[pos + 20] != 0) throw new NotSupportedException("Only 8 bit, not interlaced PNG files.");
                    colorType = png[pos + 17];
                }
                else if (type == "IDAT")
                {
                    idat.Write(png, pos + 8, len);
                }
                pos += 12 + len;
            }
            int bpp = colorType == 6 ? 4 : colorType == 2 ? 3 : colorType == 0 ? 1 : 0;
            if (bpp == 0) throw new NotSupportedException("PNG color type " + colorType);
            byte[] raw = new FlateStream(new Core.Stream(idat.ToArray()), 0).GetBytes();
            int rowBytes = width * bpp;
            if (raw.Length < (rowBytes + 1) * height) throw new InvalidDataException("Truncated PNG data.");
            byte[] px = new byte[rowBytes * height];
            for (int y = 0; y < height; y++)
            {
                int filter = raw[y * (rowBytes + 1)];
                for (int i = 0; i < rowBytes; i++)
                {
                    int a = i >= bpp ? px[y * rowBytes + i - bpp] : 0;
                    int b = y > 0 ? px[(y - 1) * rowBytes + i] : 0;
                    int c = i >= bpp && y > 0 ? px[(y - 1) * rowBytes + i - bpp] : 0;
                    int p = 0;
                    switch (filter)
                    {
                        case 1: p = a; break;
                        case 2: p = b; break;
                        case 3: p = (a + b) >> 1; break;
                        case 4:
                        {
                            int pp = a + b - c, pa = Math.Abs(pp - a), pb = Math.Abs(pp - b), pc = Math.Abs(pp - c);
                            p = pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
                            break;
                        }
                    }
                    px[y * rowBytes + i] = (byte)(raw[y * (rowBytes + 1) + 1 + i] + p);
                }
            }
            byte[] rgba = new byte[width * height * 4];
            for (int i = 0; i < width * height; i++)
            {
                int s = i * bpp, d = i * 4;
                rgba[d] = px[s];
                rgba[d + 1] = bpp == 1 ? px[s] : px[s + 1];
                rgba[d + 2] = bpp == 1 ? px[s] : px[s + 2];
                rgba[d + 3] = bpp == 4 ? px[s + 3] : (byte)255;
            }
            return new RefImage(width, height, rgba);
        }
    }
}
