using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.PsHinter;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class PsHinterApiTests
    {
        private const string Type1Font = "TAMReview_10.pfa";
        private const string CffFont = "cid_cff_15.cff";

        [Fact]
        public void GarbageIsRejected()
        {
            int error;
            Assert.Null(PsFace.OpenType1(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, new PsHinterModule(), out error));
            Assert.NotEqual(0, error);
            Assert.Null(PsFace.OpenCff(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, new PsHinterModule(), out error));
            Assert.NotEqual(0, error);
        }

        [Fact]
        public void Type1FaceReportsGlyphsAndNames()
        {
            int error;
            PsFace face = PsHinterReferenceTests.Open(Type1Font, new PsHinterModule(), out error);
            Assert.Equal(0, error);
            Assert.False(face.IsCff);
            Assert.Equal(316, face.NumGlyphs);
            Assert.Equal(1000, face.Info.UnitsPerEM);
            Assert.Equal(".notdef", face.GetGlyphName(0));
            Assert.Equal(0, face.GetGlyphIndex(".notdef"));
        }

        [Fact]
        public void CffFaceIsCidKeyed()
        {
            int error;
            PsFace face = PsHinterReferenceTests.Open(CffFont, new PsHinterModule(), out error);
            Assert.Equal(0, error);
            Assert.True(face.IsCff);
            Assert.True(face.IsCidKeyed);
        }

        [Fact]
        public void HintingChangesOutlineButNotUnits()
        {
            int error;
            PsFace face = PsHinterReferenceTests.Open(Type1Font, new PsHinterModule(), out error);
            Assert.Equal(0, face.SetPixelSizes(11, 11));
            int g = face.GetGlyphIndex("a");
            Assert.True(g > 0);

            PsGlyph hinted, plain, raw;
            Assert.Equal(0, face.LoadGlyph(g, PsLoadFlags.NoAutohint, out hinted));
            Assert.Equal(0, face.LoadGlyph(g, PsLoadFlags.NoAutohint | PsLoadFlags.NoHinting, out plain));
            Assert.Equal(0, face.LoadGlyph(g, PsLoadFlags.NoAutohint | PsLoadFlags.NoScale, out raw));

            Assert.Equal(plain.Outline.NPoints, hinted.Outline.NPoints);
            Assert.Equal(raw.Outline.NPoints, hinted.Outline.NPoints);
            bool differs = false;
            for (int i = 0; i < plain.Outline.NPoints; i++)
                if (plain.Outline.Points[i].X != hinted.Outline.Points[i].X || plain.Outline.Points[i].Y != hinted.Outline.Points[i].Y)
                    differs = true;
            Assert.True(differs);
            Assert.True(hinted.Metrics.HoriAdvance > 0);
        }

        [Fact]
        public void NoRecurseIsNotImplemented()
        {
            int error;
            PsFace face = PsHinterReferenceTests.Open(Type1Font, new PsHinterModule(), out error);
            face.SetPixelSizes(16, 16);
            PsGlyph glyph;
            Assert.NotEqual(0, face.LoadGlyph(1, 0x400, out glyph));
        }

        [Fact]
        public void OutOfRangeGlyphFails()
        {
            int error;
            PsFace face = PsHinterReferenceTests.Open(Type1Font, new PsHinterModule(), out error);
            face.SetPixelSizes(16, 16);
            PsGlyph glyph;
            Assert.NotEqual(0, face.LoadGlyph(face.NumGlyphs, 0, out glyph));
        }
    }
}
