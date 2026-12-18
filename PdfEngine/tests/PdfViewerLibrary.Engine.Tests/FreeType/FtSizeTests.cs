// Tests for the ftobjs.c size computations (FT_Request_Metrics, FT_Set_Char_Size, FT_Set_Pixel_Sizes), values worked out by hand.
using PdfViewerLibrary.Engine.FreeType;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class FtSizeTests
    {
        private static FtFaceInfo Face2048()
        {
            return new FtFaceInfo { UnitsPerEM = 2048, Ascender = 1900, Descender = -500, Height = 2400, MaxAdvanceWidth = 2200,
                BBox = new FtBBox { XMin = -100, YMin = -500, XMax = 2100, YMax = 1900 } };
        }

        [Fact]
        public void TwelvePointAt72DpiOnA2048UnitFace()
        {
            FtFaceInfo face = Face2048();
            FtSizeMetrics m;
            Assert.Equal(FtErr.Ok, FtSize.FT_Set_Char_Size(ref face, 12 * 64, 12 * 64, 72, 72, out m));
            // scaled = (768*72 + 36) / 72 = 768; scale = DivFix(768, 2048) = (768 << 16 + 1024) / 2048 = 24576.
            Assert.Equal(24576, m.XScale);
            Assert.Equal(24576, m.YScale);
            Assert.Equal(12, m.XPpem);
            Assert.Equal(12, m.YPpem);
            Assert.Equal(768, m.Ascender);   // ceil(713) to the pixel
            Assert.Equal(-192, m.Descender); // floor(-188)
            Assert.Equal(896, m.Height);     // round(900)
            Assert.Equal(FtConst.PixRound(FtCalc.FT_MulFix(2200, 24576)), m.MaxAdvance);
        }

        [Fact]
        public void PixelSizesAndAThousandUnitFace()
        {
            var face = new FtFaceInfo { UnitsPerEM = 1000, Ascender = 800, Descender = -200, Height = 1000, MaxAdvanceWidth = 1000 };
            FtSizeMetrics m;
            Assert.Equal(FtErr.Ok, FtSize.FT_Set_Pixel_Sizes(ref face, 12, 0, out m));
            Assert.Equal(50332, m.XScale);   // (768 << 16 + 500) / 1000
            Assert.Equal(m.XScale, m.YScale);
            Assert.Equal(12, m.XPpem);
        }

        [Fact]
        public void CharSizeDefaultsAndClamps()
        {
            FtFaceInfo face = Face2048();
            FtSizeMetrics a, b, c;
            FtSize.FT_Set_Char_Size(ref face, 10 * 64, 0, 0, 72, out a);   // height copies width, hres copies vres
            FtSize.FT_Set_Char_Size(ref face, 10 * 64, 10 * 64, 72, 72, out b);
            Assert.Equal(b.XScale, a.XScale);
            Assert.Equal(b.YScale, a.YScale);
            FtSize.FT_Set_Char_Size(ref face, 5, 5, 72, 72, out c);        // below 1 px: clamped to 1 ppem
            Assert.Equal(1, c.XPpem);
            FtSize.FT_Set_Char_Size(ref face, 10 * 64, 10 * 64, 0, 0, out c); // resolution 0: 72 dpi
            Assert.Equal(b.XScale, c.XScale);
        }

        [Fact]
        public void HigherResolutionScalesTheRequest()
        {
            FtFaceInfo face = Face2048();
            FtSizeMetrics m;
            // 12 pt at 144 dpi = 24 px: (768*144 + 36) / 72 = 1536.
            FtSize.FT_Set_Char_Size(ref face, 12 * 64, 12 * 64, 144, 144, out m);
            Assert.Equal(24, m.XPpem);
            Assert.Equal(FtCalc.FT_DivFix(1536, 2048), m.XScale);
        }

        [Fact]
        public void RequestTypesAndErrors()
        {
            FtFaceInfo face = Face2048();
            FtSizeMetrics m;
            var req = new FtSizeRequest { Type = FtSizeRequestType.Scales, Width = 0x4000, Height = 0 };
            Assert.Equal(FtErr.Ok, FtSize.FT_Request_Size(ref face, req, out m));
            Assert.Equal(0x4000, m.XScale);
            Assert.Equal(0x4000, m.YScale);
            Assert.Equal(FtCalc.FT_MulFix(2048, 0x4000) + 32 >> 6, m.XPpem);

            req = new FtSizeRequest { Type = FtSizeRequestType.RealDim, Width = 0, Height = 20 * 64 };
            Assert.Equal(FtErr.Ok, FtSize.FT_Request_Size(ref face, req, out m));
            Assert.Equal(FtCalc.FT_DivFix(20 * 64, 2400), m.XScale);

            Assert.Equal(FtErr.Invalid_Argument, FtSize.FT_Request_Size(ref face, new FtSizeRequest { Type = FtSizeRequestType.Max }, out m));
            Assert.Equal(FtErr.Invalid_Argument, FtSize.FT_Request_Size(ref face, new FtSizeRequest { Width = -1 }, out m));
        }
    }
}
