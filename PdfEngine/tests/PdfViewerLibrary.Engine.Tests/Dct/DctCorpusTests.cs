// Decodes the DCTDecode streams of the pdf.js corpus (test/pdfs). The corpus folder comes from the environment
// variable PDFENGINE_PDFJS_DIR (default: the PdfEngine/external/pdf.js submodule).
using System;
using System.Collections.Generic;
#if !ENGINE_NO_GDI
using System.Drawing;
#endif
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Dct
{
    public class DctCorpusTests
    {
        private static int ExpectedComponents(string cs)
        {
            return cs == "Gray" ? 1 : cs == "RGB" ? 3 : cs == "CMYK" ? 4 : 0;
        }

        private static List<CorpusJpeg> Load(string pdf)
        {
            List<CorpusJpeg> list = CorpusJpegs.Extract(CorpusJpegs.PdfPath(pdf));
            Assert.True(list.Count > 0, pdf + " has no plain DCTDecode image stream");
            return list;
        }

        [Fact]
        public void CmykJpeg_HasFourComponentsAndExpectedSize()
        {
            CorpusJpeg j = Load("cmykjpeg.pdf")[0];
            Assert.Equal(200, j.Width);
            Assert.Equal(150, j.Height);
            var img = new JpegImage();
            img.Parse(j.Data);
            Assert.Equal(200, img.Width);
            Assert.Equal(150, img.Height);
            Assert.Equal(4, img.NumComponents);
            Assert.NotNull(img.Adobe);
            Assert.Equal(0, img.Adobe.TransformCode);

            byte[] cmyk = img.GetData(200, 150, isSourcePDF: true);
            Assert.Equal(200 * 150 * 4, cmyk.Length);
            byte[] rgb = img.GetData(200, 150, forceRGB: true, isSourcePDF: true);
            Assert.Equal(200 * 150 * 3, rgb.Length);
            byte[] rgba = img.GetData(200, 150, forceRGBA: true, isSourcePDF: true);
            Assert.Equal(200 * 150 * 4, rgba.Length);
            Assert.True(rgba.Where((b, i) => i % 4 == 3).All(b => b == 255));
            // A real photo: the converted image has a wide range of values, in all three channels.
            for (int c = 0; c < 3; c++)
            {
                var chan = Enumerable.Range(0, 200 * 150).Select(i => (int)rgb[i * 3 + c]).ToList();
                Assert.True(chan.Max() - chan.Min() > 100, "channel " + c);
            }
            // Standalone (non-PDF) decoding inverts the CMYK samples.
            byte[] inverted = img.GetData(200, 150, isSourcePDF: false);
            for (int i = 0; i < 200; i++) Assert.Equal(255 - cmyk[i], inverted[i]);
        }

        [Fact]
        public void CmykJpeg_ThroughTheFilter_UsesTheDecodeArrayOfTheDictionary()
        {
            CorpusJpeg j = Load("cmykjpeg.pdf")[0];
            var dict = new Dict();
            dict.Set("Decode", new List<object> { 1, 0, 1, 0, 1, 0, 1, 0 });
            var plain = (JpegStream)FilterFactory.Create(new Core.Stream(j.Data, 0, j.Data.Length, dict), "DCTDecode",
                j.Data.Length, null);
            Assert.Equal(200 * 150 * 4, plain.GetBytes().Length);
            var inverted = (JpegStream)FilterFactory.Create(new Core.Stream(j.Data, 0, j.Data.Length, dict), "DCTDecode",
                j.Data.Length, null);
            inverted.ForceRGB = true;
            byte[] withDecode = inverted.GetBytes();
            var noDecode = (JpegStream)FilterFactory.Create(new Core.Stream(j.Data, 0, j.Data.Length, new Dict()),
                "DCTDecode", j.Data.Length, null);
            noDecode.ForceRGB = true;
            byte[] without = noDecode.GetBytes();
            Assert.Equal(without.Length, withDecode.Length);
            Assert.NotEqual(without, withDecode);
        }

#if !ENGINE_NO_GDI
        [Theory]
        [InlineData("issue1905.pdf")]
        [InlineData("issue7406.pdf")]
        [InlineData("issue269_2.pdf")]
        [InlineData("bug1883609.pdf")]
        public void ProgressiveJpegs_MatchSystemDrawing(string pdf)
        {
            List<CorpusJpeg> progressive = Load(pdf).Where(j => CorpusJpegs.SofMarker(j.Data) == 0xffc2).ToList();
            Assert.True(progressive.Count > 0, pdf + " has no progressive JPEG");
            foreach (CorpusJpeg j in progressive.Take(2))
            {
                var img = new JpegImage();
                img.Parse(j.Data);
                Assert.Equal(j.Width, img.Width);
                Assert.Equal(j.Height, img.Height);
                Assert.Equal(ExpectedComponents(j.ColorSpace), img.NumComponents);
                AssertCloseToSystemDrawing(j.Data, img);
            }
        }

        [Theory]
        [InlineData("stamps.pdf")]
        [InlineData("standard_fonts.pdf")]
        [InlineData("bug1703683_page2_reduced.pdf")]
        [InlineData("tagged_stamp.pdf")]
        public void BaselineJpegs_MatchSystemDrawing(string pdf)
        {
            foreach (CorpusJpeg j in Load(pdf).Take(2))
            {
                var img = new JpegImage();
                img.Parse(j.Data);
                Assert.Equal(j.Width, img.Width);
                Assert.Equal(j.Height, img.Height);
                AssertCloseToSystemDrawing(j.Data, img);
            }
        }

        private static void AssertCloseToSystemDrawing(byte[] jpeg, JpegImage img)
        {
            int w = img.Width, h = img.Height;
            byte[] ours = img.GetData(w, h, forceRGB: true, isSourcePDF: true);
            Assert.Equal(w * h * 3, ours.Length);
            long sum = 0;
            int outliers = 0;
            using (var ms = new MemoryStream(jpeg))
            using (var reference = new Bitmap(ms))
            {
                Assert.Equal(w, reference.Width);
                Assert.Equal(h, reference.Height);
                int step = Math.Max(1, Math.Max(w, h) / 200);
                int n = 0;
                for (int y = 0; y < h; y += step)
                {
                    for (int x = 0; x < w; x += step)
                    {
                        System.Drawing.Color c = reference.GetPixel(x, y);
                        int o = (y * w + x) * 3;
                        int d = Math.Max(Math.Abs(c.R - ours[o]), Math.Max(Math.Abs(c.G - ours[o + 1]), Math.Abs(c.B - ours[o + 2])));
                        sum += d;
                        n++;
                        if (d > 40) outliers++;
                    }
                }
                double mean = (double)sum / n;
                Assert.True(mean < 4, "mean difference to GDI+ " + mean);
                Assert.True(outliers <= n / 50, outliers + " of " + n + " samples differ by more than 40");
            }
        }

#endif

        [Fact]
        public void GrayJpegs_HaveOneComponent_AndForceRgbReplicatesIt()
        {
            CorpusJpeg j = Load("bug1703683_page2_reduced.pdf").First(x => x.ColorSpace == "Gray");
            var img = new JpegImage();
            img.Parse(j.Data);
            Assert.Equal(1, img.NumComponents);
            Assert.Equal(j.Width, img.Width);
            Assert.Equal(j.Height, img.Height);
            byte[] gray = img.GetData(img.Width, img.Height, isSourcePDF: true);
            byte[] rgb = img.GetData(img.Width, img.Height, forceRGB: true, isSourcePDF: true);
            Assert.Equal(img.Width * img.Height, gray.Length);
            for (int i = 0; i < gray.Length; i++)
            {
                Assert.Equal(gray[i], rgb[i * 3]);
                Assert.Equal(gray[i], rgb[i * 3 + 1]);
                Assert.Equal(gray[i], rgb[i * 3 + 2]);
            }
        }

        [Fact]
        public void LargeCmykJpeg_Decodes()
        {
            CorpusJpeg j = Load("perf_codecs_jpeg_cmyk.pdf")[0];
            var img = new JpegImage();
            img.Parse(j.Data);
            Assert.Equal(j.Width, img.Width);
            Assert.Equal(j.Height, img.Height);
            Assert.Equal(4, img.NumComponents);
            Assert.Equal(img.Width * img.Height * 3, img.GetData(img.Width, img.Height, forceRGB: true, isSourcePDF: true).Length);
        }

        [Fact]
        public void EveryDctStreamOfTheCorpus_DecodesWithTheDeclaredSize()
        {
            string dir = Path.Combine(CorpusJpegs.PdfJsDir, "test", "pdfs");
            int decoded = 0, sizeMismatch = 0;
            var failures = new List<string>();
            foreach (string pdf in Directory.GetFiles(dir, "*.pdf"))
            {
                // A few streams per file keep the run short.
                foreach (CorpusJpeg j in CorpusJpegs.Extract(pdf).Take(3))
                {
                    try
                    {
                        var img = new JpegImage();
                        img.Parse(j.Data);
                        // issue6413.pdf declares 1x1 for a 213x5 JPEG on purpose.
                        if (j.Width > 0 && j.File != "issue6413.pdf" && (img.Width != j.Width || img.Height != j.Height))
                        {
                            sizeMismatch++;
                            failures.Add(j + ": declared size differs from " + img.Width + "x" + img.Height);
                        }
                        int expected = ExpectedComponents(j.ColorSpace);
                        if (expected != 0 && expected != img.NumComponents) failures.Add(j + ": " + img.NumComponents + " components");
                        if ((long)img.Width * img.Height <= 1000000)
                        {
                            Assert.Equal(img.Width * img.Height * img.NumComponents,
                                img.GetData(img.Width, img.Height, isSourcePDF: true).Length);
                        }
                        decoded++;
                    }
                    catch (Exception e)
                    {
                        failures.Add(j + ": " + e.Message);
                    }
                }
            }
            Assert.True(decoded > 50, "only " + decoded + " JPEG streams decoded");
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(0, sizeMismatch);
        }

        [Fact]
        public void TruncatedCorpusJpeg_StillDecodesWithTheRightSize()
        {
            CorpusJpeg j = Load("cmykjpeg.pdf")[0];
            var cut = new byte[j.Data.Length / 2];
            Array.Copy(j.Data, cut, cut.Length);
            var img = new JpegImage();
            img.Parse(cut);
            Assert.Equal(200, img.Width);
            Assert.Equal(150, img.Height);
            Assert.Equal(200 * 150 * 4, img.GetData(200, 150, isSourcePDF: true).Length);
        }
    }
}
