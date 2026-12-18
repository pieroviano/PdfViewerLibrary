// Image scaling of the replaced engine ("the reference"): destination rectangle and source windows of upright images.
// The expected values below were recorded from that engine with synthetic pages (an image of N x 1 gray pixels with
// value 5 + 2 * x, stretched to the stated rectangle; page height as stated, 72 dpi).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class ImageScalingTests
    {
        // One-image page: image iw x ih gray (values from fn) drawn with the matrix "a 0 0 d e f cm".
        private static byte[] Pdf(int pageW, int pageH, int iw, int ih, Func<int, int, int> fn, string cm)
        {
            var data = new byte[iw * ih];
            for (int y = 0; y < ih; y++)
                for (int x = 0; x < iw; x++) data[y * iw + x] = (byte)fn(x, y);
            string content = "q " + cm + " cm /Im Do Q\n";
            var objs = new List<byte[]>();
            Func<string, byte[]> b = s => Encoding.GetEncoding(28591).GetBytes(s);
            objs.Add(b("<< /Type /Catalog /Pages 2 0 R >>"));
            objs.Add(b("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"));
            objs.Add(b("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pageW + " " + pageH + "] /Contents 4 0 R /Resources << /XObject << /Im 5 0 R >> >> >>"));
            objs.Add(b("<< /Length " + content.Length + " >>\nstream\n" + content + "endstream"));
            var img = new List<byte>(b("<< /Type /XObject /Subtype /Image /Width " + iw + " /Height " + ih +
                " /ColorSpace /DeviceGray /BitsPerComponent 8 /Length " + data.Length + " >>\nstream\n"));
            img.AddRange(data);
            img.AddRange(b("\nendstream"));
            objs.Add(img.ToArray());
            var ms = new MemoryStream();
            Action<byte[]> w = bytes => ms.Write(bytes, 0, bytes.Length);
            w(b("%PDF-1.4\n"));
            var offsets = new List<long>();
            for (int i = 0; i < objs.Count; i++)
            {
                offsets.Add(ms.Position);
                w(b((i + 1) + " 0 obj\n"));
                w(objs[i]);
                w(b("\nendobj\n"));
            }
            long xref = ms.Position;
            var sb = new StringBuilder("xref\n0 " + (objs.Count + 1) + "\n0000000000 65535 f \n");
            foreach (long o in offsets) sb.Append(o.ToString("D10")).Append(" 00000 n \n");
            sb.Append("trailer\n<< /Size " + (objs.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            w(b(sb.ToString()));
            return ms.ToArray();
        }

        private static DibBitmap Render(byte[] pdf, int dpi)
        {
            return PageRenderer.Render(PdfFile.Open(pdf, null), 0, new PageRenderOptions { Dpi = dpi, AntiAlias = true });
        }

        private static int Gray(DibBitmap bmp, int x, int y) { return K.Channel(Px.Get(bmp, x, y), 0); }

        // Row y of the page as "value x count" runs of non-white pixels, value as (v - 5) / 2 when 'index' is set.
        private static string Runs(DibBitmap bmp, int y, bool index)
        {
            var sb = new StringBuilder();
            int prev = -1, count = 0, first = -1, end = 0;
            for (int x = 0; x <= bmp.Width; x++)
            {
                int v = x < bmp.Width ? Gray(bmp, x, y) : 255;
                if (v != 255) { if (first < 0) first = x; end = x + 1; }
                if (v == prev) { count++; continue; }
                if (prev >= 0 && prev != 255) sb.Append(index ? (prev - 5) / 2 : prev).Append('x').Append(count).Append(' ');
                prev = v;
                count = 1;
            }
            return "[" + first + "," + end + ") " + sb.ToString().TrimEnd();
        }

        private static string Column(DibBitmap bmp, int x)
        {
            var sb = new StringBuilder();
            int prev = -1, count = 0, first = -1, end = 0;
            for (int y = 0; y <= bmp.Height; y++)
            {
                int v = y < bmp.Height ? Gray(bmp, x, y) : 255;
                if (v != 255) { if (first < 0) first = y; end = y + 1; }
                if (v == prev) { count++; continue; }
                if (prev >= 0 && prev != 255) sb.Append(prev).Append('x').Append(count).Append(' ');
                prev = v;
                count = 1;
            }
            return "[" + first + "," + end + ") " + sb.ToString().TrimEnd();
        }

        // "from x n, from+1 x n, ..." up to 'to'.
        private static string Repeat(int from, int to, int count)
        {
            var sb = new StringBuilder();
            for (int i = from; i <= to; i++) sb.Append(i).Append('x').Append(count).Append(' ');
            return sb.ToString().TrimEnd();
        }

        [Fact]
        public void UpscaleOnAnIntegerEdgeExtendsTheRectangleByOnePixelAndFloorsTheSourceIndex()
        {
            // 20 pixels over x = 5..85 (page height 60, image rows 15..55): the reference covers [4,86) x [14,56).
            byte[] pdf = Pdf(100, 60, 20, 1, (x, y) => 5 + 2 * x, "80 0 0 40 5 5");
            DibBitmap bmp = Render(pdf, 72);
            Assert.Equal("[4,86) 0x5 " + Repeat(1, 9, 4) + " 10x5 " + Repeat(11, 19, 4), Runs(bmp, 30, true));
            Assert.Equal(255, Gray(bmp, 30, 13));
            Assert.Equal(17, Gray(bmp, 30, 14));
            Assert.Equal(17, Gray(bmp, 30, 55));
            Assert.Equal(255, Gray(bmp, 30, 56));
        }

        [Fact]
        public void UpscaleOnFractionalEdgesUsesTheOuterRectangle()
        {
            // x = 3.4 .. 103.7: [3,104), source index floor(d * 16 / 101).
            byte[] pdf = Pdf(120, 20, 16, 1, (x, y) => 5 + 2 * x, "100.3 0 0 8 3.4 6");
            DibBitmap bmp = Render(pdf, 72);
            Assert.Equal("[3,104) 0x7 1x6 2x6 3x7 4x6 5x6 6x7 7x6 8x6 9x7 10x6 11x6 12x7 13x6 14x6 15x6", Runs(bmp, 10, true));
        }

        [Fact]
        public void DownscaleAveragesTheSourcePixelsOfEachDestinationPixel()
        {
            // 100 pixels over x = 10..43 (33 points): destination [9,44), window [floor(d*s), floor((d+1)*s)) with s = 100/35.
            byte[] pdf = Pdf(60, 20, 100, 1, (x, y) => 5 + 2 * x, "33 0 0 8 10 6");
            DibBitmap bmp = Render(pdf, 72);
            Assert.Equal(255, Gray(bmp, 8, 10));
            Assert.Equal(255, Gray(bmp, 44, 10));
            int[] first = { 6, 11, 17, 23, 29, 35, 41, 46 };
            for (int i = 0; i < first.Length; i++) Assert.Equal(first[i], Gray(bmp, 9 + i, 10));
            int[] last = { 183, 189, 195, 201 };
            for (int i = 0; i < last.Length; i++) Assert.Equal(last[i], Gray(bmp, 40 + i, 10));
        }

        [Fact]
        public void DownscaleByTwoWithAWindowOfOneAtTheStart()
        {
            // 100 over 50 points at x = 10: [9,61): pixel 0 holds source 0 only, then pairs (1,2), (3,4), ...
            byte[] pdf = Pdf(80, 20, 100, 1, (x, y) => 5 + 2 * x, "50 0 0 8 10 6");
            DibBitmap bmp = Render(pdf, 72);
            Assert.Equal(255, Gray(bmp, 8, 10));
            Assert.Equal(5, Gray(bmp, 9, 10));
            Assert.Equal(8, Gray(bmp, 10, 10));
            Assert.Equal(12, Gray(bmp, 11, 10));
            Assert.Equal(202, Gray(bmp, 60, 10));
            Assert.Equal(255, Gray(bmp, 61, 10));
        }

        [Fact]
        public void BothAxesAreMappedIndependently()
        {
            // 20 x 10 image over x = 5..85, y = 15..55 (page height 60): [4,86) x [14,56); column 20 is source column 3.
            byte[] pdf = Pdf(100, 60, 20, 10, (x, y) => 10 + ((x * 37 + y * 91) % 240), "80 0 0 40 5 5");
            DibBitmap bmp = Render(pdf, 72);
            Assert.Equal("[14,56) 121x5 212x4 63x4 154x4 245x4 96x5 187x4 38x4 129x4 220x4", Column(bmp, 20));
        }

        [Fact]
        public void ReferenceRectangleExtendsIntegerEdgesOnly()
        {
            var r = new CfxFloatRect { Left = 5, Right = 85, Bottom = 15, Top = 55 };
            Assert.Equal(new FxRect(4, 14, 86, 56), r.GetReferenceRect());
            r = new CfxFloatRect { Left = 3.4f, Right = 103.7f, Bottom = 2.2f, Top = 52.9f };
            Assert.Equal(new FxRect(3, 2, 104, 53), r.GetReferenceRect());
            // float32 noise next to an integer still counts as the integer
            r = new CfxFloatRect { Left = 5.00001f, Right = 84.99999f, Bottom = 15, Top = 55 };
            Assert.Equal(new FxRect(4, 14, 86, 56), r.GetReferenceRect());
        }

        [Theory]
        [InlineData(20, 81)]
        [InlineData(100, 52)]
        [InlineData(100, 100)]
        [InlineData(3, 7)]
        public void WeightTableWindowsAreTheFloorOfTheScaledBounds(int srcLen, int destLen)
        {
            var options = new FxDibResampleOptions { ReferenceMapping = true };
            var table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(destLen, 0, destLen, srcLen, 0, srcLen, options));
            for (int d = 0; d < destLen; d++)
            {
                StretchEngine.PixelWeight pw = table.GetPixelWeight(d);
                long a = (long)d * srcLen / destLen, e = (long)(d + 1) * srcLen / destLen;
                if (e <= a) e = a + 1;
                Assert.Equal((int)a, pw.SrcStart);
                Assert.Equal((int)e - 1, pw.SrcEnd);
                uint sum = 0;
                for (int i = 0; i < pw.Count; i++) sum += pw.Weights[pw.WeightOffset + i];
                Assert.Equal(StretchEngine.FixedPointOne, sum);
            }
        }

        [Fact]
        public void MirroredWeightTableReversesTheWindows()
        {
            var options = new FxDibResampleOptions { ReferenceMapping = true };
            var table = new StretchEngine.WeightTable();
            Assert.True(table.CalculateWeights(-35, 0, 35, 100, 0, 100, options));
            var forward = new StretchEngine.WeightTable();
            Assert.True(forward.CalculateWeights(35, 0, 35, 100, 0, 100, options));
            for (int d = 0; d < 35; d++)
            {
                Assert.Equal(forward.GetPixelWeight(34 - d).SrcStart, table.GetPixelWeight(d).SrcStart);
                Assert.Equal(forward.GetPixelWeight(34 - d).SrcEnd, table.GetPixelWeight(d).SrcEnd);
            }
        }

        // ---- corpus gates: share of pixels more than 16/255 off in one channel, page 1, against the reference render ----

        private static double OverTolerancePercent(string pdf, int dpi, string variant, Func<int, int, bool> skip)
        {
            string refPng = Path.Combine(Corpus.ReferenceDir(), Path.GetFileNameWithoutExtension(pdf), "render-001-" + variant + ".png");
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = !variant.EndsWith("noaa", StringComparison.Ordinal) };
            DibBitmap bmp = PageRenderer.Render(PdfFile.Open(Corpus.ReadPdf(pdf), null), 0, options, null);
            byte[] ours = bmp.ToBgraBytes();
            using (var reference = new Bitmap(refPng))
            {
                Assert.Equal(reference.Width, bmp.Width);
                Assert.Equal(reference.Height, bmp.Height);
                long over = 0;
                for (int y = 0; y < bmp.Height; y++)
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        if (skip != null && skip(x, y)) continue;
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int i = (y * bmp.Width + x) * 4, a = ours[i + 3];
                        int r = (ours[i + 2] * a + 255 * (255 - a)) / 255, g = (ours[i + 1] * a + 255 * (255 - a)) / 255, bl = (ours[i] * a + 255 * (255 - a)) / 255;
                        if (Math.Abs(r - c.R) > 16 || Math.Abs(g - c.G) > 16 || Math.Abs(bl - c.B) > 16) over++;
                    }
                return 100.0 * over / ((long)bmp.Width * bmp.Height);
            }
        }

        [Theory]
        [InlineData("ccitt_EndOfBlock_false.pdf", 72, "72-aa")]
        [InlineData("ccitt_EndOfBlock_false.pdf", 150, "150-aa")]
        [InlineData("ccitt_EndOfBlock_false.pdf", 150, "150-noaa")]
        [InlineData("images_1bit_grayscale.pdf", 72, "72-aa")]
        [InlineData("images_1bit_grayscale.pdf", 150, "150-noaa")]
        [InlineData("perf_codecs_ccitt.pdf", 72, "72-aa")]
        [InlineData("perf_codecs_ccitt.pdf", 150, "150-aa")]
        [InlineData("perf_codecs_ccitt.pdf", 150, "150-noaa")]
        [InlineData("perf_codecs_jbig2.pdf", 72, "72-aa")]
        [InlineData("perf_codecs_jbig2.pdf", 150, "150-aa")]
        [InlineData("perf_codecs_jbig2.pdf", 150, "150-noaa")]
        [InlineData("bitmap-composite-or-xor-replace-text.pdf", 72, "72-aa")]
        [InlineData("bitmap-composite-or-xor-replace-text.pdf", 150, "150-noaa")]
        public void ImagePagesAreWithinTheAcceptanceToleranceOfTheReference(string pdf, int dpi, string variant)
        {
            double over = OverTolerancePercent(pdf, dpi, variant, null);
            Assert.True(over <= 0.5, pdf + " " + variant + " over tolerance " + over + " %");
        }

        [Theory]
        [InlineData(72, "72-aa")]
        [InlineData(150, "150-aa")]
        [InlineData(150, "150-noaa")]
        public void XnorHalftonePageMatchesTheReferenceExceptForItsStrayLine(int dpi, string variant)
        {
            // The reference draws a vertical bar that is not part of the picture (see ACCEPTANCE.md, known native defects):
            // the decoded picture is the plain halftone bitmap, which has no bar. Outside the bar's columns the pages agree.
            double scale = dpi / 72.0;
            int barLeft = (int)(135 * scale) - 2, barRight = (int)(145 * scale) + 2;
            double over = OverTolerancePercent("bitmap-composite-and-xnor-halftone.pdf", dpi, variant, (x, y) => x >= barLeft && x <= barRight);
            Assert.True(over <= 0.5, "outside the bar " + over + " %");
            double all = OverTolerancePercent("bitmap-composite-and-xnor-halftone.pdf", dpi, variant, null);
            Assert.True(all > 1.0, "the bar should still differ: " + all + " %");
        }
    }
}
