using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Paint
{
    internal static class PaintTestUtil
    {
        public const uint White = 0xFFFFFFFF;

        public static DibBitmap Bitmap(int w, int h, FxDibFormat format, uint argb)
        {
            var bmp = new DibBitmap();
            Xunit.Assert.True(bmp.Create(w, h, format));
            bmp.Clear(argb);
            return bmp;
        }

        public static uint Px(DibBase bmp, int x, int y)
        {
            int o;
            byte[] row = bmp.GetScanline(y, out o);
            int bpp = bmp.Bpp / 8;
            o += x * bpp;
            if (bpp == 1)
            {
                return (uint)(row[o] << 24);
            }
            uint a = bpp == 4 && bmp.Format == FxDibFormat.Bgra ? row[o + 3] : 255u;
            return (a << 24) | ((uint)row[o + 2] << 16) | ((uint)row[o + 1] << 8) | row[o];
        }

        public static void Set(DibBitmap bmp, int x, int y, uint argb)
        {
            int o;
            byte[] row = bmp.GetScanline(y, out o);
            o += x * 4;
            row[o] = (byte)argb;
            row[o + 1] = (byte)(argb >> 8);
            row[o + 2] = (byte)(argb >> 16);
            row[o + 3] = (byte)(argb >> 24);
        }

        public static AggClipRgn Clip(DibBitmap target)
        {
            return new AggClipRgn(target.Width, target.Height);
        }

        public static void AssertPx(uint expected, uint actual, int tolerance, string what)
        {
            for (int shift = 0; shift <= 24; shift += 8)
            {
                int e = (int)((expected >> shift) & 0xff), a = (int)((actual >> shift) & 0xff);
                Xunit.Assert.True(System.Math.Abs(e - a) <= tolerance,
                    what + ": expected " + expected.ToString("X8") + " got " + actual.ToString("X8"));
            }
        }
    }
}
