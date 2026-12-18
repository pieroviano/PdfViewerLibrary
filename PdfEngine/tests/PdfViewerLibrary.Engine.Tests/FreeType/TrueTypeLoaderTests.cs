using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.TrueType;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class TrueTypeLoaderTests
    {
        private static TtFace Open(string pdf, string hash)
        {
            TtFace face;
            Assert.Equal(0, TtFace.Open(TtCorpusFonts.Get(pdf, hash), out face));
            return face;
        }

        private static TtFace Recursive() { return Open("recursiveCompositGlyf.pdf", "ef097807375d"); }

        [Fact]
        public void OpenRejectsNullAndGarbage()
        {
            TtFace face;
            Assert.Equal(FtErr.Invalid_Argument, TtFace.Open(null, out face));
            Assert.Equal(FtErr.Unknown_File_Format, TtFace.Open(new byte[0], out face));
            Assert.Equal(FtErr.Unknown_File_Format, TtFace.Open(new byte[200], out face));
            Assert.Null(face);
        }

        [Fact]
        public void LoadingWithoutASizeFailsUnlessNoScale()
        {
            TtFace face = Recursive();
            TtGlyph g;
            Assert.Equal(FtErr.Invalid_Size_Handle, face.LoadGlyph(1, FtLoad.Default, out g));
            Assert.Equal(0, face.LoadGlyph(1, FtLoad.NoScale, out g));
            Assert.Equal(4, g.Outline.NPoints);
            Assert.Equal(500, g.Outline.Points[1].X);
            Assert.Equal(700, g.Outline.Points[2].Y);
        }

        [Fact]
        public void InvalidGlyphIndexIsRejected()
        {
            TtFace face = Recursive();
            Assert.Equal(0, face.SetPixelSizes(16, 16));
            TtGlyph g;
            Assert.Equal(FtErr.Invalid_Argument, face.LoadGlyph(face.NumGlyphs, FtLoad.Default, out g));
            Assert.Equal(FtErr.Invalid_Argument, face.LoadGlyph(-1, FtLoad.Default, out g));
        }

        [Fact]
        public void HintedSimpleGlyphIsGridFittedAndHasFreeTypeMetrics()
        {
            TtFace face = Recursive();
            Assert.Equal(0, face.SetPixelSizes(16, 16));
            TtGlyph g;
            Assert.Equal(0, face.LoadGlyph(1, FtLoad.Default | FtLoad.NoBitmap, out g));
            Assert.Equal(FtGlyphFormat.Outline, g.Format);
            Assert.Equal(4, g.Outline.NPoints);
            Assert.Equal(1, g.Outline.NContours);
            Assert.Equal(250, g.Outline.Points[1].X);
            Assert.Equal(350, g.Outline.Points[2].Y);
            Assert.Equal(256, g.Metrics.Width);
            Assert.Equal(384, g.Metrics.Height);
            Assert.Equal(320, g.AdvanceX);
        }

        [Fact]
        public void CompositeIsKeptAsSubglyphsWithNoRecurse()
        {
            TtFace face = Recursive();
            Assert.Equal(0, face.SetPixelSizes(16, 16));
            TtGlyph g;
            Assert.Equal(0, face.LoadGlyph(2, FtLoad.NoRecurse, out g));
            Assert.Equal(FtGlyphFormat.Composite, g.Format);
            Assert.Equal(2, g.SubGlyphs.Length);
            Assert.Equal(1, g.SubGlyphs[0].Index);
            Assert.Equal(35, g.SubGlyphs[0].Flags);
            Assert.Equal(2, g.SubGlyphs[1].Index);
            Assert.Equal(65536, g.SubGlyphs[1].Transform.Xx);
        }

        [Fact]
        public void SelfReferencingCompositeIsInvalid()
        {
            TtFace face = Recursive();
            Assert.Equal(0, face.SetPixelSizes(16, 16));
            TtGlyph g;
            Assert.Equal(FtErr.Invalid_Composite, face.LoadGlyph(2, FtLoad.Default, out g));
        }

        [Fact]
        public void ProgramAndTrickyFlags()
        {
            TtFace plain = Open("pr12564.pdf", "00019b039a1d");
            Assert.True(plain.HasFpgm && plain.HasPrep && plain.HasProgram);
            Assert.False(plain.IsTricky);
            Assert.Equal(75, plain.NumGlyphs);
            Assert.Equal(2048, plain.UnitsPerEm);

            TtFace noProgram = Open("issue20504.pdf", "0a6b9e6402a0");
            Assert.False(noProgram.HasFpgm);
            Assert.False(noProgram.HasPrep);
            Assert.True(noProgram.IsTricky);
            Assert.Equal(9, noProgram.NumGlyphs);
        }

        [Fact]
        public void HintingChangesOutlinesOfAProgrammedFontButNoHintingDoesNot()
        {
            TtFace face = Open("pr12564.pdf", "00019b039a1d");
            Assert.Equal(0, face.SetPixelSizes(11, 11));
            TtGlyph hinted, raw, rawAgain;
            Assert.Equal(0, face.LoadGlyph(10, FtLoad.Default | FtLoad.NoBitmap, out hinted));
            Assert.Equal(0, face.LoadGlyph(10, FtLoad.NoHinting | FtLoad.NoBitmap, out raw));
            Assert.Equal(0, face.LoadGlyph(10, FtLoad.NoHinting | FtLoad.NoBitmap, out rawAgain));
            Assert.Equal(raw.Outline.NPoints, hinted.Outline.NPoints);
            bool differs = false;
            for (int i = 0; i < raw.Outline.NPoints; i++)
            {
                Assert.Equal(raw.Outline.Points[i].X, rawAgain.Outline.Points[i].X);
                Assert.Equal(raw.Outline.Points[i].Y, rawAgain.Outline.Points[i].Y);
                if (raw.Outline.Points[i].X != hinted.Outline.Points[i].X || raw.Outline.Points[i].Y != hinted.Outline.Points[i].Y) differs = true;
            }
            Assert.True(differs);
        }

        [Fact]
        public void FractionalCharSizeOnAFontWithEmbeddedStrikesUsesTheStrikeScale()
        {
            // annotation-link-text-popup.pdf font has EBLC strikes; FreeType (real run, char size 8*64+23 at 100 dpi) gives 12 ppem, xscale 24576, height 960; the scalable path would give 23776 / 896.
            TtFace face = Open("annotation-link-text-popup.pdf", "036298cce4af");
            Assert.Equal(0, face.SetCharSize(0, 8 * 64 + 23, 100, 100));
            Assert.Equal(24576, face.SizeMetrics.XScale);
            Assert.Equal(960, face.SizeMetrics.Height);
            Assert.Equal(12, face.SizeMetrics.XPpem);
        }

        [Fact]
        public void PixelSizesAreRescaledForEachRequest()
        {
            TtFace face = Open("pr12564.pdf", "00019b039a1d");
            Assert.Equal(0, face.SetPixelSizes(12, 12));
            Assert.Equal(12, face.SizeMetrics.XPpem);
            Assert.Equal(24576, face.SizeMetrics.XScale);
            Assert.Equal(0, face.SetPixelSizes(24, 24));
            Assert.Equal(24, face.SizeMetrics.YPpem);
        }
    }
}
