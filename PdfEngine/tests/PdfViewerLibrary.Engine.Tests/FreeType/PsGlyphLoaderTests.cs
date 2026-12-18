using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.PsHinter;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    // FT_GlyphLoader_CheckPoints limits (FreeType 2.4.3 src/base/ftgloadr.c): outlines are capped at SHRT_MAX.
    public class PsGlyphLoaderTests
    {
        [Fact]
        public void AcceptsUpToLimit()
        {
            var l = new PsGlyphLoader();
            Assert.Equal(FtErr.Ok, l.CheckPoints(32760, 0));
            Assert.Equal(FtErr.Ok, l.CheckPoints(0, 32764));
        }

        [Fact]
        public void PaddedPointCountOverLimitIsRejected()
        {
            var l = new PsGlyphLoader();
            Assert.Equal(FtErr.Ok, l.CheckPoints(32760, 0));
            // 32768 after padding to a multiple of 8
            Assert.Equal(FtErr.Array_Too_Large, l.CheckPoints(32761, 0));
            Assert.Equal(FtErr.Array_Too_Large, l.CheckPoints(100000, 0));
        }

        [Fact]
        public void PaddedContourCountOverLimitIsRejected()
        {
            var l = new PsGlyphLoader();
            Assert.Equal(FtErr.Array_Too_Large, l.CheckPoints(0, 32765));
            Assert.Equal(FtErr.Ok, l.CheckPoints(0, 32764));
        }

        [Fact]
        public void HostileGrowthStopsInsteadOfWrapping()
        {
            var l = new PsGlyphLoader();
            int error = 0;
            for (int i = 0; i < 100000 && error == 0; i++)
            {
                error = l.AddContour();
                if (error == 0) error = l.CheckPoints(1, 0);
                if (error == 0) { l.AddPointFixed(0, 0, true); }
            }
            Assert.Equal(FtErr.Array_Too_Large, error);
            Assert.True(l.CurPoints <= 32767);
            Assert.True(l.CurContours <= 32767);
        }
    }
}
