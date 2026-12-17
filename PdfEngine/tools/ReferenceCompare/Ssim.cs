// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>
    /// Mean structural similarity (Wang, Bovik, Sheikh, Simoncelli, "Image quality assessment: from error
    /// visibility to structural similarity", IEEE TIP 2004). For every window position (valid region only, no padding):
    ///   mu_x = sum w x, sigma_x^2 = sum w x^2 - mu_x^2, sigma_xy = sum w x y - mu_x mu_y
    ///   SSIM = (2 mu_x mu_y + C1)(2 sigma_xy + C2) / ((mu_x^2 + mu_y^2 + C1)(sigma_x^2 + sigma_y^2 + C2))
    /// with C1 = (0.01 L)^2, C2 = (0.03 L)^2, L = 255; the weights w are uniform (8 x 8) or Gaussian (11 x 11,
    /// sigma 1.5), normalised to sum 1. The 2D window is separable, so it is applied as two 1D passes.
    /// An image smaller than the window uses a uniform window of its smaller side.
    /// </summary>
    public static class Ssim
    {
        public const double K1 = 0.01, K2 = 0.03, L = 255.0, GaussianSigma = 1.5;

        public static double Compute(PixelImage a, PixelImage b, SsimWindow window)
        {
            if (a.Width != b.Width || a.Height != b.Height) throw new ArgumentException("The images differ in size.");
            return Compute(a.Luminance(), b.Luminance(), a.Width, a.Height, window);
        }

        public static double[] Kernel(SsimWindow window, int width, int height)
        {
            int size = window == SsimWindow.Gaussian11 ? 11 : 8;
            bool gaussian = window == SsimWindow.Gaussian11;
            int m = Math.Min(width, height);
            if (m < size) { size = m; gaussian = false; }
            var k = new double[size];
            double sum = 0;
            for (int i = 0; i < size; i++)
            {
                double d = i - (size - 1) / 2.0;
                k[i] = gaussian ? Math.Exp(-(d * d) / (2 * GaussianSigma * GaussianSigma)) : 1.0;
                sum += k[i];
            }
            for (int i = 0; i < size; i++) k[i] /= sum;
            return k;
        }

        public static double Compute(double[] x, double[] y, int width, int height, SsimWindow window)
        {
            if (width <= 0 || height <= 0) return 1.0;
            double[] k = Kernel(window, width, height);
            int ks = k.Length, nx = width - ks + 1, ny = height - ks + 1;
            double c1 = (K1 * L) * (K1 * L), c2 = (K2 * L) * (K2 * L);

            // Horizontal pass: weighted sums of x, y, x^2, y^2, xy for every row and valid column.
            var hx = new double[nx * height]; var hy = new double[nx * height];
            var hxx = new double[nx * height]; var hyy = new double[nx * height]; var hxy = new double[nx * height];
            for (int r = 0; r < height; r++)
            {
                int rowBase = r * width, outBase = r * nx;
                for (int ox = 0; ox < nx; ox++)
                {
                    double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0;
                    for (int j = 0; j < ks; j++)
                    {
                        double px = x[rowBase + ox + j], py = y[rowBase + ox + j], w = k[j];
                        sx += w * px; sy += w * py; sxx += w * px * px; syy += w * py * py; sxy += w * px * py;
                    }
                    hx[outBase + ox] = sx; hy[outBase + ox] = sy; hxx[outBase + ox] = sxx; hyy[outBase + ox] = syy; hxy[outBase + ox] = sxy;
                }
            }

            double total = 0;
            for (int oy = 0; oy < ny; oy++)
            {
                for (int ox = 0; ox < nx; ox++)
                {
                    double mx = 0, my = 0, exx = 0, eyy = 0, exy = 0;
                    for (int j = 0; j < ks; j++)
                    {
                        int i = (oy + j) * nx + ox; double w = k[j];
                        mx += w * hx[i]; my += w * hy[i]; exx += w * hxx[i]; eyy += w * hyy[i]; exy += w * hxy[i];
                    }
                    double vx = exx - mx * mx, vy = eyy - my * my, cxy = exy - mx * my;
                    total += ((2 * mx * my + c1) * (2 * cxy + c2)) / ((mx * mx + my * my + c1) * (vx + vy + c2));
                }
            }
            return total / ((double)nx * ny);
        }
    }
}
