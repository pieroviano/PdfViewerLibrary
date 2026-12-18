using System;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Export;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    /// <summary>The PostScript export over corpus files: DSC structure, page ranges, syntax and vector or raster choice.</summary>
    public class PsDocumentWriterTests
    {
        private static byte[] Export(string pdf, int first, int last, out PsExportResult result, PsExportOptions options = null)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(pdf));
            using (MemoryStream output = new MemoryStream())
            {
                result = PsDocumentWriter.Write(file, output, first, last, options);
                return output.ToArray();
            }
        }

        [Theory]
        [InlineData("tracemonkey.pdf", 1, 2)]
        [InlineData("rotation.pdf", 1, 1)]
        [InlineData("basicapi.pdf", 1, 3)]
        [InlineData("images.pdf", 1, 1)]
        [InlineData("colorkeymask.pdf", 1, 1)]
        [InlineData("file_url_link.pdf", 1, 1)]
        public void Write_ProducesWellFormedPostScript(string pdf, int first, int last)
        {
            PsExportResult result;
            byte[] data = Export(pdf, first, last, out result);

            PsSyntaxChecker checker = PsSyntaxChecker.Check(data);
            Assert.Empty(checker.Errors);
            Assert.Equal(last - first + 1, result.PagesWritten);
            Assert.Equal(result.PagesWritten, checker.ShowPageCount);
            Assert.Equal(result.PagesWritten, checker.DeclaredPages);
        }

        [Fact]
        public void Write_HeaderCarriesTheDocumentInformationAndTheMedia()
        {
            PsExportResult result;
            string text = Encoding.ASCII.GetString(Export("alphatrans.pdf", 1, 1, out result));
            string[] lines = text.Split('\n');
            Assert.Equal("%!PS-Adobe-3.0", lines[0]);
            Assert.Equal("%%Creator: TCPDF", lines[1]);
            Assert.Equal("%%Title: Alpha Transparency Test", lines[2]);
            Assert.Equal("%%LanguageLevel: 2", lines[3]);
            Assert.Equal("%%DocumentMedia: plain 595 842 0 () ()", lines[4]);
            Assert.Equal("%%BoundingBox: 0 0 596 842", lines[5]);
            Assert.Equal("%%Pages: 1", lines[6]);
            Assert.Equal("%%EndComments", lines[7]);
            Assert.Contains("/PageSize [595 842]", text);
            Assert.Contains("%%Page: 1 1\n", text);
        }

        [Fact]
        public void Write_TransparencyForcesTheRasterFallbackOfThatPage()
        {
            PsExportResult result;
            byte[] data = Export("alphatrans.pdf", 1, 1, out result);
            Assert.Equal(new[] { 1 }, result.RasterPages.ToArray());
            Assert.Contains("fill alpha", result.Errors[0]);
            Assert.Equal(1, PsSyntaxChecker.Check(data).ImageCount);
        }

        [Fact]
        public void Write_TextPagesAreVectorWithType3GlyphsAndNoImages()
        {
            PsExportResult result;
            byte[] data = Export("tracemonkey.pdf", 1, 1, out result);
            string text = Encoding.ASCII.GetString(data);
            Assert.Empty(result.RasterPages);
            Assert.Equal(0, PsSyntaxChecker.Check(data).ImageCount);
            Assert.Contains("/FontType 3 def", text);
            Assert.Contains("%%BoundingBox: 0 0 612 792", text);
            Assert.True(text.Split(new[] { "Tj\n" }, StringSplitOptions.None).Length > 500, "the page shows hundreds of glyphs");
        }

        [Fact]
        public void Write_RangeIsClampedAndAnEmptyRangeWritesNothing()
        {
            PsExportResult result;
            byte[] data = Export("tracemonkey.pdf", 0, 99, out result);
            Assert.Equal(14, result.PagesWritten);
            Assert.Contains("%%Pages: 14", Encoding.ASCII.GetString(data));

            data = Export("tracemonkey.pdf", 3, 2, out result);
            Assert.Empty(data);
            Assert.Equal(0, result.PagesWritten);
        }

        [Fact]
        public void Write_PageRangeSelectsThePages()
        {
            PsExportResult result;
            string two = Encoding.ASCII.GetString(Export("tracemonkey.pdf", 2, 3, out result));
            Assert.Equal(2, result.PagesWritten);
            Assert.Contains("%%Pages: 2", two);
            Assert.Contains("%%Page: 2 2", two);
            Assert.DoesNotContain("%%Page: 3 3", two);
        }

        [Fact]
        public void Write_RotatedPagesSwapThePaperSize()
        {
            PsExportResult result;
            string text = Encoding.ASCII.GetString(Export("rotation.pdf", 1, 1, out result));
            // rotation.pdf: page 1 is /Rotate 90 of a landscape or portrait box; the media is the displayed size.
            Assert.Matches(@"%%DocumentMedia: plain \d+ \d+ 0 \(\) \(\)", text);
            PdfFile file = PdfFile.Open(Corpus.ReadPdf("rotation.pdf"));
            var page = file.Catalog.GetPage(0);
            double w = page.View[2] - page.View[0], h = page.View[3] - page.View[1];
            if (page.Rotate == 90 || page.Rotate == 270) { double t = w; w = h; h = t; }
            Assert.Contains("/PageSize [" + Math.Round(w) + " " + Math.Round(h) + "]", text);
        }

        [Fact]
        public void Write_ImagesAreWrittenAsAscii85ColorImages()
        {
            PsExportResult result;
            byte[] data = Export("colorkeymask.pdf", 1, 1, out result);
            string text = Encoding.ASCII.GetString(data);
            Assert.Contains("currentfile/ASCII85Decode filter", text);
            Assert.True(PsSyntaxChecker.Check(data).ImageCount >= 1);
        }

        [Fact]
        public void Write_Level3UsesFlateForLargeImages()
        {
            PsExportResult result;
            PsExportOptions options = new PsExportOptions { Level = PsRenderingLevel.Level3, ForceRaster = true };
            byte[] data = Export("tracemonkey.pdf", 1, 1, out result, options);
            string text = Encoding.ASCII.GetString(data);
            Assert.Contains("%%LanguageLevel: 3", text);
            Assert.Contains("/FlateDecode filter", text);
            Assert.Empty(PsSyntaxChecker.Check(data).Errors);
        }

        [Fact]
        public void Write_RasterFallbackEmbedsTheRenderedPageAsJpeg()
        {
            PsExportResult result;
            byte[] data = Export("alphatrans.pdf", 1, 1, out result);
            string text = Encoding.ASCII.GetString(data);
            int marker = text.IndexOf("/DCTDecode filter false 3 colorimage\n", StringComparison.Ordinal);
            Assert.True(marker > 0);
            int start = marker + "/DCTDecode filter false 3 colorimage\n".Length;
            int end = text.IndexOf("~>", start, StringComparison.Ordinal);
            byte[] jpeg = Decode85(text.Substring(start, end - start));
            using (System.Drawing.Bitmap decoded = new System.Drawing.Bitmap(new MemoryStream(jpeg)))
            {
                // 595.28 x 841.89 points at 150 dpi.
                Assert.InRange(decoded.Width, 1240, 1242);
                Assert.InRange(decoded.Height, 1753, 1755);
                // The page is a white sheet with coloured shapes and text: some white, some colour.
                int white = 0, coloured = 0, total = 0;
                for (int y = 0; y < decoded.Height; y += 7)
                {
                    for (int x = 0; x < decoded.Width; x += 7)
                    {
                        System.Drawing.Color c = decoded.GetPixel(x, y);
                        total++;
                        if (c.R > 240 && c.G > 240 && c.B > 240) white++;
                        else if (Math.Abs(c.R - c.B) > 60 || Math.Abs(c.R - c.G) > 60) coloured++;
                    }
                }
                Assert.True(white > total / 2);
                Assert.True(coloured > 20);
            }
            // The image matrix is the paper.
            Assert.Contains("[595.28 0 0 841.89 0 0]cm", text);
        }

        private static byte[] Decode85(string encoded)
        {
            MemoryStream output = new MemoryStream();
            uint value = 0;
            int count = 0;
            foreach (char c in encoded)
            {
                if (char.IsWhiteSpace(c)) continue;
                if (c == 'z')
                {
                    output.Write(new byte[4], 0, 4);
                    continue;
                }
                value = unchecked(value * 85 + (uint)(c - '!'));
                if (++count == 5)
                {
                    output.WriteByte((byte)(value >> 24));
                    output.WriteByte((byte)(value >> 16));
                    output.WriteByte((byte)(value >> 8));
                    output.WriteByte((byte)value);
                    value = 0;
                    count = 0;
                }
            }
            if (count > 1)
            {
                for (int i = count; i < 5; i++) value = unchecked(value * 85 + 84);
                for (int i = 0; i < count - 1; i++) output.WriteByte((byte)(value >> (24 - 8 * i)));
            }
            return output.ToArray();
        }

        [Fact]
        public void Write_RejectsNullArguments()
        {
            Assert.Throws<ArgumentNullException>(() => PsDocumentWriter.Write(null, new MemoryStream(), 1, 1, null));
            Assert.Throws<ArgumentNullException>(() => PsDocumentWriter.Write(PdfFile.Open(Corpus.ReadPdf("rotation.pdf")), null, 1, 1, null));
        }
    }
}
