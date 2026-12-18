// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;

namespace PdfEngine.ReferenceCompare
{
    public sealed class ImageCompareResult
    {
        public bool SizeMatches { get; set; }
        public int ReferenceWidth { get; set; }
        public int ReferenceHeight { get; set; }
        public int ActualWidth { get; set; }
        public int ActualHeight { get; set; }
        public long Pixels { get; set; }
        public long OverTolerancePixels { get; set; }
        public double OverTolerancePercent { get; set; }
        public int MaxChannelDifference { get; set; }
        public double MeanChannelDifference { get; set; }
        /// <summary>NaN when the sizes differ.</summary>
        public double Ssim { get; set; }
        public bool Passed { get; set; }
        public string Reason { get; set; }
    }

    /// <summary>Image rules of ACCEPTANCE.md: equal size, per-pixel tolerance, percentage over tolerance, SSIM.</summary>
    public static class ImageComparer
    {
        public static ImageCompareResult Compare(PixelImage reference, PixelImage actual, ComparisonOptions options)
        {
            var r = new ImageCompareResult
            {
                ReferenceWidth = reference.Width, ReferenceHeight = reference.Height,
                ActualWidth = actual.Width, ActualHeight = actual.Height,
                Ssim = double.NaN
            };
            if (reference.Width != actual.Width || reference.Height != actual.Height)
            {
                r.SizeMatches = false;
                r.Reason = string.Format("size {0}x{1} differs from the reference {2}x{3}",
                    actual.Width, actual.Height, reference.Width, reference.Height);
                return r;
            }
            r.SizeMatches = true;
            r.Pixels = (long)reference.Width * reference.Height;

            byte[] a = reference.Rgb, b = actual.Rgb;
            long over = 0, sum = 0; int max = 0;
            for (int i = 0; i < a.Length; i += 3)
            {
                int d0 = Math.Abs(a[i] - b[i]), d1 = Math.Abs(a[i + 1] - b[i + 1]), d2 = Math.Abs(a[i + 2] - b[i + 2]);
                int m = Math.Max(d0, Math.Max(d1, d2));
                sum += d0 + d1 + d2;
                if (m > max) max = m;
                if (m > options.PixelTolerance) over++;
            }
            r.OverTolerancePixels = over;
            r.OverTolerancePercent = r.Pixels == 0 ? 0 : 100.0 * over / r.Pixels;
            r.MaxChannelDifference = max;
            r.MeanChannelDifference = a.Length == 0 ? 0 : (double)sum / a.Length;
            r.Ssim = max == 0 ? 1.0 : Ssim.Compute(reference, actual, options.SsimWindow);

            bool pixelsOk = r.OverTolerancePercent <= options.MaxOverTolerancePercent;
            bool ssimOk = r.Ssim >= options.MinSsim;
            r.Passed = pixelsOk && ssimOk;
            if (!r.Passed)
            {
                var why = new System.Collections.Generic.List<string>();
                if (!pixelsOk) why.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0:0.###}% of the pixels over tolerance (max {1}%)", r.OverTolerancePercent, options.MaxOverTolerancePercent));
                if (!ssimOk) why.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "SSIM {0:0.0000} below {1}", r.Ssim, options.MinSsim));
                r.Reason = string.Join("; ", why.ToArray());
            }
            return r;
        }

        /// <summary>
        /// Diff image: pixels over tolerance in red, the others as a faded grayscale copy of the reference.
        /// Returns null when the sizes differ.
        /// </summary>
        public static PixelImage CreateDiffImage(PixelImage reference, PixelImage actual, int pixelTolerance)
        {
            if (reference.Width != actual.Width || reference.Height != actual.Height) return null;
            var d = new PixelImage(reference.Width, reference.Height);
            byte[] a = reference.Rgb, b = actual.Rgb, o = d.Rgb;
            for (int i = 0; i < a.Length; i += 3)
            {
                int m = Math.Max(Math.Abs(a[i] - b[i]), Math.Max(Math.Abs(a[i + 1] - b[i + 1]), Math.Abs(a[i + 2] - b[i + 2])));
                if (m > pixelTolerance) { o[i] = 255; o[i + 1] = 0; o[i + 2] = 0; }
                else
                {
                    int lum = (int)(0.299 * a[i] + 0.587 * a[i + 1] + 0.114 * a[i + 2]);
                    byte v = (byte)(255 - (255 - lum) / 3);
                    o[i] = v; o[i + 1] = v; o[i + 2] = v;
                }
            }
            return d;
        }

        /// <summary>Pixel size a render must have: round(points * dpi / 72), swapped for rotation 90/270.</summary>
        public static void ExpectedPixelSize(double widthPoints, double heightPoints, int rotation, int dpi, out int width, out int height)
        {
            width = (int)Math.Round(widthPoints * dpi / 72.0, MidpointRounding.AwayFromZero);
            height = (int)Math.Round(heightPoints * dpi / 72.0, MidpointRounding.AwayFromZero);
            int r = ((rotation % 360) + 360) % 360;
            if (r == 90 || r == 270) { int t = width; width = height; height = t; }
        }
    }
}
