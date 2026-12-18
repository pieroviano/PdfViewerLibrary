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
    }
}
