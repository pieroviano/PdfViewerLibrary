// Corpus gates of the transparency files whose reference (the native engine) is wrong: soft masks, knockout groups, alpha
// shadings and the non-separable blend modes. The expected pixels follow the PDF specification (and pdf.js / PDFium), see
// the "Transparency" subsection of ACCEPTANCE.md.
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class TransparencyCorpusTests
    {
        private static DibBitmap Render(string file)
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf(file), null);
            return PageRenderer.Render(pdf, 0, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
        }

        private static void AssertNear(DibBitmap bmp, int x, int y, int r, int g, int b, int tolerance)
        {
            uint c = Px.Get(bmp, x, y);
            string msg = string.Format("({0},{1}) = {2:x8}, expected ({3},{4},{5})", x, y, c, r, g, b);
            Assert.True(System.Math.Abs(K.Channel(c, 16) - r) <= tolerance, msg);
            Assert.True(System.Math.Abs(K.Channel(c, 8) - g) <= tolerance, msg);
            Assert.True(System.Math.Abs(K.Channel(c, 0) - b) <= tolerance, msg);
        }

        [Fact]
        public void SoftMasks_LuminosityRadialMaskFadesThePhotoToTheWhitePage()
        {
            // Cell 2 (x 102..201): the radial mask is 1 at the centre and 0 at the radius 50; the photo shows only inside.
            DibBitmap bmp = Render("perf_transparency_soft_masks.pdf");
            Assert.Equal(612, bmp.Width);
            Assert.Equal(792, bmp.Height);
            AssertNear(bmp, 152, 50, 157, 134, 129, 6);
            AssertNear(bmp, 104, 3, 255, 255, 255, 0);
            AssertNear(bmp, 152, 3, 243, 245, 251, 6);
            // The alpha mask of cell 1 (text "MASK TEXT") leaves the rest of the cell white.
            AssertNear(bmp, 8, 3, 255, 255, 255, 0);
            AssertNear(bmp, 40, 12, 255, 255, 255, 0);
        }

        [Fact]
        public void BlendModes_SaturationOfTheBlueBackdropStaysBlue()
        {
            // One Saturation shape (0.03, 0.73, 0.37) at alpha 0.85 over the photo pixel (133,136,206): the spec result
            // SetLum(SetSat(back, Sat(src)), Lum(back)) = (124,130,255) mixed at 0.85 gives (125,131,248). The reference
            // draws a cyan (26,191,203).
            DibBitmap bmp = Render("perf_transparency_blend_modes.pdf");
            AssertNear(bmp, 200, 20, 125, 131, 248, 4);
        }

        [Fact]
        public void BlendMode_AlphaShadingIsDrawnWithTheFillAlpha()
        {
            // The red to blue gradient (ca 0.5) over the white page: the left edge is (255,128,128), the right edge (128,128,223).
            DibBitmap bmp = Render("alphatrans.pdf");
            AssertNear(bmp, 290, 150, 251, 128, 130, 6);
            AssertNear(bmp, 500, 150, 133, 128, 223, 6);
        }

        [Fact]
        public void LuminositySoftMaskInATilingPattern_OrangeFadesToWhiteInTheCentre()
        {
            // issue8565: the radial luminosity mask is 0 in the centre (white page) and 1 at the radius 200 (orange).
            DibBitmap bmp = Render("issue8565.pdf");
            AssertNear(bmp, 200, 200, 255, 254, 254, 3);
            AssertNear(bmp, 5, 5, 255, 165, 0, 3);
            AssertNear(bmp, 100, 200, 255, 210, 128, 6);
        }

        [Fact]
        public void KnockoutGroups_ShapesDoNotAccumulateTheirAlpha()
        {
            // The reference ignores /K and accumulates the star alphas; the knockout result is the paler/less mixed one pinned here.
            DibBitmap bmp = Render("perf_transparency_groups.pdf");
            AssertNear(bmp, 5, 5, 230, 217, 178, 1);
            AssertNear(bmp, 80, 230, 168, 145, 189, 6);
            AssertNear(bmp, 540, 70, 163, 134, 130, 6);
        }
    }
}
