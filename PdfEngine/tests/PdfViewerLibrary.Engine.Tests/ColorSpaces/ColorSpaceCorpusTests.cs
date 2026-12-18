using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.ColorSpaces
{
    /// <summary>Colour spaces and functions of pdf.js corpus files, resolved through the catalog and page resources.</summary>
    public class ColorSpaceCorpusTests
    {
        private sealed class Context
        {
            public PdfFile File;
            public Dict Resources;
            public PdfFunctionFactory Factory;
            public GlobalColorSpaceCache Global = new GlobalColorSpaceCache();
            public LocalColorSpaceCache Local = new LocalColorSpaceCache();

            public ColorSpace Parse(string name)
            {
                return ColorSpaceUtils.Parse(Name.Get(name), File.Xref, Resources, Factory, Global, Local);
            }

            public object Raw(string name)
            {
                return ((Dict)Resources.Get("ColorSpace")).Get(name);
            }
        }

        private static Context Open(string file, int pageIndex = 0)
        {
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf(file));
            Page page = pdf.Catalog.GetPage(pageIndex);
            return new Context { File = pdf, Resources = page.Resources, Factory = new PdfFunctionFactory(pdf.Xref) };
        }

        private static double[] D(params double[] v) { return v; }

        private static byte[] Rgb(ColorSpace cs, params double[] src) { return cs.GetRgb(src, 0); }

        // Palette bytes of an Indexed colour space as stored in the file (string or stream).
        private static byte[] Palette(object lookup)
        {
            var s = lookup as string;
            if (s != null) return CoreUtils.StringToBytes(s);
            return ((BaseStream)lookup).GetBytes();
        }

        [Fact]
        public void IndexedWithIccBasedBase_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            ColorSpace cs = c.Parse("Indexed");
            Assert.IsType<IndexedCS>(cs);
            Assert.Equal(63, ((IndexedCS)cs).HighVal);

            var raw = (List<object>)c.Raw("Indexed");
            byte[] palette = Palette(c.File.Xref.FetchIfRef(raw[3]));
            Assert.True(palette.Length >= 64 * 3);
            // The ICCBased base (/Alternate /DeviceRGB, no ICC engine) is a plain pass-through of the palette.
            for (int index = 0; index < 64; index += 7)
            {
                Assert.Equal(new[] { palette[index * 3], palette[index * 3 + 1], palette[index * 3 + 2] }, Rgb(cs, index));
            }
            // The page uses indices 31, 29, 9, 34 and 58.
            Assert.Equal(new[] { palette[93], palette[94], palette[95] }, Rgb(cs, 31));
            // Out-of-range indices clamp to the last entry.
            Assert.Equal(new[] { palette[189], palette[190], palette[191] }, Rgb(cs, 1000));
        }

        [Fact]
        public void IccBasedColorSpaces_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            // /N 3 /Alternate /DeviceRGB and /N 1 /Alternate /DeviceGray.
            Assert.Same(ColorSpaceUtils.Rgb, c.Parse("ICCRGB"));
            Assert.Same(ColorSpaceUtils.Gray, c.Parse("ICCGray"));
            Assert.Equal(new byte[] { 234, 168, 255 }, Rgb(c.Parse("ICCRGB"), 0.9191, 0.6592, 0.9983));
            Assert.Equal(new byte[] { 51, 51, 51 }, Rgb(c.Parse("ICCGray"), 0.2));
        }

        [Fact]
        public void SeparationWithPostScriptTint_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            var cs = (AlternateCS)c.Parse("SpotPS");
            Assert.Equal(1, cs.NumComps);
            Assert.Same(ColorSpaceUtils.Rgb, cs.Base);
            Assert.Equal(1, cs.TintFn.NumInputs);
            Assert.Equal(3, cs.TintFn.NumOutputs);
            // { dup 1 exch sub exch dup 0.5 mul 0.5 add exch 0.3 mul 0.6 add } gives (1 - t, 0.5 t + 0.5, 0.3 t + 0.6).
            Assert.Equal(new byte[] { 255, 128, 153 }, Rgb(cs, 0));
            // The tint is stored as a float: 0.9f * 255 = 229.4999.
            Assert.Equal(new byte[] { 0, 255, 229 }, Rgb(cs, 1));
            Assert.Equal(new byte[] { 178, 166, 176 }, Rgb(cs, 0.3));
            Assert.Equal(new[] { 0.7, 0.65, 0.69 }, Round(cs.TintFn.Evaluate(0.3)));
        }

        [Fact]
        public void SeparationWithExponentialTint_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            var cs = (AlternateCS)c.Parse("SpotExp");
            Assert.Same(ColorSpaceUtils.DeviceCmyk, cs.Base);
            // C0 = [0 0 0 0], C1 = [0 0.55 0.95 0], N = 1.
            Assert.Equal(new byte[] { 255, 255, 255 }, Rgb(cs, 0));
            double t = 0.22;
            double[] cmyk = { 0, (float)(t * 0.55), (float)(t * 0.95), 0 };
            Assert.Equal(Rgb(ColorSpaceUtils.DeviceCmyk, cmyk), Rgb(cs, t));
            Assert.Equal(Rgb(ColorSpaceUtils.DeviceCmyk, 0, (float)0.55, (float)0.95, 0), Rgb(cs, 1));
            // More ink means a darker, more saturated colour.
            byte[] light = Rgb(cs, 0.1), dark = Rgb(cs, 0.9);
            Assert.True(dark[1] < light[1] && dark[2] < light[2]);
        }

        [Fact]
        public void SeparationWithSampledTint_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            var cs = (AlternateCS)c.Parse("SpotSampled");
            var raw = (List<object>)c.Raw("SpotSampled");
            var stream = (BaseStream)c.File.Xref.FetchIfRef(raw[3]);
            byte[] samples = stream.PeekBytes(0);
            // 32 samples of 3 bytes: the tint k / 31 is exactly sample k.
            Assert.Equal(96, samples.Length);
            for (int k = 0; k < 32; k++)
            {
                Assert.Equal(new[] { samples[3 * k], samples[3 * k + 1], samples[3 * k + 2] }, Rgb(cs, k / 31.0));
            }
            // Midway between samples 10 and 11 gives the (rounded) average.
            double[] mid = cs.TintFn.Evaluate(10.5 / 31);
            for (int ch = 0; ch < 3; ch++)
            {
                Assert.Equal((samples[30 + ch] + samples[33 + ch]) / 2.0 / 255, mid[ch], 9);
            }
            Assert.Equal(0, stream.Pos);
        }

        [Fact]
        public void DeviceNWithPostScriptTint_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            var cs = (AlternateCS)c.Parse("DeviceN");
            Assert.Equal(3, cs.NumComps);
            Assert.Same(ColorSpaceUtils.DeviceCmyk, cs.Base);
            // The program is also in the pdf.js oracle data; for inputs (0.6387, 0.5995, 0.1571) the original
            // interpreter returns (0.63478, 0.4796, 0.22987, 0).
            double[] tint = cs.TintFn.Evaluate(0.6387, 0.5995, 0.1571);
            Assert.Equal(new[] { 0.63478, 0.4796, 0.22987, 0 }, Round(tint));
            Assert.Equal(Rgb(ColorSpaceUtils.DeviceCmyk, Float(tint)), Rgb(cs, 0.6387, 0.5995, 0.1571));
        }

        [Fact]
        public void CalibratedAndLabColorSpaces_PerfStructureFills()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            ColorSpace calRgb = c.Parse("CalRGB");
            Assert.IsType<CalRGBCS>(calRgb);
            Assert.Equal(new byte[] { 0, 0, 0 }, Rgb(calRgb, 0, 0, 0));
            byte[] white = Rgb(calRgb, 1, 1, 1);
            foreach (byte b in white) Assert.True(b >= 250);

            ColorSpace lab = c.Parse("Lab");
            Assert.IsType<LabCS>(lab);
            Assert.False(lab.UsesZeroToOneRange);
            Assert.Equal(new byte[] { 0, 0, 0 }, Rgb(lab, 0, 0, 0));
            byte[] labWhite = Rgb(lab, 100, 0, 0);
            foreach (byte b in labWhite) Assert.True(b >= 250);
            // A saturated blue-ish colour used by the page: L*85.8 a*-61 b*-93.9.
            byte[] blueish = Rgb(lab, 85.8124, -60.9926, -93.8684);
            Assert.True(blueish[2] > blueish[0]);
        }

        [Fact]
        public void IndexedColorSpaceWithOutOfRangeIndices()
        {
            Context c = Open("IndexedCS_negative_and_high.pdf");
            ColorSpace cs = c.Parse("Cs1");
            var indexed = Assert.IsType<IndexedCS>(cs);
            Assert.Equal(7, indexed.HighVal);
            var raw = (List<object>)c.Raw("Cs1");
            byte[] palette = Palette(c.File.Xref.FetchIfRef(raw[3]));
            Assert.True(palette.Length >= 24);
            for (int i = 0; i < 8; i++)
            {
                Assert.Equal(new[] { palette[3 * i], palette[3 * i + 1], palette[3 * i + 2] }, Rgb(cs, i));
            }
            // Negative and too high indices clamp to the first and last entry.
            Assert.Equal(new[] { palette[0], palette[1], palette[2] }, Rgb(cs, -1));
            Assert.Equal(new[] { palette[0], palette[1], palette[2] }, Rgb(cs, -100));
            Assert.Equal(new[] { palette[21], palette[22], palette[23] }, Rgb(cs, 8));
            Assert.Equal(new[] { palette[21], palette[22], palette[23] }, Rgb(cs, 255));

            // The same through the image-sample path.
            var dest = new byte[3 * 4];
            cs.GetRgbBuffer(new byte[] { 0, 7, 8, 200 }, 0, 4, dest, 0, 8, 0);
            var expected = new byte[12];
            foreach (int i in new[] { 0, 1, 2, 3 })
            {
                int idx = new[] { 0, 7, 7, 7 }[i];
                Array.Copy(palette, idx * 3, expected, i * 3, 3);
            }
            Assert.Equal(expected, dest);
        }

        [Fact]
        public void DeviceNWithIccBasedAlternateAndSampledTint_DeviceN()
        {
            Context c = Open("devicen.pdf");
            var cs = (AlternateCS)c.Parse("CS0");
            Assert.Equal(3, cs.NumComps);
            // /ICCBased with /N 3 /Alternate /DeviceRGB.
            Assert.Same(ColorSpaceUtils.Rgb, cs.Base);
            Assert.Equal(3, cs.TintFn.NumInputs);
            Assert.Equal(3, cs.TintFn.NumOutputs);
            foreach (double[] color in new[] { D(0, 0, 0), D(1, 1, 1), D(1, 0, 0), D(0.25, 0.5, 0.75) })
            {
                double[] tint = cs.TintFn.Evaluate(color);
                Assert.Equal(Rgb(ColorSpaceUtils.Rgb, Float(tint)), Rgb(cs, color));
            }
        }

        [Fact]
        public void DeviceNWithDegenerateDomain_DeviceNNoneZeroDomain()
        {
            Context c = Open("devicen-none-zero-domain.pdf");
            var cs = (AlternateCS)c.Parse("CS0");
            Assert.Equal(3, cs.NumComps);
            Assert.Same(ColorSpaceUtils.DeviceCmyk, cs.Base);
            Assert.Equal(new byte[] { 123, 195, 175 }, Rgb(cs, 0.5, 0, 0));
            Assert.Equal(new byte[] { 44, 46, 53 }, Rgb(cs, 0, 0, 1));
            // The /None colorant (zero-width domain) has no effect.
            Assert.Equal(Rgb(cs, 0.5, 0, 0), Rgb(cs, 0.5, 1, 0));
            Assert.Equal(Rgb(cs, 0.5, 0, 0), Rgb(cs, 0.5, 0.7, 0));
        }

        [Fact]
        public void SeparationWithCalculatorTintAndComplexStack_Issue5470()
        {
            Context c = Open("issue5470.pdf");
            var cs = (AlternateCS)c.Parse("R14");
            Assert.Equal(1, cs.NumComps);
            Assert.Same(ColorSpaceUtils.Rgb, cs.Base);
            // { dup 0 ge { dup 1 sub abs 0.005 lt { pop 0.934 0.1935 0.1406 -5 } if } if 0 ge { 1 0 0 } if }
            Assert.Equal(new byte[] { 255, 0, 0 }, Rgb(cs, 0.5));
            Assert.Equal(new byte[] { 238, 49, 36 }, Rgb(cs, 1));
            Assert.Equal(new byte[] { 255, 0, 0 }, Rgb(cs, 0));
        }

        [Fact]
        public void DeviceNOverCalRgbWithCalculatorTint_Issue17065()
        {
            Context c = Open("issue17065.pdf");
            var cs = (AlternateCS)c.Parse("oklab");
            Assert.Equal(3, cs.NumComps);
            Assert.IsType<CalRGBCS>(cs.Base);
            Assert.Equal(3, cs.TintFn.NumInputs);
            foreach (double[] color in new[] { D(0, 0, 0), D(1, 0, 0), D(0.5, 0.2, 0.7) })
            {
                double[] tint = cs.TintFn.Evaluate(color);
                Assert.Equal(Rgb(cs.Base, Float(tint)), Rgb(cs, color));
            }
        }

        [Fact]
        public void DeviceNWithSingleName_PersonWithDog()
        {
            Context c = Open("personwithdog.pdf");
            ColorSpace cs = c.Parse("CS0");
            Assert.IsType<AlternateCS>(cs);
            Assert.Equal(1, cs.NumComps);
            Assert.Equal(3, Rgb(cs, 0.5).Length);
        }

        [Fact]
        public void CachesAreSharedThroughTheResources()
        {
            Context c = Open("perf_structure_colorspace_fills.pdf");
            ColorSpace a = c.Parse("SpotPS");
            Assert.Same(a, c.Parse("SpotPS"));
            Assert.Same(c.Local.GetByName("SpotPS"), a);
            // The ICCBased space of the Indexed base is not referenced, so nothing is cached globally by reference.
            Assert.NotSame(a, c.Parse("SpotExp"));
        }

        private static double[] Float(double[] v)
        {
            var r = new double[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = (float)v[i];
            return r;
        }

        private static double[] Round(double[] v)
        {
            var r = new double[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = Math.Round(v[i], 6);
            return r;
        }

        // Robustness over the whole corpus: every colour space of the first page either parses or fails with a PDF error.

        [Fact]
        public void ParsesTheColorSpacesOfCorpusFirstPages()
        {
            int parsed = 0, failed = 0, files = 0;
            var unexpected = new List<string>();
            foreach (string path in Directory.GetFiles(Corpus.PdfsDir(), "*.pdf"))
            {
                if (new FileInfo(path).Length > 3000000) continue;
                PdfFile pdf;
                Dict resources;
                try
                {
                    pdf = PdfFile.Open(File.ReadAllBytes(path));
                    if (pdf.Catalog.NumPages < 1) continue;
                    resources = pdf.Catalog.GetPage(0).Resources;
                }
                catch (Exception)
                {
                    continue;
                }
                files++;
                try
                {
                    var csDict = resources.Get("ColorSpace") as Dict;
                    if (csDict == null) continue;
                    var factory = new PdfFunctionFactory(pdf.Xref);
                    var global = new GlobalColorSpaceCache();
                    var local = new LocalColorSpaceCache();
                    foreach (string key in csDict.GetKeys())
                    {
                        try
                        {
                            ColorSpace cs = ColorSpaceUtils.Parse(Name.Get(key), pdf.Xref, resources, factory, global, local);
                            Assert.NotNull(cs);
                            if (cs.NumComps >= 1 && cs.NumComps <= 8)
                            {
                                var src = new double[cs.NumComps];
                                for (int i = 0; i < src.Length; i++) src[i] = 0.5;
                                Assert.Equal(3, cs.GetRgb(src, 0).Length);
                            }
                            parsed++;
                        }
                        catch (PdfException)
                        {
                            failed++;
                        }
                    }
                }
                catch (PdfException)
                {
                }
                catch (Exception e)
                {
                    unexpected.Add(Path.GetFileName(path) + ": " + e.GetType().Name + " " + e.Message);
                }
            }
            Assert.True(files > 100, "corpus files scanned: " + files);
            Assert.True(parsed > 20, "colour spaces parsed: " + parsed);
            Assert.Empty(unexpected);
        }
    }
}
