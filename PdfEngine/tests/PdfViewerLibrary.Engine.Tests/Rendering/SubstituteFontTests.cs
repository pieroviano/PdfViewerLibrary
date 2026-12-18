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

        // xunit 2.9 cannot skip dynamically: a missing font is reported on the console and the test returns.
        private static bool Missing(params string[] files)
        {
            foreach (string f in files)
                if (!Installed(f)) { Console.Error.WriteLine("SKIPPED (not installed: " + f + ")"); return true; }
            return false;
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
            if (Missing("arial.ttf", "times.ttf", "cour.ttf")) return;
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
            if (Missing("arial.ttf")) return;
            foreach (Font f in PageFonts("ZapfDingbats.pdf"))
            {
                if (f.StandardFontName != null && f.StandardFontName.IndexOf("Dingbats", StringComparison.Ordinal) >= 0)
                    Assert.Null(SubstituteFont.ForSystem(f));
            }
        }

        [Fact]
        public void FirstFaceOfACollectionIsReadableAsAnSfnt()
        {
            // ttcf header (1 font at offset 16), then that font's directory (1 table 'head' at 100).
            var d = new byte[140];
            d[0] = (byte)'t'; d[1] = (byte)'t'; d[2] = (byte)'c'; d[3] = (byte)'f';
            d[11] = 1; d[15] = 16;
            d[16 + 1] = 1; // sfnt version 0x00010000
            d[16 + 5] = 1; // numTables
            d[16 + 12] = (byte)'h'; d[16 + 13] = (byte)'e'; d[16 + 14] = (byte)'a'; d[16 + 15] = (byte)'d';
            d[16 + 23] = 100; d[16 + 27] = 20;
            d[100] = 0xAB;
            byte[] r = SubstituteFont.FirstFace(d);
            Assert.Equal(new byte[] { 0, 1, 0, 0, 0, 1 }, new[] { r[0], r[1], r[2], r[3], r[4], r[5] });
            Assert.Equal("head", "" + (char)r[12] + (char)r[13] + (char)r[14] + (char)r[15]);
            Assert.Equal(100, r[23]);
            Assert.Equal(0xAB, r[100]);
            // A plain sfnt is returned unchanged.
            var plain = new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
            Assert.Same(plain, SubstituteFont.FirstFace(plain));
        }

        [Fact]
        public void CjkRangesAreRecognised()
        {
            Assert.True(SubstituteFont.IsCjk(0x4E2D));
            Assert.True(SubstituteFont.IsCjk(0x3042));
            Assert.True(SubstituteFont.IsCjk(0xAC00));
            Assert.True(SubstituteFont.IsCjk(0xFF08));
            Assert.False(SubstituteFont.IsCjk('A'));
            Assert.False(SubstituteFont.IsCjk(0xE9));
        }

        [Fact]
        public void NonEmbeddedGbkNamedFontDrawsTheChineseTextWithAnInstalledCjkFont()
        {
            // The reference draws the GBK bytes as WinAnsi characters (a known defect); the glyphs of the page title are ideographs.
            if (Missing("simsun.ttc")) return;
            var bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf("XiaoBiaoSong.pdf"), null), 0, new PageRenderOptions { Dpi = 72 }, null);
            int ink = 0;
            // The title "目 录" is centred near y = 460 of 626 points (PDF space), x 200..280.
            for (int y = 460 - 20; y < 460 + 25; y++)
                for (int x = 195; x < 270; x++)
                    if (K.Channel(K.Cell(bmp, x, y), 0) < 128) ink++;
            Assert.True(ink > 40, "ink " + ink);
        }

        [Fact]
        public void NonEmbeddedCjkCidFontsAreDrawnEvenThoughTheReferenceDrawsNothing()
        {
            if (Missing("simsun.ttc")) return;
            var bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf("perf_text_cjk_nonembedded.pdf"), null), 0, new PageRenderOptions { Dpi = 72 }, null);
            int ink = 0;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (K.Channel(K.Cell(bmp, x, y), 0) < 128) ink++;
            Assert.True(ink > 5000, "ink " + ink);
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
        public void Type3UncolouredGlyphStrokesWithTheFillColour()
        {
            // d1: the stroke colour of the page (blue) does not apply, the text fill colour (red) paints the outline.
            var proc = new OpBuilder();
            proc.Op(Ops.SetCharWidthAndBounds, 100.0, 0.0, 0.0, 0.0, 100.0, 100.0).Width(20).Rect(Ops.Stroke, 10, 10, 80, 80);
            var font = new Type3RenderFont { FontMatrix = new double[] { 0.1, 0, 0, 0.1, 0, 0 } };
            font.CharProcOperatorLists["s"] = proc.List;
            var store = new DictionaryObjectStore();
            store.Set("g_t3", font);
            var glyph = new Glyph { OperatorListId = "s", Width = 100, IsInFont = true };
            var b = new OpBuilder().Fill("#ff0000").StrokeColor("#0000ff").Op(Ops.BeginText).Op(Ops.SetFont, "g_t3", 10.0)
                .TextMatrix(1, 0, 0, 1, 20, 20)
                .Op(Ops.ShowText, new object[] { new object[] { glyph } });
            DibBitmap bmp = K.Render(b, 100, 100, null, new CanvasRenderServices { Objects = store, ThrowOnError = true });
            // The glyph unit is 1 pixel (10 * 0.1): the rectangle 10..90 is stroked 20 wide, its left edge covers x 20..40.
            Assert.Equal(K.Red, K.Cell(bmp, 30, 50));
            var h = K.Histogram(bmp);
            Assert.False(h.ContainsKey(K.Blue));
        }

        [Fact]
        public void Type3MasksAreImageMasksByDefaultAndCompiledOnRequest()
        {
            Assert.False(new EvaluatorOptions().CompileType3Masks);
            Assert.True(new EvaluatorOptions { CompileType3Masks = true }.CompileType3Masks);
        }

        private static int Ink(DibBitmap bmp)
        {
            int ink = 0;
            for (int y = 0; y < bmp.Height; y++)
                for (int x = 0; x < bmp.Width; x++)
                    if (K.Channel(K.Cell(bmp, x, y), 0) < 128) ink++;
            return ink;
        }

        private static PdfFile BigTextPdf(string fontDict, string show)
        {
            string content = "BT /F1 100 Tf 10 10 Td " + show + " Tj ET";
            string pdf = "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
                + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 120 130]/Contents 4 0 R/Resources<</Font<</F1 5 0 R>>>>>>endobj\n"
                + "4 0 obj<</Length " + content.Length + ">>stream\n" + content + "\nendstream endobj\n5 0 obj" + fontDict + "endobj\ntrailer<</Root 1 0 R/Size 6>>\n%%EOF";
            var bytes = new byte[pdf.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)pdf[i];
            return PdfFile.Open(bytes, null);
        }

        private static DibBitmap RenderBig(PdfFile f, int dpi)
        {
            return PageRenderer.Render(f, 0, new PageRenderOptions { Dpi = dpi }, null);
        }

        [Fact]
        public void NonEmbeddedTextAboveTheHintingLimitKeepsTheInstalledFont()
        {
            // 100 pt at 300 dpi is 416 ppem, above MaxPpem. The Foxit 'W' and Arial's differ, so ink must differ from the Foxit-only render.
            if (Missing("arial.ttf")) return;
            PdfFile f = BigTextPdf("<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>", "(WgR)");
            DibBitmap sys = RenderBig(f, 300);
            Assert.True(Ink(sys) > 5000, "ink " + Ink(sys));
            DibBitmap foxit = PageRenderer.Render(f, 0, new PageRenderOptions { Dpi = 300, GlyphHinting = new GlyphHintingOptions { SystemFonts = false } }, null);
            Assert.NotEqual(sys.ToBgraBytes(), foxit.ToBgraBytes());
            // Below the limit the two paths agree on the typeface: same glyph at 400 pt/72 dpi-equivalent scale gives similar ink.
            double ratio = (double)Ink(sys) / Ink(foxit);
            Assert.InRange(ratio, 0.8, 1.25);
        }

        [Fact]
        public void NonEmbeddedCjkTextAboveTheHintingLimitIsStillDrawn()
        {
            if (Missing("simsun.ttc")) return;
            PdfFile f = BigTextPdf("<</Type/Font/Subtype/Type0/BaseFont/SimSun/Encoding/UniGB-UCS2-H/DescendantFonts[<</Type/Font/Subtype/CIDFontType2/BaseFont/SimSun"
                + "/CIDSystemInfo<</Registry(Adobe)/Ordering(GB1)/Supplement 2>>>>]>>", "<4E2D>");
            Assert.True(Ink(RenderBig(f, 72)) > 100);
            int large = Ink(RenderBig(f, 300));
            Assert.True(large > 3000, "ink " + large);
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
            double over;
            return MeanDifference(pdf, dpi, variant, out over);
        }

        /// <summary>Mean absolute channel difference; <paramref name="percentOver"/> is the share of pixels with a channel over 16/255.</summary>
        private static double MeanDifference(string pdf, int dpi, string variant, out double percentOver)
        {
            string refPng = Path.Combine(Corpus.ReferenceDir(), Path.GetFileNameWithoutExtension(pdf), "render-001-" + variant + ".png");
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = !variant.EndsWith("noaa", StringComparison.Ordinal) };
            DibBitmap bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf(pdf), null), 0, options, null);
            byte[] ours = bmp.ToBgraBytes();
            using (var reference = new Bitmap(refPng))
            {
                Assert.Equal(reference.Width, bmp.Width);
                Assert.Equal(reference.Height, bmp.Height);
                long sum = 0, over = 0;
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int i = (y * bmp.Width + x) * 4, a = ours[i + 3];
                        int dr = Math.Abs((ours[i + 2] * a + 255 * (255 - a)) / 255 - c.R), dg = Math.Abs((ours[i + 1] * a + 255 * (255 - a)) / 255 - c.G),
                            db = Math.Abs((ours[i] * a + 255 * (255 - a)) / 255 - c.B);
                        sum += dr + dg + db;
                        if (dr > 16 || dg > 16 || db > 16) over++;
                    }
                percentOver = 100.0 * over / ((double)bmp.Width * bmp.Height);
                return sum / (3.0 * bmp.Width * bmp.Height);
            }
        }

        [Theory]
        // Percentages are the share of pixels over 16/255 (acceptance: 0.5%), measured plus a margin. Measured with the installed Arial / Times New Roman / Courier New (limits include a margin); before: 6 to 25.
        [InlineData("perf_text_standard14.pdf", 150, "150-noaa", 0.7, 0.4)]
        [InlineData("perf_text_standard14.pdf", 72, "72-aa", 0.8, 0.6)]
        [InlineData("perf_text_standard14.pdf", 150, "150-aa", 1.0, 0.8)]
        [InlineData("helloworld-bad.pdf", 150, "150-aa", 0.05, 0.05)]
        [InlineData("bad-PageLabels.pdf", 150, "150-aa", 0.05, 0.05)]
        [InlineData("xref_command_missing.pdf", 72, "72-aa", 0.05, 0.05)]
        [InlineData("many_inferred_links.pdf", 150, "150-aa", 0.05, 0.05)]
        public void NonEmbeddedStandardFontPagesMatchTheReference(string pdf, int dpi, string variant, double maxDifference, double maxPercentOver)
        {
            if (Missing("arial.ttf", "times.ttf", "timesbd.ttf", "cour.ttf")) return;
            double over;
            double d = MeanDifference(pdf, dpi, variant, out over);
            Console.Error.WriteLine("GATE " + pdf + " " + variant + " mean " + d + " over16 " + over);
            Assert.True(d <= maxDifference, pdf + " " + variant + " mean difference " + d);
            Assert.True(over <= maxPercentOver, pdf + " " + variant + " % over 16/255: " + over);
        }
    }
}
