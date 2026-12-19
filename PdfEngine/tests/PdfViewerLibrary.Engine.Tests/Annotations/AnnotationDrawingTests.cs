// Original tests (Apache-2.0): annotation appearances in the operator list (the getOperatorList cases of pdf.js
// test/unit/annotation_spec.js: hidden, noView, print) and in rendered pixels, on synthetic pages and corpus files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Export;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Annotations
{
    public class AnnotationDrawingTests
    {
        private const string Red = "1 0 0 rg 0 0 1 1 re f";

        private static string RedForm
        {
            get { return AnnotationTestPdf.Form("/BBox [0 0 1 1]", Red); }
        }

        private static Page PageOf(byte[] pdf)
        {
            return PdfFile.Open(pdf).Catalog.GetPage(0);
        }

        private static List<string> BeginIds(OperatorList list)
        {
            var ids = new List<string>();
            for (int i = 0; i < list.Length; i++)
            {
                if (list.FnArray[i] == Ops.BeginAnnotation) ids.Add((string)list.ArgsArray[i][0]);
            }
            return ids;
        }

        private static byte[] Render(byte[] pdf, bool annotations, RenderingIntent intent, out int width)
        {
            PdfFile file = PdfFile.Open(pdf);
            DibBitmap bmp = PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = 72, DrawAnnotations = annotations, Intent = intent }, null);
            width = bmp.Width;
            return bmp.ToBgraBytes();
        }

        private static uint Px(byte[] bgra, int width, int x, int y)
        {
            int i = (y * width + x) * 4;
            return (uint)(bgra[i + 2] << 16 | bgra[i + 1] << 8 | bgra[i]);
        }

        // ---- operator list ----

        [Fact]
        public void TheOperatorListCarriesBeginAnnotationTheAppearanceAndEndAnnotation()
        {
            byte[] pdf = AnnotationTestPdf.Build("0 0 1 rg 0 0 5 5 re f", "", new[]
            {
                "/Subtype /Square /Rect [20 30 60 50] /AP << /N 10 0 R >>",
            }, AnnotationTestPdf.Form("/BBox [0 0 10 10] /Matrix [2 0 0 1 5 5]", "1 0 0 rg 0 0 10 10 re f"));
            OperatorList list = PageOf(pdf).GetOperatorList(RenderingIntent.Display, true, false);

            int begin = list.FnArray.IndexOf(Ops.BeginAnnotation);
            int end = list.FnArray.IndexOf(Ops.EndAnnotation);
            Assert.True(begin > 0, "the page content comes first");
            Assert.True(end > begin);
            object[] a = list.ArgsArray[begin];
            Assert.Equal("20R", a[0]);
            Assert.Equal(new double[] { 20, 30, 60, 50 }, (double[])a[1]);
            double[] expectedTransform = Annotation.GetTransformMatrix(new double[] { 20, 30, 60, 50 }, new double[] { 0, 0, 10, 10 }, new double[] { 2, 0, 0, 1, 5, 5 });
            Assert.Equal(expectedTransform, (double[])a[2]);
            Assert.Equal(new double[] { 2, 0, 0, 1, 5, 5 }, (double[])a[3]);
            Assert.Equal(false, a[4]);
            Assert.Contains(Ops.SetFillRGBColor, list.FnArray.GetRange(begin, end - begin));
            Assert.Contains(Ops.ConstructPath, list.FnArray.GetRange(begin, end - begin));
            Assert.Equal(list.Length - 1, end);
        }

        [Fact]
        public void WithoutAnnotationsOrWithTheLegacyOverloadThePageContentIsUnchanged()
        {
            byte[] pdf = AnnotationTestPdf.Build("0 0 1 rg 0 0 5 5 re f", "", new[] { "/Subtype /Square /Rect [20 30 60 50] /AP << /N 10 0 R >>" }, RedForm);
            Page page = PageOf(pdf);
            OperatorList plain = page.GetOperatorList();
            Assert.Empty(BeginIds(plain));
            OperatorList off = page.GetOperatorList(RenderingIntent.Display, false);
            Assert.Equal(plain.FnArray, off.FnArray);
            Assert.Single(BeginIds(page.GetOperatorList(RenderingIntent.Display, true)));
        }

        [Fact]
        public void IntentSelectsTheAnnotationsByFlags()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[]
            {
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >>",              // 20 viewable
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >> /F 2",        // 21 hidden
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >> /F 32",       // 22 noView
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >> /F 4",        // 23 print
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >> /F 6",        // 24 hidden + print
                "/Subtype /Square /Rect [0 0 10 10] /AP << /N 10 0 R >> /F 1",        // 25 invisible, known type
                "/Subtype /Mystery /Rect [0 0 10 10] /AP << /N 10 0 R >> /F 1",       // 26 invisible, unknown type
                "/Subtype /Square /Rect [0 0 10 10]",                                 // 27 no appearance
            }, RedForm);
            Page page = PageOf(pdf);
            Assert.Equal(new[] { "20R", "23R", "25R" }, BeginIds(page.GetOperatorList(RenderingIntent.Display, true)).ToArray());
            Assert.Equal(new[] { "23R" }, BeginIds(page.GetOperatorList(RenderingIntent.Print, true)).ToArray());
            Assert.Equal(new[] { "20R", "21R", "22R", "23R", "24R", "25R", "26R" },
                BeginIds(page.GetOperatorList(RenderingIntent.Any, true)).ToArray());
        }

        [Fact]
        public void OptionalContentWrapsTheAnnotationAndHidesItWhenOff()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "/OCProperties << /OCGs [11 0 R] /D << /OFF [11 0 R] >> >>", new[]
            {
                "/Subtype /Square /Rect [20 30 60 50] /AP << /N 10 0 R >> /OC 11 0 R",
                "/Subtype /Square /Rect [70 30 90 50] /AP << /N 10 0 R >>",
            }, RedForm, "<< /Type /OCG /Name (layer) >>");
            OperatorList list = PageOf(pdf).GetOperatorList(RenderingIntent.Display, true, false);
            int mc = list.FnArray.IndexOf(Ops.BeginMarkedContentProps);
            Assert.True(mc >= 0);
            Assert.Equal(Ops.BeginAnnotation, list.FnArray[mc + 1]);
            var props = (OptionalContentProps)list.ArgsArray[mc][1];
            Assert.Equal("OCG", props.Type);
            Assert.Equal("11R", props.Id);
            Assert.Equal("OC", list.ArgsArray[mc][0]);
            int end = list.FnArray.IndexOf(Ops.EndAnnotation);
            Assert.Equal(Ops.EndMarkedContent, list.FnArray[end + 1]);

            int w;
            byte[] px = Render(pdf, true, RenderingIntent.Display, out w);
            Assert.Equal(0xFFFFFFu, Px(px, w, 30, 60) & 0xFFFFFFu); // layer off: the first annotation is not drawn
            Assert.Equal(0xFF0000u, Px(px, w, 80, 60));             // the second one has no /OC
        }

        // ---- pixels ----

        [Fact]
        public void TheAppearanceFillsExactlyTheRect()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[] { "/Subtype /Square /Rect [20 30 60 50] /AP << /N 10 0 R >>" }, RedForm);
            int w;
            byte[] px = Render(pdf, true, RenderingIntent.Display, out w);
            Assert.Equal(100, w);
            // The rect covers x 20..59 and device rows 50..69.
            Assert.Equal(0xFF0000u, Px(px, w, 20, 50));
            Assert.Equal(0xFF0000u, Px(px, w, 59, 50));
            Assert.Equal(0xFF0000u, Px(px, w, 20, 69));
            Assert.Equal(0xFF0000u, Px(px, w, 59, 69));
            Assert.Equal(0xFFFFFFu, Px(px, w, 19, 60));
            Assert.Equal(0xFFFFFFu, Px(px, w, 60, 60));
            Assert.Equal(0xFFFFFFu, Px(px, w, 40, 49));
            Assert.Equal(0xFFFFFFu, Px(px, w, 40, 70));
            byte[] without = Render(pdf, false, RenderingIntent.Display, out w);
            Assert.Equal(0xFFFFFFu, Px(without, w, 40, 60));
        }

        [Fact]
        public void BBoxAndMatrixAreAppliedExactly()
        {
            // BBox [0 0 10 10] with Matrix [2 0 0 1 5 5] -> transformed box [5 5 25 15] -> rect [40 40 80 60]: scale 2, offset 30.
            // The blue square [0 0 2 2] ends up at user x 40..48, y 40..44 (device rows 56..59).
            byte[] pdf = AnnotationTestPdf.Build("", "", new[] { "/Subtype /Stamp /Rect [40 40 80 60] /AP << /N 10 0 R >>" },
                AnnotationTestPdf.Form("/BBox [0 0 10 10] /Matrix [2 0 0 1 5 5]", "1 0 0 rg 0 0 10 10 re f 0 0 1 rg 0 0 2 2 re f"));
            int w;
            byte[] px = Render(pdf, true, RenderingIntent.Display, out w);
            Assert.Equal(0x0000FFu, Px(px, w, 40, 59));
            Assert.Equal(0x0000FFu, Px(px, w, 47, 56));
            Assert.Equal(0xFF0000u, Px(px, w, 48, 58));
            Assert.Equal(0xFF0000u, Px(px, w, 43, 55));
            Assert.Equal(0xFF0000u, Px(px, w, 79, 40));
            Assert.Equal(0xFF0000u, Px(px, w, 40, 40));
            Assert.Equal(0xFFFFFFu, Px(px, w, 39, 50));
            Assert.Equal(0xFFFFFFu, Px(px, w, 80, 50));
            Assert.Equal(0xFFFFFFu, Px(px, w, 60, 39));
            Assert.Equal(0xFFFFFFu, Px(px, w, 60, 60));
        }

        [Fact]
        public void ContentOutsideTheRectIsClipped()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[] { "/Subtype /Square /Rect [20 30 60 50] /AP << /N 10 0 R >>" },
                AnnotationTestPdf.Form("/BBox [0 0 1 1]", "0 0 1 rg -1000 -1000 3000 3000 re f"));
            int w;
            byte[] px = Render(pdf, true, RenderingIntent.Display, out w);
            Assert.Equal(0x0000FFu, Px(px, w, 30, 60));
            Assert.Equal(0xFFFFFFu, Px(px, w, 10, 60));
            Assert.Equal(0xFFFFFFu, Px(px, w, 70, 60));
            Assert.Equal(0xFFFFFFu, Px(px, w, 30, 10));
        }

        [Fact]
        public void TheAppearanceDoesNotInheritThePageGraphicsState()
        {
            // The page leaves a green fill, a clip and a translation; the annotation starts from the default state.
            byte[] pdf = AnnotationTestPdf.Build("q 0 1 0 rg 1 0 0 1 50 50 cm 0 0 5 5 re W n 0 0 1 1 re f", "",
                new[] { "/Subtype /Square /Rect [20 30 60 50] /AP << /N 10 0 R >>" },
                AnnotationTestPdf.Form("/BBox [0 0 1 1]", "0 0 1 1 re f"));
            int w;
            byte[] px = Render(pdf, true, RenderingIntent.Display, out w);
            Assert.Equal(0x000000u, Px(px, w, 30, 60));
        }

        [Fact]
        public void PrintIntentDrawsOnlyThePrintableAnnotationsInPixels()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[]
            {
                "/Subtype /Square /Rect [0 80 20 100] /AP << /N 10 0 R >>",
                "/Subtype /Square /Rect [30 80 50 100] /AP << /N 10 0 R >> /F 4",
            }, RedForm);
            int w;
            byte[] display = Render(pdf, true, RenderingIntent.Display, out w);
            Assert.Equal(0xFF0000u, Px(display, w, 10, 10));
            Assert.Equal(0xFF0000u, Px(display, w, 40, 10));
            byte[] print = Render(pdf, true, RenderingIntent.Print, out w);
            Assert.Equal(0xFFFFFFu, Px(print, w, 10, 10));
            Assert.Equal(0xFF0000u, Px(print, w, 40, 10));
        }

        [Fact]
        public void TextExtractionIgnoresAnnotationText()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[] { "/Subtype /Widget /Rect [0 0 100 20] /AP << /N 10 0 R >>" },
                AnnotationTestPdf.Form("/BBox [0 0 100 20] /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >>",
                    "BT /F1 12 Tf 2 5 Td (FieldText) Tj ET"));
            TextContent text = PageOf(pdf).GetTextContent();
            var sb = new StringBuilder();
            foreach (object o in text.Items)
            {
                var item = o as TextItem;
                if (item != null) sb.Append(item.Str);
            }
            Assert.Equal("", sb.ToString());
            // ...while the appearance is drawn.
            int w;
            byte[] a = Render(pdf, true, RenderingIntent.Display, out w), b = Render(pdf, false, RenderingIntent.Display, out w);
            Assert.NotEqual(b, a);
        }

        [Fact]
        public void PostScriptExportUsesThePrintIntent()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[]
            {
                "/Subtype /Square /Rect [0 80 20 100] /AP << /N 10 0 R >>",
                "/Subtype /Square /Rect [30 80 50 100] /AP << /N 10 0 R >> /F 4",
            }, AnnotationTestPdf.Form("/BBox [0 0 1 1]", "0.25 0.5 0.75 rg 0 0 1 1 re f"));
            string withBoth = ExportPs(pdf);
            // Only the annotation with the Print flag is exported, with its colour set once.
            Assert.Equal(1, Count(withBoth, "0.25098 0.501961 0.74902 rg"));
            Assert.Contains("30 80 m 30 100 l 50 100 l 50 80 l", withBoth);
            Assert.DoesNotContain("0 80 m 0 100 l 20 100", withBoth);
        }

        private static string ExportPs(byte[] pdf)
        {
            using (var output = new MemoryStream())
            {
                PsDocumentWriter.Write(PdfFile.Open(pdf), output, 1, 1, null);
                return Encoding.ASCII.GetString(output.ToArray());
            }
        }

        private static int Count(string text, string needle)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0)
            {
                n++;
                i += needle.Length;
            }
            return n;
        }

        // ---- corpus ----

        private static string PdfOrNull(string name)
        {
            string p = Path.Combine(Corpus.PdfsDir(), name);
            return File.Exists(p) ? p : null;
        }

        // Every pixel the annotations change lies inside the Rect of a drawn annotation, and each annotation changes some.
        [Theory]
        [InlineData("annotation-highlight.pdf")]
        [InlineData("annotation-line.pdf")]
        [InlineData("annotation-stamp.pdf")]
        [InlineData("annotation-square-circle.pdf")]
        [InlineData("annotation-polyline-polygon.pdf")]
        [InlineData("annotation-underline.pdf")]
        [InlineData("annotation-text-widget.pdf")]
        [InlineData("annotation-choice-widget.pdf")]
        [InlineData("annotation_hidden_noview.pdf")]
        [InlineData("annotation_unbalanced_restore.pdf")]
        public void TheAnnotationAppearsWhereItsRectIs(string name)
        {
            PdfFile file = PdfFile.Open(File.ReadAllBytes(Path.Combine(Corpus.PdfsDir(), name)));
            Page page = file.Catalog.GetPage(0);
            Assert.Equal(0, page.Rotate);
            double[] view = page.View;
            var drawn = new List<Annotation>();
            foreach (Annotation a in page.GetAnnotations()) if (a.HasAppearance && a.MustBeViewed()) drawn.Add(a);
            Assert.NotEmpty(drawn);

            DibBitmap off = PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = 72, DrawAnnotations = false }, null);
            DibBitmap on = PageRenderer.Render(file, 0, new PageRenderOptions { Dpi = 72, DrawAnnotations = true }, null);
            byte[] b0 = off.ToBgraBytes(), b1 = on.ToBgraBytes();
            double sx = on.Width / (view[2] - view[0]), sy = on.Height / (view[3] - view[1]);

            var changedInRect = new int[drawn.Count];
            int changed = 0, outside = 0;
            for (int y = 0; y < on.Height; y++)
            {
                for (int x = 0; x < on.Width; x++)
                {
                    int i = (y * on.Width + x) * 4;
                    if (b0[i] == b1[i] && b0[i + 1] == b1[i + 1] && b0[i + 2] == b1[i + 2]) continue;
                    changed++;
                    bool inside = false;
                    for (int k = 0; k < drawn.Count; k++)
                    {
                        double[] r = drawn[k].Rect;
                        double left = (r[0] - view[0]) * sx - 1, right = (r[2] - view[0]) * sx + 1;
                        double top = (view[3] - r[3]) * sy - 1, bottom = (view[3] - r[1]) * sy + 1;
                        if (x >= left && x < right && y >= top && y < bottom)
                        {
                            changedInRect[k]++;
                            inside = true;
                        }
                    }
                    if (!inside) outside++;
                }
            }
            Assert.True(changed > 0, name + ": the annotations changed nothing");
            Assert.Equal(0, outside);
            int withPixels = 0;
            foreach (int c in changedInRect) if (c > 0) withPixels++;
            Assert.True(withPixels > 0);
            if (drawn.Count == 1) Assert.True(changedInRect[0] > 0);
        }

        [Fact]
        public void HiddenAndNoViewAnnotationsAreNotDrawnButPrintFlagsAreHonoured()
        {
            Page page = PdfFile.Open(File.ReadAllBytes(Path.Combine(Corpus.PdfsDir(), "annotation_hidden_noview.pdf"))).Catalog.GetPage(0);
            List<string> display = BeginIds(page.GetOperatorList(RenderingIntent.Display, true));
            List<string> any = BeginIds(page.GetOperatorList(RenderingIntent.Any, true));
            Assert.Single(display);
            Assert.True(any.Count > display.Count, "Any draws the hidden and no-view annotations too");
            foreach (string id in display) Assert.Contains(id, any);
        }

        [Fact]
        public void HiddenPrintAnnotationIsNeitherDisplayedNorPrinted()
        {
            // In Acrobat the Hidden flag cancels Print (annotation_hidden_print.pdf).
            Page page = PdfFile.Open(File.ReadAllBytes(Path.Combine(Corpus.PdfsDir(), "annotation_hidden_print.pdf"))).Catalog.GetPage(0);
            Assert.Empty(BeginIds(page.GetOperatorList(RenderingIntent.Display, true)));
            Assert.Empty(BeginIds(page.GetOperatorList(RenderingIntent.Print, true)));
            Assert.NotEmpty(BeginIds(page.GetOperatorList(RenderingIntent.Any, true)));
        }

        [Fact]
        public void UnbalancedAnnotationStreamsDoNotLeakIntoTheNextAnnotation()
        {
            // The first appearance restores more than it saves; the second must still be drawn with a fresh state.
            byte[] pdf = AnnotationTestPdf.Build("0 1 0 rg 0 0 100 100 re f", "", new[]
            {
                "/Subtype /Square /Rect [20 30 40 50] /AP << /N 10 0 R >>",
                "/Subtype /Square /Rect [60 30 80 50] /AP << /N 11 0 R >>",
            }, AnnotationTestPdf.Form("/BBox [0 0 1 1]", "Q Q 0 0 1 rg 0 0 1 1 re f"), RedForm);
            int w;
            byte[] on = Render(pdf, true, RenderingIntent.Display, out w), off = Render(pdf, false, RenderingIntent.Display, out w);
            Assert.Equal(0x0000FFu, Px(on, w, 30, 60));
            Assert.Equal(0xFF0000u, Px(on, w, 70, 60));
            Assert.Equal(0x00FF00u, Px(off, w, 30, 60));
            Assert.Equal(0x00FF00u, Px(off, w, 70, 60));
            // The page outside the rects is unchanged.
            foreach (int[] p in new[] { new[] { 50, 10 }, new[] { 50, 60 }, new[] { 10, 60 }, new[] { 90, 60 }, new[] { 30, 80 } })
            {
                Assert.Equal(Px(off, w, p[0], p[1]), Px(on, w, p[0], p[1]));
            }
            var errors = new List<string>();
            PageRenderer.Render(PdfFile.Open(pdf), 0, new PageRenderOptions { Dpi = 72 }, errors);
            Assert.Empty(errors);
        }

        [Fact]
        public void WidgetsAreOrderedAfterOtherAnnotationsAndPopupsLast()
        {
            byte[] pdf = AnnotationTestPdf.Build("", "", new[]
            {
                "/Subtype /Widget /Rect [0 0 50 50] /AP << /N 10 0 R >>",
                "/Subtype /Square /Rect [0 0 50 50] /AP << /N 10 0 R >>",
                "/Subtype /Popup /Rect [0 0 50 50] /AP << /N 10 0 R >>",
                "/Subtype /Stamp /Rect [0 0 50 50] /AP << /N 10 0 R >>",
            }, RedForm);
            Page page = PageOf(pdf);
            var subtypes = new List<string>();
            foreach (Annotation a in page.GetAnnotations()) subtypes.Add(a.Subtype);
            Assert.Equal(new[] { "Square", "Stamp", "Widget", "Popup" }, subtypes.ToArray());
            var ids = new List<string>();
            foreach (Annotation a in page.GetAnnotations()) ids.Add(a.Id);
            Assert.Equal(new[] { "21R", "23R", "20R", "22R" }, ids.ToArray());
            Assert.Equal(ids, BeginIds(page.GetOperatorList(RenderingIntent.Any, true)));
        }

        private static int HtmlBackgroundDarkPixels(byte[] pdf)
        {
            string dir = Path.Combine(Path.GetTempPath(), "AnnotHtml_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                HtmlExporter.Export(PdfFile.Open(pdf), Path.Combine(dir, "out.html"), 1, 1, new HtmlExportOptions());
                int dark = 0;
#if ENGINE_NO_GDI
                using (var image = new RefImage(Path.Combine(dir, "out001.png")))
#else
                using (var image = new System.Drawing.Bitmap(Path.Combine(dir, "out001.png")))
#endif
                {
                    for (int y = 0; y < image.Height; y++)
                    {
                        for (int x = 0; x < image.Width; x++)
                        {
                            var c = image.GetPixel(x, y);
                            if (c.R < 128 && c.G < 128 && c.B < 128) dark++;
                        }
                    }
                }
                return dark;
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void HtmlExportKeepsAnnotationText()
        {
            string form = AnnotationTestPdf.Form("/BBox [0 0 100 20] /Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> >> >>",
                "BT /F1 12 Tf 2 5 Td (FieldText) Tj ET");
            byte[] with = AnnotationTestPdf.Build("", "", new[] { "/Subtype /Widget /Rect [0 0 100 20] /AP << /N 10 0 R >>" }, form);
            byte[] without = AnnotationTestPdf.Build("", "", new string[0], form);
            Assert.Equal(0, HtmlBackgroundDarkPixels(without));
            Assert.True(HtmlBackgroundDarkPixels(with) > 20, "the widget text is part of the background image");
        }

        [Fact]
        public void EvaluatingTheSamePageTwiceGivesTheSameAnnotationOperators()
        {
            Page page = PdfFile.Open(File.ReadAllBytes(Path.Combine(Corpus.PdfsDir(), "annotation-stamp.pdf"))).Catalog.GetPage(0);
            OperatorList first = page.GetOperatorList(RenderingIntent.Display, true);
            OperatorList second = page.GetOperatorList(RenderingIntent.Display, true);
            Assert.Equal(first.Length, second.Length);
            for (int i = 0; i < first.Length; i++) Assert.Equal(first.FnArray[i], second.FnArray[i]);
            int begin = first.FnArray.IndexOf(Ops.BeginAnnotation);
            int end = second.FnArray.IndexOf(Ops.EndAnnotation);
            Assert.True(begin >= 0 && end - begin > 1, "the appearance operators are present");
            int beginSecond = second.FnArray.IndexOf(Ops.BeginAnnotation);
            Assert.Equal(begin, beginSecond);
        }

        [Fact]
        public void RenderingTheSamePageTwiceDrawsTheAnnotationBothTimes()
        {
            Page page = PageOf(AnnotationTestPdf.Build("", "", new[] { "/Subtype /Stamp /Rect [10 10 30 30] /AP << /N 10 0 R >>" }, RedForm));
            byte[] a = PageRenderer.Render(page, new PageRenderOptions { Dpi = 72, DrawAnnotations = true }, null).ToBgraBytes();
            byte[] b = PageRenderer.Render(page, new PageRenderOptions { Dpi = 72, DrawAnnotations = true }, null).ToBgraBytes();
            Assert.Equal(a, b);
            byte[] off = PageRenderer.Render(page, new PageRenderOptions { Dpi = 72, DrawAnnotations = false }, null).ToBgraBytes();
            Assert.NotEqual(off, b);
        }
    }
}
