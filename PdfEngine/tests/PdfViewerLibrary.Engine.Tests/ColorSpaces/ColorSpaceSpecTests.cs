using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.ColorSpaces
{
    /// <summary>Port of pdf.js test/unit/colorspace_spec.js.</summary>
    public class ColorSpaceSpecTests
    {
        // JS Float32Array([0.1]) read back as numbers.
        private static double[] F(params float[] v)
        {
            var d = new double[v.Length];
            for (int i = 0; i < v.Length; i++) d[i] = v[i];
            return d;
        }

        private static ColorSpace Parse(object cs, FakeXRef xref, GlobalColorSpaceCache global = null,
            LocalColorSpaceCache local = null, Dict resources = null)
        {
            return ColorSpaceUtils.Parse(cs, xref, resources ?? new Dict(), new PdfFunctionFactory(xref),
                global ?? new GlobalColorSpaceCache(), local ?? new LocalColorSpaceCache());
        }

        private static List<object> Doubles(params double[] v)
        {
            var l = new List<object>();
            foreach (double d in v) l.Add(PdfNumber.Normalize(d));
            return l;
        }

        // ColorSpace.isDefaultDecode

        [Fact]
        public void IsDefaultDecode_TrueWhenDecodeIsNotAnArray()
        {
            Assert.True(ColorSpace.IsDefaultDecodeMap(null, 0));
        }

        [Fact]
        public void IsDefaultDecode_TrueWhenLengthIsTooShort()
        {
            Assert.True(ColorSpace.IsDefaultDecodeMap(new double[] { 0 }, 1));
        }

        [Fact]
        public void IsDefaultDecode_TooLongMapIsTruncated()
        {
            Assert.True(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 1, 0 }, 1));
            Assert.False(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 0, 0 }, 1));
        }

        [Fact]
        public void IsDefaultDecode_MatchesDefaultDecodeMap()
        {
            Assert.True(ColorSpace.IsDefaultDecodeMap(new double[0], 0));

            Assert.False(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 0 }, 1));
            Assert.True(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 1 }, 1));

            Assert.True(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 1, 0, 1, 0, 1 }, 3));
            Assert.False(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 1, 0, 1, 1, 1 }, 3));

            Assert.True(ColorSpace.IsDefaultDecodeMap(new double[] { 0, 1, 0, 1, 0, 1, 0, 1 }, 4));
            Assert.False(ColorSpace.IsDefaultDecodeMap(new double[] { 1, 0, 0, 1, 0, 1, 0, 1 }, 4));
        }

        // ColorSpace.getRgbItems

        [Fact]
        public void GetRgbItems_HonoursDestinationOffsetAndAlphaStride()
        {
            double[] src = F(0, 0.25f, 0.5f, 1, 0.75f, 0.5f, 0.1f, 0.2f, 0.3f);
            var dest = new byte[14];
            for (int i = 0; i < dest.Length; i++) dest[i] = 9;

            ColorSpaceUtils.Rgb.GetRgbItems(src, 3, dest, 1, 1);

            Assert.Equal(new byte[] { 9, 0, 64, 128, 9, 255, 191, 128, 9, 26, 51, 77, 9, 9 }, dest);
        }

        // ColorSpace caching

        [Fact]
        public void CachingByName()
        {
            var xref = new FakeXRef();
            var factory = new PdfFunctionFactory(xref);
            var global = new GlobalColorSpaceCache();
            var local = new LocalColorSpaceCache();

            ColorSpace Do(string name, GlobalColorSpaceCache g, LocalColorSpaceCache l)
            {
                return ColorSpaceUtils.Parse(N(name), xref, null, factory, g, l);
            }

            ColorSpace colorSpace1 = Do("Pattern", global, local);
            Assert.Equal("Pattern", colorSpace1.Name);
            ColorSpace colorSpace2 = Do("Pattern", global, local);
            Assert.Equal("Pattern", colorSpace2.Name);
            ColorSpace colorSpaceNonCached = Do("Pattern", new GlobalColorSpaceCache(), new LocalColorSpaceCache());
            Assert.Equal("Pattern", colorSpaceNonCached.Name);
            ColorSpace colorSpaceOther = Do("RGB", global, local);
            Assert.Equal("DeviceRGB", colorSpaceOther.Name);

            // These two must be identical if caching worked as intended.
            Assert.Same(colorSpace1, colorSpace2);
            Assert.NotSame(colorSpace1, colorSpaceNonCached);
            Assert.NotSame(colorSpace1, colorSpaceOther);
        }

        [Fact]
        public void CachingByRef()
        {
            var xref = new FakeXRef();
            Dict paramsCalGray = xref.D("WhitePoint", L(1, 1, 1), "BlackPoint", L(0, 0, 0), "Gamma", 2.0);
            Dict paramsCalRgb = xref.D("WhitePoint", L(1, 1, 1), "BlackPoint", L(0, 0, 0), "Gamma", L(1, 1, 1),
                "Matrix", L(1, 0, 0, 0, 1, 0, 0, 0, 1));
            Ref ref50 = xref.Add(50, L(N("CalGray"), paramsCalGray));
            Ref ref100 = xref.Add(100, L(N("CalRGB"), paramsCalRgb));
            var factory = new PdfFunctionFactory(xref);
            var global = new GlobalColorSpaceCache();
            var local = new LocalColorSpaceCache();

            ColorSpace colorSpace1 = ColorSpaceUtils.Parse(ref50, xref, null, factory, global, local);
            Assert.Equal("CalGray", colorSpace1.Name);
            ColorSpace colorSpace2 = ColorSpaceUtils.Parse(ref50, xref, null, factory, global, local);
            Assert.Equal("CalGray", colorSpace2.Name);
            ColorSpace colorSpaceNonCached = ColorSpaceUtils.Parse(ref50, xref, null, factory,
                new GlobalColorSpaceCache(), new LocalColorSpaceCache());
            Assert.Equal("CalGray", colorSpaceNonCached.Name);
            ColorSpace colorSpaceOther = ColorSpaceUtils.Parse(ref100, xref, null, factory, global, local);
            Assert.Equal("CalRGB", colorSpaceOther.Name);

            Assert.Same(colorSpace1, colorSpace2);
            Assert.NotSame(colorSpace1, colorSpaceNonCached);
            Assert.NotSame(colorSpace1, colorSpaceOther);
            Assert.Same(colorSpace1, global.GetByRef(ref50));
        }

        // DeviceGrayCS

        [Fact]
        public void DeviceGray_NameObject()
        {
            ColorSpace colorSpace = Parse(N("DeviceGray"), new FakeXRef());

            var testSrc = new byte[] { 27, 125, 250, 131 };
            var testDest = new byte[4 * 4 * 3];
            var expectedDest = Rep(new byte[][]
            {
                G(27), G(27), G(125), G(125), G(27), G(27), G(125), G(125),
                G(250), G(250), G(131), G(131), G(250), G(250), G(131), G(131)
            });
            colorSpace.FillRgb(testDest, 2, 2, 4, 4, 4, 8, testSrc, 0);

            Assert.Equal(new byte[] { 26, 26, 26 }, colorSpace.GetRgb(F(0.1f), 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        [Fact]
        public void DeviceGray_IndirectObject()
        {
            var xref = new FakeXRef();
            Ref cs = xref.Add(10, N("DeviceGray"));
            ColorSpace colorSpace = Parse(cs, xref);

            var testSrc = new byte[] { 27, 125, 250, 131 };
            var testDest = new byte[3 * 3 * 3];
            var expectedDest = Rep(new byte[][]
            {
                G(27), G(27), G(125), G(27), G(27), G(125), G(250), G(250), G(131)
            });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, testSrc, 0);

            Assert.Equal(new byte[] { 51, 51, 51 }, colorSpace.GetRgb(F(0.2f), 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        private static byte[] G(byte v) { return new[] { v, v, v }; }

        private static byte[] Rep(byte[][] pixels)
        {
            var list = new List<byte>();
            foreach (byte[] p in pixels) list.AddRange(p);
            return list.ToArray();
        }

        private static byte[] Px(params byte[] v) { return v; }

        // DeviceRgbCS

        private static readonly byte[] RgbSrc =
        {
            27, 125, 250,
            131, 139, 140,
            111, 25, 198,
            21, 147, 255
        };

        [Fact]
        public void DeviceRgb_NameObject()
        {
            ColorSpace colorSpace = Parse(N("DeviceRGB"), new FakeXRef());
            var testDest = new byte[4 * 4 * 3];
            byte[] a = Px(27, 125, 250), b = Px(131, 139, 140), c = Px(111, 25, 198), d = Px(21, 147, 255);
            byte[] expectedDest = Rep(new[] { a, a, b, b, a, a, b, b, c, c, d, d, c, c, d, d });
            colorSpace.FillRgb(testDest, 2, 2, 4, 4, 4, 8, RgbSrc, 0);

            Assert.Equal(new byte[] { 26, 51, 77 }, colorSpace.GetRgb(F(0.1f, 0.2f, 0.3f), 0));
            Assert.True(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        [Fact]
        public void DeviceRgb_IndirectObject()
        {
            var xref = new FakeXRef();
            Ref cs = xref.Add(10, N("DeviceRGB"));
            ColorSpace colorSpace = Parse(cs, xref);
            var testDest = new byte[3 * 3 * 3];
            byte[] a = Px(27, 125, 250), b = Px(131, 139, 140), c = Px(111, 25, 198), d = Px(21, 147, 255);
            byte[] expectedDest = Rep(new[] { a, a, b, a, a, b, c, c, d });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, RgbSrc, 0);

            Assert.Equal(new byte[] { 26, 51, 77 }, colorSpace.GetRgb(F(0.1f, 0.2f, 0.3f), 0));
            Assert.True(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        [Fact]
        public void DeviceRgb_UpscalesImagesWiderThan21845Pixels()
        {
            ColorSpace colorSpace = Parse(N("DeviceRGB"), new FakeXRef());
            // The last source pixel starts at byte offset 65997 (> 65535).
            const int width = 22000;
            var testSrc = new byte[width * 3];
            testSrc[(width - 1) * 3] = 10;
            testSrc[(width - 1) * 3 + 1] = 20;
            testSrc[(width - 1) * 3 + 2] = 30;
            var testDest = new byte[(width + 1) * 3];
            colorSpace.FillRgb(testDest, width, 1, width + 1, 1, 1, 8, testSrc, 0);
            var tail = new byte[6];
            Array.Copy(testDest, testDest.Length - 6, tail, 0, 6);
            Assert.Equal(new byte[] { 0, 0, 0, 10, 20, 30 }, tail);
        }

        // DeviceCmykCS

        private static readonly byte[] CmykSrc =
        {
            27, 125, 250, 128,
            131, 139, 140, 45,
            111, 25, 198, 78,
            21, 147, 255, 69
        };

        [Fact]
        public void DeviceCmyk_NameObject()
        {
            ColorSpace colorSpace = Parse(N("DeviceCMYK"), new FakeXRef());
            var testDest = new byte[4 * 4 * 3];
            byte[] a = Px(135, 81, 18), b = Px(114, 102, 97), c = Px(112, 144, 75), d = Px(188, 98, 27);
            byte[] expectedDest = Rep(new[] { a, a, b, b, a, a, b, b, c, c, d, d, c, c, d, d });
            colorSpace.FillRgb(testDest, 2, 2, 4, 4, 4, 8, CmykSrc, 0);

            Assert.Equal(new byte[] { 32, 28, 21 }, colorSpace.GetRgb(F(0.1f, 0.2f, 0.3f, 1), 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        [Fact]
        public void DeviceCmyk_IndirectObject()
        {
            var xref = new FakeXRef();
            Ref cs = xref.Add(10, N("DeviceCMYK"));
            ColorSpace colorSpace = Parse(cs, xref);
            var testDest = new byte[3 * 3 * 3];
            byte[] a = Px(135, 81, 18), b = Px(114, 102, 97), c = Px(112, 144, 75), d = Px(188, 98, 27);
            byte[] expectedDest = Rep(new[] { a, a, b, a, a, b, c, c, d });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, CmykSrc, 0);

            Assert.Equal(new byte[] { 32, 28, 21 }, colorSpace.GetRgb(F(0.1f, 0.2f, 0.3f, 1), 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        // CalGrayCS

        [Fact]
        public void CalGray_Array()
        {
            Dict p = new Dict();
            p.Set("WhitePoint", L(1, 1, 1));
            p.Set("BlackPoint", L(0, 0, 0));
            p.Set("Gamma", 2.0);
            ColorSpace colorSpace = Parse(L(N("CalGray"), p), new FakeXRef());

            var testSrc = new byte[] { 27, 125, 250, 131 };
            var testDest = new byte[4 * 4 * 3];
            byte[] expectedDest = Rep(new[]
            {
                G(25), G(25), G(143), G(143), G(25), G(25), G(143), G(143),
                G(251), G(251), G(149), G(149), G(251), G(251), G(149), G(149)
            });
            colorSpace.FillRgb(testDest, 2, 2, 4, 4, 4, 8, testSrc, 0);

            Assert.Equal(new byte[] { 255, 255, 255 }, colorSpace.GetRgb(F(1.0f), 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        // CalRGBCS

        [Fact]
        public void CalRgb_Array()
        {
            Dict p = new Dict();
            p.Set("WhitePoint", L(1, 1, 1));
            p.Set("BlackPoint", L(0, 0, 0));
            p.Set("Gamma", L(1, 1, 1));
            p.Set("Matrix", L(1, 0, 0, 0, 1, 0, 0, 0, 1));
            ColorSpace colorSpace = Parse(L(N("CalRGB"), p), new FakeXRef());

            var testDest = new byte[3 * 3 * 3];
            byte[] a = Px(0, 238, 255), b = Px(185, 196, 195), c = Px(235, 0, 243), d = Px(0, 255, 255);
            byte[] expectedDest = Rep(new[] { a, a, b, a, a, b, c, c, d });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, RgbSrc, 0);

            Assert.Equal(new byte[] { 0, 147, 151 }, colorSpace.GetRgb(F(0.1f, 0.2f, 0.3f), 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.Equal(expectedDest, testDest);
        }

        // LabCS

        [Fact]
        public void Lab_Array()
        {
            Dict p = new Dict();
            p.Set("WhitePoint", L(1, 1, 1));
            p.Set("BlackPoint", L(0, 0, 0));
            p.Set("Range", L(-100, 100, -100, 100));
            ColorSpace colorSpace = Parse(L(N("Lab"), p), new FakeXRef());

            var testSrc = new byte[]
            {
                27, 25, 50,
                31, 19, 40,
                11, 25, 98,
                21, 47, 55
            };
            var testDest = new byte[3 * 3 * 3];
            byte[] a = Px(0, 49, 101), b = Px(0, 53, 117), c = Px(0, 41, 40), d = Px(0, 43, 90);
            byte[] expectedDest = Rep(new[] { a, a, b, a, a, b, c, c, d });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, testSrc, 0);

            Assert.Equal(new byte[] { 188, 100, 61 }, colorSpace.GetRgb(new double[] { 55, 25, 35 }, 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.True(colorSpace.IsDefaultDecode(new double[] { 0, 1 }, 8));
            Assert.Equal(expectedDest, testDest);
        }

        // IndexedCS

        private static Stream Lookup()
        {
            return new Stream(new byte[] { 23, 155, 35, 147, 69, 93, 255, 109, 70 });
        }

        [Fact]
        public void Indexed_Array()
        {
            ColorSpace colorSpace = Parse(L(N("Indexed"), N("DeviceRGB"), 2, Lookup()), new FakeXRef());

            var testSrc = new byte[] { 2, 2, 0, 1 };
            var testDest = new byte[3 * 3 * 3];
            byte[] a = Px(255, 109, 70), b = Px(23, 155, 35), c = Px(147, 69, 93);
            byte[] expectedDest = Rep(new[] { a, a, a, a, a, a, b, b, c });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, testSrc, 0);

            Assert.Equal(new byte[] { 255, 109, 70 }, colorSpace.GetRgb(new double[] { 2 }, 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.True(colorSpace.IsDefaultDecode(new double[] { 0, 1 }, 1));
            Assert.Equal(expectedDest, testDest);
        }

        [Fact]
        public void Indexed_DownscalesImagesWiderThan21845Pixels()
        {
            ColorSpace colorSpace = Parse(L(N("Indexed"), N("DeviceRGB"), 2, Lookup()), new FakeXRef());
            // RGB byte offsets: 0, 60000, 120000. Only the last exceeds 65535.
            const int width = 60000;
            var testSrc = new byte[width];
            for (int i = 20000; i < 40000; i++) testSrc[i] = 1;
            for (int i = 40000; i < width; i++) testSrc[i] = 2;
            var testDest = new byte[3 * 4];
            var expectedDest = new byte[]
            {
                23, 155, 35, 0,
                147, 69, 93, 0,
                255, 109, 70, 0
            };
            colorSpace.FillRgb(testDest, width, 1, 3, 1, 1, 8, testSrc, 1);
            Assert.Equal(expectedDest, testDest);
        }

        // AlternateCS

        [Fact]
        public void Alternate_PostScriptTint()
        {
            var fnDict = new Dict();
            fnDict.Set("FunctionType", FunctionType.PostScriptCalculator);
            fnDict.Set("Domain", L(0.0, 1.0));
            fnDict.Set("Range", L(0.0, 1.0, 0.0, 1.0, 0.0, 1.0, 0.0, 1.0));
            fnDict.Set("Length", 58);
            var fn = new StringStream("{ dup 0.84 mul exch 0.00 exch dup 0.44 mul exch 0.21 mul }", fnDict);
            var xref = new FakeXRef();
            Ref fnRef = xref.Add(10, fn);
            ColorSpace colorSpace = Parse(L(N("Separation"), N("LogoGreen"), N("DeviceCMYK"), fnRef), xref);

            var testSrc = new byte[] { 27, 25, 50, 31 };
            var testDest = new byte[3 * 3 * 3];
            byte[] a = Px(226, 242, 241), b = Px(229, 244, 242), c = Px(203, 232, 229), d = Px(222, 241, 238);
            byte[] expectedDest = Rep(new[] { a, a, b, a, a, b, c, c, d });
            colorSpace.FillRgb(testDest, 2, 2, 3, 3, 3, 8, testSrc, 0);

            Assert.Equal(new byte[] { 228, 243, 242 }, colorSpace.GetRgb(new double[] { 0.1 }, 0));
            Assert.False(colorSpace.IsPassthrough(8));
            Assert.True(colorSpace.IsDefaultDecode(new double[] { 0, 1 }, 8));
            Assert.Equal(expectedDest, testDest);
        }

        [Fact]
        public void Alternate_SampledFunctionWithDegenerateDomain()
        {
            var fnDict = new Dict();
            fnDict.Set("FunctionType", FunctionType.Sampled);
            fnDict.Set("Domain", L(0, 1, 0, 0, 0, 1));
            fnDict.Set("Range", L(0, 1, 0, 1, 0, 1, 0, 1));
            fnDict.Set("Size", L(2, 2, 2));
            fnDict.Set("BitsPerSample", 8);
            // Samples are ordered with the first input varying fastest, i.e. index = spot + 2 * (none + 2 * black);
            // the /None input has no effect.
            var samples = new List<byte>();
            for (int index = 0; index < 8; index++)
            {
                int spot = index & 1;
                int black = (index >> 2) & 1;
                samples.AddRange(new[] { (byte)(spot * 255), (byte)(spot * 51), (byte)(spot * 184), (byte)(black * 255) });
            }
            var xref = new FakeXRef();
            Ref fnRef = xref.Add(10, new Stream(samples.ToArray(), 0, samples.Count, fnDict));
            ColorSpace colorSpace = Parse(
                L(N("DeviceN"), L(N("Spot"), N("None"), N("Black")), N("DeviceCMYK"), fnRef), xref);

            Assert.Equal(new byte[] { 123, 195, 175 }, colorSpace.GetRgb(new double[] { 0.5, 0, 0 }, 0));
            Assert.Equal(new byte[] { 44, 46, 53 }, colorSpace.GetRgb(new double[] { 0, 0, 1 }, 0));
        }
    }
}
