using System;
using System.Drawing;

namespace PdfViewerLibrary.Test
{
    internal static class ImageAssert
    {
        /// <summary>Counts pixels inside <paramref name="area" /> whose brightness is below 50%.</summary>
        public static int CountDarkPixels(Bitmap bitmap, Rectangle area)
        {
            area.Intersect(new Rectangle(Point.Empty, bitmap.Size));
            var count = 0;
            for (var y = area.Top; y < area.Bottom; y++)
            {
                for (var x = area.Left; x < area.Right; x++)
                {
                    if (bitmap.GetPixel(x, y).GetBrightness() < 0.5f)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>True when every pixel of <paramref name="area" /> is within a small tolerance of <paramref name="expected" />.</summary>
        public static bool IsUniform(Bitmap bitmap, Rectangle area, Color expected)
        {
            for (var y = area.Top; y < area.Bottom; y++)
            {
                for (var x = area.Left; x < area.Right; x++)
                {
                    var actual = bitmap.GetPixel(x, y);
                    if (Math.Abs(actual.R - expected.R) > 8 || Math.Abs(actual.G - expected.G) > 8 ||
                        Math.Abs(actual.B - expected.B) > 8)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
