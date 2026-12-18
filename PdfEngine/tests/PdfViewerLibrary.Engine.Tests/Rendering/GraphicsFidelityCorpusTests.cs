// Corpus gates of the graphics fidelity fixes: exact pixels of corpus pages rendered through the whole pipeline.
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class GraphicsFidelityCorpusTests
    {
        private static DibBitmap Render(string file)
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf(file), null);
            return PageRenderer.Render(pdf, 0, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
        }

        [Fact]
        public void KnockoutSMask_OverlapShowsTheBlueAtHalfOpacityOverTheBackdrop()
        {
            DibBitmap bmp = Render("knockout_smask.pdf");
            Assert.Equal(200, bmp.Width);
            Assert.Equal(160, bmp.Height);
            Assert.Equal(K.Red, K.Cell(bmp, 40, 70));
            // Blue (luminosity mask 0.5) knocks the red out in the overlap 70..120, and right of it.
            Assert.True(K.Near(0xFF8080FF, K.Cell(bmp, 95, 70), 3), K.Cell(bmp, 95, 70).ToString("x"));
            Assert.True(K.Near(0xFF8080FF, K.Cell(bmp, 150, 70), 3), K.Cell(bmp, 150, 70).ToString("x"));
            Assert.Equal(K.White, K.Cell(bmp, 10, 70));
        }

        [Fact]
        public void JpxSubsampling_GrayImageRunsAcrossTheWholeImageWidth()
        {
            // Image C (gray, subsampled component) is a horizontal gradient from dark to white over 100 points at (10, 10).
            DibBitmap bmp = Render("jpx_subsampling.pdf");
            int dark = K.Channel(K.Cell(bmp, 14, 50), 0), mid = K.Channel(K.Cell(bmp, 60, 50), 0), light = K.Channel(K.Cell(bmp, 105, 50), 0);
            Assert.True(dark < 60, "dark " + dark);
            Assert.InRange(mid, 100, 180);
            Assert.True(light > 220, "light " + light);
            // Every row of the image is the same (a pure horizontal gradient).
            Assert.Equal(K.Cell(bmp, 60, 20), K.Cell(bmp, 60, 90));
        }

        private static int Gray(DibBitmap b, int x, int y) { return K.Channel(K.Cell(b, x, y), 0); }

        [Fact]
        public void TilingShadingCtm_CellsMatchAndFollowTheShadingFunction()
        {
            DibBitmap bmp = Render("tiling_shading_ctm.pdf");
            int w = bmp.Width, h = bmp.Height;
            Assert.True(w >= 100 && h >= 100);
            // Smooth: neighbouring pixels differ little (no fine checkerboard) and the page is not blank.
            int min = 255, max = 0, maxStep = 0;
            for (int x = 0; x < 100; x++)
            {
                int g = Gray(bmp, x, 30);
                if (g < min) min = g;
                if (g > max) max = g;
                if (x > 0) maxStep = System.Math.Max(maxStep, System.Math.Abs(g - Gray(bmp, x - 1, 30)));
            }
            Assert.True(max - min > 100, "range " + (max - min));
            Assert.True(maxStep < 60, "step " + maxStep);
            // Quarter points of each of the three cells (pattern, form, sh) follow sin(720x)*sin(720y)*0.5+0.5 (degrees).
            for (int px = 12; px < 300; px += 25)
            {
                for (int py = 12; py < 100; py += 25)
                {
                    double u = ((px % 100) + 0.5) / 100.0, v = (py + 0.5) / 100.0;
                    double expected = System.Math.Sin(720 * u * System.Math.PI / 180) * System.Math.Sin(720 * v * System.Math.PI / 180) * 0.5 + 0.5;
                    int a = Gray(bmp, px, py);
                    Assert.True(System.Math.Abs(a - expected * 255) < 30,
                        px + "," + py + " got " + a + " expected " + (expected * 255));
                }
            }
        }

        [Fact]
        public void FunctionBasedShadings_PageIsNotBlank()
        {
            DibBitmap bmp = Render("perf_shadings_function_based.pdf");
            Assert.True(CountNonWhite(bmp) > bmp.Width * bmp.Height / 20);
        }

        [Fact]
        public void RecursiveCompositeGlyf_RendersWithoutCoveringThePage()
        {
            DibBitmap bmp = Render("recursiveCompositGlyf.pdf");
            int n = CountNonWhite(bmp);
            Assert.True(n < bmp.Width * bmp.Height * 0.9, "non-white " + n);
        }

        private static int CountNonWhite(DibBitmap bmp)
        {
            int n = 0;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (K.Cell(bmp, x, y) != K.White) n++;
            return n;
        }
    }
}
