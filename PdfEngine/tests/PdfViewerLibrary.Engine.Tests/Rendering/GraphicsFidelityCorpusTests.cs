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

        [Fact]
        public void RecursiveCompositeGlyf_ClipsTheRedFillToElevenGlyphBoxes()
        {
            // Every code maps to glyph 2, a composite that includes itself (FreeType: Invalid_Composite, so the hinted
            // loader fails and the outline fallback draws the box of glyph 1 at the recursion limit). "hello world" is
            // set at 70 pt in clip mode (7 Tr) from (50, 400): 11 boxes 17 x 24 pt (500 x 700 of 2048 units), pitch 42 pt, then a page-wide red fill.
            // The reference (native engine) ignores the clip and fills the whole page red (known native defect, see
            // ACCEPTANCE.md); PDFium would clip everything away.
            DibBitmap bmp = Render("recursiveCompositGlyf.pdf");
            for (int i = 0; i < 11; i++)
            {
                int x0 = 50 + 42 * i;
                Assert.Equal(K.Red, K.Cell(bmp, x0 + 8, 412));
                Assert.Equal(K.White, K.Cell(bmp, x0 + 30, 412));
                Assert.Equal(K.White, K.Cell(bmp, x0 + 8, 426));
                Assert.Equal(K.White, K.Cell(bmp, x0 + 8, 398));
            }
            Assert.Equal(K.White, K.Cell(bmp, 10, 10));
            Assert.Equal(K.White, K.Cell(bmp, 600, 780));
            int n = bmp.Width * bmp.Height - CountNot(bmp, K.Red);
            Assert.InRange(n, 11 * 16 * 23, 11 * 18 * 25);
        }

        private static int CountNot(DibBitmap bmp, uint color)
        {
            int n = 0;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (K.Cell(bmp, x, y) != color) n++;
            return n;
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
