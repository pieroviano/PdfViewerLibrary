// Original tests: substitute fonts of fonts that are not embedded (installed Windows fonts, Foxit fallback) and Type 3
// glyph placement, with exact pixels on synthetic pages and corpus gates against the reference renders.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using Bitmap = System.Drawing.Bitmap;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;
using OpBuilder = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.OpBuilder;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class SubstituteFontTests
    {
        private static bool Installed(string file)
        {
            string dir = Environment.GetEnvironmentVariable("windir");
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(Path.Combine(dir, "Fonts"), file));
        }

        private static List<Font> PageFonts(string pdf)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(pdf), null);
            Page page = file.Catalog.GetPage(0);
            page.GetOperatorList();
            var fonts = new List<Font>();
            foreach (var kv in page.Objects.Fonts)
            {
                Font f = kv.Value.Font as Font;
                if (f != null) fonts.Add(f);
            }
            return fonts;
        }

        [Fact]
        public void DefaultsUseTheInstalledFontsWithNativeHintingAndSubpixelPositions()
        {
            var o = new GlyphHintingOptions();
            Assert.True(o.SystemFonts);
            Assert.Equal(PdfViewerLibrary.Engine.FreeType.FtHintMode.Native, o.SystemHint);
            Assert.Equal(PdfViewerLibrary.Engine.FreeType.FtTarget.Normal, o.SystemTarget);
            Assert.Equal(0, o.SystemWholePixelPpem);
            Assert.True(GlyphHintingOptions.Parse("sys=0", null).SystemFonts == false);
            Assert.Equal(PdfViewerLibrary.Engine.FreeType.FtHintMode.Auto, GlyphHintingOptions.Parse("syshint=auto", null).SystemHint);
        }

        [Fact]
        public void StandardFontsMapToTheMatchingWindowsFamilies()
        {
            if (!Installed("arial.ttf") || !Installed("times.ttf") || !Installed("cour.ttf")) return;
            List<Font> fonts = PageFonts("perf_text_standard14.pdf");
            Assert.NotEmpty(fonts);
            var families = new HashSet<string>();
            foreach (Font f in fonts)
            {
                SubstituteFont sys = SubstituteFont.ForSystem(f);
                Assert.NotNull(sys);
                Assert.True(sys.IsSystem);
                // A TrueType program that maps 'A' and 'z' (Unicode) to real glyphs.
                Assert.Equal(0, sys.Data[0]);
                Assert.Equal(1, sys.Data[1]);
                Assert.True(sys.GetGlyphId('A') > 0);
                Assert.True(sys.GetGlyphId('z') > 0);
                Assert.NotEqual(sys.GetGlyphId('A'), sys.GetGlyphId('z'));
                // Characters no font has map to -1 so the Foxit glyph path takes over.
                Assert.Equal(-1, sys.GetGlyphId(0x10FFFE));
                Assert.False(SubstituteFont.For(f).IsSystem);
                families.Add(f.StandardFontName);
            }
            Assert.True(families.Count >= 2, string.Join(",", families));
        }

        [Fact]
        public void SymbolAndDingbatsKeepTheFoxitFonts()
        {
            if (!Installed("arial.ttf")) return;
            foreach (Font f in PageFonts("ZapfDingbats.pdf"))
            {
                if (f.StandardFontName != null && f.StandardFontName.IndexOf("Dingbats", StringComparison.Ordinal) >= 0)
                    Assert.Null(SubstituteFont.ForSystem(f));
            }
        }

        // ---- Type 3 ----

        private static Type3RenderFont MaskType3()
        {
            var proc = new OpBuilder();
            proc.Op(Ops.SetCharWidthAndBounds, 100.0, 0.0, 0.0, 0.0, 100.0, 100.0)
                .Cm(60, 0, 0, 80, 0, 0)
                .Op(Ops.PaintImageMaskXObject, new ImageMaskData { Width = 8, Height = 8, Data = new byte[8] });
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.01, 0, 0, 0.01, 0, 0 } };
            font.CharProcOperatorLists["m"] = proc.List;
            return font;
        }

        private static Type3RenderFont BoxType3()
        {
            var proc = new OpBuilder();
            proc.Op(Ops.SetCharWidthAndBounds, 100.0, 0.0, 0.0, 0.0, 100.0, 100.0).Rect(Ops.Fill, 0, 0, 60, 80);
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.01, 0, 0, 0.01, 0, 0 } };
            font.CharProcOperatorLists["b"] = proc.List;
            return font;
        }

        private static DibBitmap RenderGlyph(Type3RenderFont font, string id, double x, double y, bool aa = true)
        {
            var store = new DictionaryObjectStore();
            store.Set("g_t3", font);
            var glyph = new Glyph { OperatorListId = id, Width = 100, IsInFont = true };
            var b = new OpBuilder().Fill("#ff0000").Op(Ops.BeginText).Op(Ops.SetFont, "g_t3", 10.0)
                .TextMatrix(1, 0, 0, 1, x, y)
                .Op(Ops.ShowText, new object[] { new object[] { glyph } });
            return K.Render(b, 100, 100, new PageRenderOptions { AntiAlias = aa }, new CanvasRenderServices { Objects = store, ThrowOnError = true });
        }

        private static void AssertRedBox(DibBitmap bmp, int x0, int x1, int yFirst, int yLast)
        {
            // x0..x1 and yFirst..yLast (PDF y up, Cell coordinates) hold pure red; everything else white.
            int red = 0;
            for (int y = 0; y < 100; y++)
                for (int x = 0; x < 100; x++)
                {
                    uint c = K.Cell(bmp, x, y);
                    bool inside = x >= x0 && x <= x1 && y >= yFirst && y <= yLast;
                    Assert.True(c == (inside ? K.Red : K.White), x + "," + y + " " + c.ToString("x"));
                    if (c == K.Red) red++;
                }
            Assert.Equal((x1 - x0 + 1) * (yLast - yFirst + 1), red);
        }

        [Fact]
        public void Type3VectorGlyphOriginIsFlooredToWholePixels()
        {
            // The pen is at (10.6, 50.4): device (10.6, 49.6) -> (10, 49). The 6 x 8 box is clipped to 5 x 8 by the d1 bbox? No:
            // the bbox is 100 wide here, so the box covers x 10..15 and device rows 41..48 exactly.
            DibBitmap bmp = RenderGlyph(BoxType3(), "b", 10.6, 50.4);
            AssertRedBox(bmp, 10, 15, 51, 58);
            // The same glyph at the whole pixel position draws the same pixels.
            AssertRedBox(RenderGlyph(BoxType3(), "b", 10.0, 51.0), 10, 15, 51, 58);
        }

        [Fact]
        public void Type3MaskGlyphIsScaledOntoWholePixels()
        {
            // The mask rectangle starts at the floored origin (10, 49) and is 6 x 8: no partly covered edge pixels.
            DibBitmap bmp = RenderGlyph(MaskType3(), "m", 10.6, 50.4);
            AssertRedBox(bmp, 10, 15, 51, 58);
        }

        [Fact]
        public void Type3MaskRectangleIsRoundedToTheNearestPixels()
        {
            // Origin (10, 49); a 6.4 x 7.6 mask rectangle rounds to 6 x 8.
            var proc = new OpBuilder();
            proc.Op(Ops.SetCharWidthAndBounds, 100.0, 0.0, 0.0, 0.0, 100.0, 100.0)
                .Cm(64, 0, 0, 76, 0, 0)
                .Op(Ops.PaintImageMaskXObject, new ImageMaskData { Width = 8, Height = 8, Data = new byte[8] });
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.01, 0, 0, 0.01, 0, 0 } };
            font.CharProcOperatorLists["m"] = proc.List;
            AssertRedBox(RenderGlyph(font, "m", 10.6, 50.4), 10, 15, 51, 58);
        }

        [Fact]
        public void Type3MasksStayImageMasksUnlessCompilationIsRequested()
        {
            Assert.False(new EvaluatorOptions().CompileType3Masks);
        }

        [Fact]
        public void Type3GlyphsOnTheCorpusPageAreDrawnAtWholePixelOrigins()
        {
            // perf_text_type3_bitmap draws thousands of mask glyphs; the aliasing of their edges is what made it fail (SSIM 0.58).
            double d = MeanDifference("perf_text_type3_bitmap.pdf", 72, "72-aa");
            Assert.True(d <= 7.5, "mean difference " + d);
            d = MeanDifference("perf_text_type3_vector.pdf", 150, "150-aa");
            Assert.True(d <= 3.6, "mean difference " + d);
        }

        // ---- corpus gates: mean absolute channel difference of page 1 to the reference render ----

        private static double MeanDifference(string pdf, int dpi, string variant)
        {
            string refPng = Path.Combine(Corpus.ReferenceDir(), Path.GetFileNameWithoutExtension(pdf), "render-001-" + variant + ".png");
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = !variant.EndsWith("noaa", StringComparison.Ordinal) };
            DibBitmap bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf(pdf), null), 0, options, null);
            byte[] ours = bmp.ToBgraBytes();
            using (var reference = new Bitmap(refPng))
            {
                Assert.Equal(reference.Width, bmp.Width);
                Assert.Equal(reference.Height, bmp.Height);
                long sum = 0;
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int i = (y * bmp.Width + x) * 4, a = ours[i + 3];
                        sum += Math.Abs((ours[i + 2] * a + 255 * (255 - a)) / 255 - c.R) + Math.Abs((ours[i + 1] * a + 255 * (255 - a)) / 255 - c.G)
                            + Math.Abs((ours[i] * a + 255 * (255 - a)) / 255 - c.B);
                    }
                return sum / (3.0 * bmp.Width * bmp.Height);
            }
        }

        [Theory]
        // Measured with the installed Arial / Times New Roman / Courier New (limits include a margin); before: 6 to 25.
        [InlineData("perf_text_standard14.pdf", 150, "150-noaa", 0.7)]
        [InlineData("perf_text_standard14.pdf", 72, "72-aa", 0.8)]
        [InlineData("perf_text_standard14.pdf", 150, "150-aa", 1.0)]
        [InlineData("helloworld-bad.pdf", 150, "150-aa", 0.05)]
        [InlineData("bad-PageLabels.pdf", 150, "150-aa", 0.05)]
        [InlineData("xref_command_missing.pdf", 72, "72-aa", 0.05)]
        [InlineData("many_inferred_links.pdf", 150, "150-aa", 0.05)]
        public void NonEmbeddedStandardFontPagesMatchTheReference(string pdf, int dpi, string variant, double maxDifference)
        {
            if (!Installed("arial.ttf") || !Installed("times.ttf") || !Installed("timesbd.ttf") || !Installed("cour.ttf")) return;
            double d = MeanDifference(pdf, dpi, variant);
            Assert.True(d <= maxDifference, pdf + " " + variant + " mean difference " + d);
        }
    }
}
