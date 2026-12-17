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
    /// <summary>Colour space parsing, resource lookup, fallbacks and image conversion beyond the pdf.js spec.</summary>
    public class ColorSpaceParsingTests
    {
        private static ColorSpace Parse(object cs, FakeXRef xref, Dict resources = null, GlobalColorSpaceCache global = null,
            LocalColorSpaceCache local = null)
        {
            return ColorSpaceUtils.Parse(cs, xref, resources, new PdfFunctionFactory(xref),
                global ?? new GlobalColorSpaceCache(), local ?? new LocalColorSpaceCache());
        }

        private static ColorSpace Parse(object cs)
        {
            return Parse(cs, new FakeXRef());
        }

        private static Stream IccStream(FakeXRef xref, int n, object alternate = null)
        {
            var d = xref.D("N", n);
            if (alternate != null) d.Set("Alternate", alternate);
            return new Stream(new byte[] { 1, 2, 3, 4 }, 0, 4, d);
        }

        // Names, abbreviations and resources.

        [Theory]
        [InlineData("DeviceGray", "DeviceGray")]
        [InlineData("G", "DeviceGray")]
        [InlineData("DeviceRGB", "DeviceRGB")]
        [InlineData("RGB", "DeviceRGB")]
        [InlineData("DeviceRGBA", "DeviceRGBA")]
        [InlineData("DeviceCMYK", "DeviceCMYK")]
        [InlineData("CMYK", "DeviceCMYK")]
        [InlineData("Pattern", "Pattern")]
        public void ParsesDeviceNames(string name, string expected)
        {
            Assert.Equal(expected, Parse(N(name)).Name);
        }

        [Fact]
        public void DeviceSpacesAreSingletons()
        {
            Assert.Same(ColorSpaceUtils.Gray, Parse(N("G")));
            Assert.Same(ColorSpaceUtils.Rgb, Parse(L(N("DeviceRGB"))));
            Assert.Same(ColorSpaceUtils.DeviceCmyk, Parse(L(N("CMYK"))));
            Assert.Same(ColorSpaceUtils.Rgba, Parse(N("DeviceRGBA")));
        }

        [Fact]
        public void ResolvesNamesThroughTheResourcesColorSpaceDictionary()
        {
            var xref = new FakeXRef();
            Ref calRef = xref.Add(7, L(N("CalGray"), xref.D("WhitePoint", L(0.95, 1, 1.09), "Gamma", 2.2)));
            Dict resources = xref.D("ColorSpace", xref.D("Cs1", calRef, "Cs2", N("DeviceCMYK"), "Cs3", N("Cs2")));

            Assert.Equal("CalGray", Parse(N("Cs1"), xref, resources).Name);
            Assert.Same(ColorSpaceUtils.DeviceCmyk, Parse(N("Cs2"), xref, resources));
            // A name that resolves to another name.
            Assert.Same(ColorSpaceUtils.DeviceCmyk, Parse(N("Cs3"), xref, resources));
        }

        [Fact]
        public void UnknownNamesFallBackToGray()
        {
            var xref = new FakeXRef();
            Assert.Same(ColorSpaceUtils.Gray, Parse(N("Nope"), xref));
            Assert.Same(ColorSpaceUtils.Gray, Parse(N("Nope"), xref, xref.D("ColorSpace", xref.D())));
            Assert.Same(ColorSpaceUtils.Gray, Parse(L(N("Whatever"), 1), xref));
            Assert.Same(ColorSpaceUtils.Gray, Parse(42, xref));
        }

        [Fact]
        public void CircularNamesAreRejected()
        {
            var xref = new FakeXRef();
            Dict resources = xref.D("ColorSpace", xref.D("A", N("B"), "B", N("A")));
            var ex = Assert.Throws<FormatError>(() => Parse(N("A"), xref, resources));
            Assert.StartsWith("Circular color space", ex.Message);
        }

        [Fact]
        public void CircularReferencesAreRejected()
        {
            var xref = new FakeXRef();
            Ref a = Ref.Get(20, 0);
            xref.Add(20, L(N("Indexed"), a, 1, "abcdef"));
            Assert.Throws<FormatError>(() => Parse(a, xref));
        }

        [Fact]
        public void NameLookupsAreCachedLocally()
        {
            var xref = new FakeXRef();
            Dict resources = xref.D("ColorSpace", xref.D("Cs1", L(N("Lab"), xref.D("WhitePoint", L(0.95, 1, 1.09)))));
            var local = new LocalColorSpaceCache();
            ColorSpace a = Parse(N("Cs1"), xref, resources, null, local);
            ColorSpace b = Parse(N("Cs1"), xref, resources, null, local);
            Assert.Same(a, b);
            Assert.Same(a, local.GetByName("Cs1"));
            Assert.NotSame(a, Parse(N("Cs1"), xref, resources));
        }

        [Fact]
        public void SubColorSpacesByReferenceAreCachedGlobally()
        {
            var xref = new FakeXRef();
            Ref calRef = xref.Add(7, L(N("CalGray"), xref.D("WhitePoint", L(1, 1, 1))));
            var global = new GlobalColorSpaceCache();
            Parse(L(N("Indexed"), calRef, 1, "ab"), xref, null, global);
            Assert.NotNull(global.GetByRef(calRef));
            Assert.Equal("CalGray", global.GetByRef(calRef).Name);
        }

        [Fact]
        public void MalformedColorSpaceArraysAreRejected()
        {
            Assert.Throws<FormatError>(() => Parse(L()));
            Assert.Throws<FormatError>(() => Parse(L(5)));
            Assert.Throws<FormatError>(() => Parse(L(N("CalGray"))));
        }

        // ICCBased without an ICC engine.

        [Fact]
        public void IccBasedUsesTheDeviceSpaceMatchingN()
        {
            var xref = new FakeXRef();
            Assert.Same(ColorSpaceUtils.Gray, Parse(L(N("ICCBased"), IccStream(xref, 1)), xref));
            Assert.Same(ColorSpaceUtils.Rgb, Parse(L(N("ICCBased"), IccStream(xref, 3)), xref));
            Assert.Same(ColorSpaceUtils.DeviceCmyk, Parse(L(N("ICCBased"), IccStream(xref, 4)), xref));
            // An unsupported number of components falls back to gray.
            Assert.Same(ColorSpaceUtils.Gray, Parse(L(N("ICCBased"), IccStream(xref, 2)), xref));
        }

        [Fact]
        public void IccBasedUsesTheAlternateWhenItHasTheRightNumberOfComponents()
        {
            var xref = new FakeXRef();
            Dict lab = xref.D("WhitePoint", L(0.95, 1, 1.09));
            Stream icc = IccStream(xref, 3, L(N("Lab"), lab));
            Assert.Equal("Lab", Parse(L(N("ICCBased"), icc), xref).Name);

            // N=1 with an alternate of three components: the alternate is ignored.
            Assert.Same(ColorSpaceUtils.Gray, Parse(L(N("ICCBased"), IccStream(xref, 1, N("DeviceRGB"))), xref));
            // A pattern alternate never matches.
            Assert.Same(ColorSpaceUtils.Rgb, Parse(L(N("ICCBased"), IccStream(xref, 3, N("Pattern"))), xref));
        }

        [Fact]
        public void IccBasedAlternateByReferenceIsCachedGlobally()
        {
            var xref = new FakeXRef();
            Ref altRef = xref.Add(30, L(N("Lab"), xref.D("WhitePoint", L(0.95, 1, 1.09))));
            Ref iccRef = xref.Add(31, IccStream(xref, 3, altRef));
            var global = new GlobalColorSpaceCache();
            ColorSpace cs = Parse(L(N("ICCBased"), iccRef), xref, null, global);
            Assert.Equal("Lab", cs.Name);
            Assert.Same(cs, global.GetByRef(altRef));
        }

        [Fact]
        public void IccBasedWithoutProfileStreamIsRejected()
        {
            Assert.Throws<FormatError>(() => Parse(L(N("ICCBased"), 5)));
        }

        // Pattern, Indexed, Separation, DeviceN.

        [Fact]
        public void PatternWithBaseColorSpace()
        {
            var pattern = (PatternCS)Parse(L(N("Pattern"), N("DeviceRGB")));
            Assert.Same(ColorSpaceUtils.Rgb, pattern.Base);
            Assert.Null(((PatternCS)Parse(L(N("Pattern")))).Base);
            Assert.Equal(-1, pattern.NumComps);
            Assert.Throws<InvalidOperationException>(() => pattern.IsDefaultDecode(new double[] { 0, 1 }, 8));
            Assert.Throws<InvalidOperationException>(() => pattern.GetRgb(new double[] { 0 }, 0));
        }

        [Fact]
        public void IndexedWithStringLookupRoundsAndClampsIndices()
        {
            // Four RGB entries as a PDF string; "I" is the inline-image abbreviation.
            string lookup = "\u0001\u0002\u0003" + "\u0010\u0020\u0030" + "\u00ff\u0000\u0080" + "\u0007\u0008\u0009";
            ColorSpace cs = Parse(L(N("I"), N("RGB"), 3, lookup));
            Assert.Equal(1, cs.NumComps);
            Assert.Equal(new byte[] { 0x10, 0x20, 0x30 }, cs.GetRgb(new double[] { 1 }, 0));
            Assert.Equal(new byte[] { 0xff, 0x00, 0x80 }, cs.GetRgb(new double[] { 2 }, 0));
            // Math.round semantics: halves round up; out-of-range indices are clamped to [0, hival].
            Assert.Equal(new byte[] { 0xff, 0x00, 0x80 }, cs.GetRgb(new double[] { 1.5 }, 0));
            Assert.Equal(new byte[] { 0x10, 0x20, 0x30 }, cs.GetRgb(new double[] { 1.49 }, 0));
            Assert.Equal(new byte[] { 1, 2, 3 }, cs.GetRgb(new double[] { -7 }, 0));
            Assert.Equal(new byte[] { 7, 8, 9 }, cs.GetRgb(new double[] { 99 }, 0));
            Assert.Equal(new byte[] { 0, 0, 0 }, cs.GetRgb(new double[] { double.NaN }, 0));
        }

        [Fact]
        public void IndexedClampsHiValTo255AndPadsAShortLookup()
        {
            ColorSpace cs = Parse(L(N("Indexed"), N("DeviceGray"), 1000, "\u0040\u0080"));
            Assert.Equal(new byte[] { 0x40, 0x40, 0x40 }, cs.GetRgb(new double[] { 0 }, 0));
            Assert.Equal(new byte[] { 0x80, 0x80, 0x80 }, cs.GetRgb(new double[] { 1 }, 0));
            // The lookup table is shorter than hival + 1 entries: the rest is zero.
            Assert.Equal(new byte[] { 0, 0, 0 }, cs.GetRgb(new double[] { 200 }, 0));
            Assert.Equal(new byte[] { 0, 0, 0 }, cs.GetRgb(new double[] { 255 }, 0));
            Assert.Equal(new byte[] { 0, 0, 0 }, cs.GetRgb(new double[] { 5000 }, 0));
        }

        [Fact]
        public void IndexedOverCmykUsesThePolynomialConversion()
        {
            // One CMYK entry: pure black (0, 0, 0, 255).
            ColorSpace cs = Parse(L(N("Indexed"), N("DeviceCMYK"), 0, "\u0000\u0000\u0000\u00ff"));
            Assert.Equal(ColorSpaceUtils.DeviceCmyk.GetRgb(new double[] { 0, 0, 0, 1 }, 0), cs.GetRgb(new double[] { 0 }, 0));
        }

        [Fact]
        public void IndexedRejectsAnUnknownLookupTable()
        {
            Assert.Throws<FormatError>(() => Parse(L(N("Indexed"), N("DeviceRGB"), 1, 12)));
        }

        [Fact]
        public void IndexedDefaultDecodeIsZeroToMaximumIndex()
        {
            ColorSpace cs = Parse(L(N("Indexed"), N("DeviceRGB"), 1, "abcdef"));
            Assert.True(cs.IsDefaultDecode(new double[] { 0, 255 }, 8));
            Assert.False(cs.IsDefaultDecode(new double[] { 0, 1 }, 8));
            Assert.True(cs.IsDefaultDecode(new double[] { 0, 15 }, 4));
            Assert.True(cs.IsDefaultDecode(new double[] { 1 }, 8)); // too short counts as default
            Assert.True(cs.IsDefaultDecode(new double[] { 5, 6 }, 0)); // invalid bpc counts as default
            Assert.True(cs.IsDefaultDecode(null, 8));
        }

        [Fact]
        public void SeparationWithExponentialTintToRgb()
        {
            var xref = new FakeXRef();
            Dict fn = xref.D("FunctionType", 2, "Domain", L(0, 1), "C0", L(1, 1, 1), "C1", L(1, 0, 0), "N", 1);
            ColorSpace cs = Parse(L(N("Separation"), N("Spot"), N("DeviceRGB"), fn), xref);
            Assert.Equal(1, cs.NumComps);
            Assert.Equal(new byte[] { 255, 255, 255 }, cs.GetRgb(new double[] { 0 }, 0));
            Assert.Equal(new byte[] { 255, 0, 0 }, cs.GetRgb(new double[] { 1 }, 0));
            // 0.5 * 255 = 127.5 rounds half to even.
            Assert.Equal(new byte[] { 255, 128, 128 }, cs.GetRgb(new double[] { 0.5 }, 0));
            Assert.Equal("#ff8080", cs.GetRgbHex(new double[] { 0.5 }, 0));
        }

        [Fact]
        public void SeparationAllAndNoneNamesAreJustSeparations()
        {
            var xref = new FakeXRef();
            Dict fn = xref.D("FunctionType", 2, "Domain", L(0, 1), "C0", L(0), "C1", L(1), "N", 1);
            ColorSpace cs = Parse(L(N("Separation"), N("All"), N("DeviceGray"), fn), xref);
            Assert.Equal(new byte[] { 255, 255, 255 }, cs.GetRgb(new double[] { 1 }, 0));
            Assert.Equal(new byte[] { 0, 0, 0 }, cs.GetRgb(new double[] { 0 }, 0));
        }

        [Fact]
        public void DeviceNCountsItsColorants()
        {
            var xref = new FakeXRef();
            Dict fn = xref.D("FunctionType", 2, "Domain", L(0, 1), "C0", L(0, 0, 0), "C1", L(1, 1, 1), "N", 1);
            var cs = (AlternateCS)Parse(L(N("DeviceN"), L(N("A"), N("B")), N("DeviceRGB"), fn), xref);
            Assert.Equal(2, cs.NumComps);
            Assert.Same(ColorSpaceUtils.Rgb, cs.Base);
            Assert.Equal(3, cs.TintFn.NumOutputs);
        }

        [Fact]
        public void AlternateBufferConversionMatchesItemConversion()
        {
            var xref = new FakeXRef();
            Dict fn = xref.D("FunctionType", 2, "Domain", L(0, 1), "C0", L(0, 0, 0, 0), "C1", L(0, 0.5, 1, 0.25), "N", 1);
            ColorSpace cs = Parse(L(N("Separation"), N("Spot"), N("DeviceCMYK"), fn), xref);
            var src = new byte[] { 0, 64, 128, 255, 17 };
            var dest = new byte[src.Length * 4];
            cs.GetRgbBuffer(src, 0, src.Length, dest, 0, 8, 1);
            for (int i = 0; i < src.Length; i++)
            {
                // The buffer path scales to a float tint and quantizes the CMYK result to 8 bits before the
                // base conversion; replay that through the item API.
                var tinted = new double[4];
                ((AlternateCS)cs).TintFn.Invoke(new double[] { (float)(src[i] / 255.0) }, 0, tinted, 0);
                var cmyk = new double[4];
                for (int c = 0; c < 4; c++) cmyk[c] = (byte)Math.Min(255, Math.Round((float)tinted[c] * 255.0, MidpointRounding.ToEven)) / 255.0;
                byte[] expected = ColorSpaceUtils.DeviceCmyk.GetRgb(cmyk, 0);
                Assert.Equal(expected, new[] { dest[i * 4], dest[i * 4 + 1], dest[i * 4 + 2] });
                Assert.Equal(0, dest[i * 4 + 3]);
            }
        }

        [Fact]
        public void AlternateOverLabBaseConvertsThroughTheBase()
        {
            var xref = new FakeXRef();
            Dict fn = xref.D("FunctionType", 2, "Domain", L(0, 1), "C0", L(100, 0, 0), "C1", L(0, 0, 0), "N", 1);
            Dict lab = xref.D("WhitePoint", L(0.9505, 1, 1.089), "Range", L(-100, 100, -100, 100));
            ColorSpace cs = Parse(L(N("Separation"), N("Spot"), L(N("Lab"), lab), fn), xref);
            Assert.False(((AlternateCS)cs).Base.UsesZeroToOneRange);
            byte[] white = cs.GetRgb(new double[] { 0 }, 0);
            byte[] black = cs.GetRgb(new double[] { 1 }, 0);
            // L*=100 is (near) white, L*=0 is black.
            Assert.True(white[0] > 240 && white[1] > 240 && white[2] > 240);
            Assert.Equal(new byte[] { 0, 0, 0 }, black);
            var dest = new byte[6];
            cs.GetRgbBuffer(new byte[] { 0, 255 }, 0, 2, dest, 0, 8, 0);
            Assert.Equal(new[] { white[0], white[1], white[2], black[0], black[1], black[2] }, dest);
        }

        // Calibrated and Lab validation.

        [Fact]
        public void CalGrayRequiresAValidWhitePoint()
        {
            var xref = new FakeXRef();
            Assert.Throws<FormatError>(() => Parse(L(N("CalGray"), xref.D()), xref));
            Assert.Throws<FormatError>(() => Parse(L(N("CalGray"), xref.D("WhitePoint", L(1, 2, 1))), xref));
            Assert.Throws<FormatError>(() => Parse(L(N("CalGray"), xref.D("WhitePoint", L(-1, 1, 1))), xref));
        }

        [Fact]
        public void CalGrayIgnoresInvalidGammaAndBlackPoint()
        {
            var xref = new FakeXRef();
            ColorSpace cs = Parse(L(N("CalGray"), xref.D("WhitePoint", L(1, 1, 1), "Gamma", 0.5, "BlackPoint", L(-1, 0, 0))), xref);
            // Gamma below 1 falls back to 1: linear gray.
            ColorSpace reference = Parse(L(N("CalGray"), xref.D("WhitePoint", L(1, 1, 1), "Gamma", 1)), xref);
            Assert.Equal(reference.GetRgb(new double[] { 0.4 }, 0), cs.GetRgb(new double[] { 0.4 }, 0));
        }

        [Fact]
        public void CalGrayGammaAffectsTheResult()
        {
            var xref = new FakeXRef();
            ColorSpace g1 = Parse(L(N("CalGray"), xref.D("WhitePoint", L(1, 1, 1))), xref);
            ColorSpace g3 = Parse(L(N("CalGray"), xref.D("WhitePoint", L(1, 1, 1), "Gamma", 3)), xref);
            Assert.True(g3.GetRgb(new double[] { 0.5 }, 0)[0] < g1.GetRgb(new double[] { 0.5 }, 0)[0]);
            Assert.Equal(new byte[] { 255, 255, 255 }, g3.GetRgb(new double[] { 1 }, 0));
            Assert.Equal(new byte[] { 0, 0, 0 }, g3.GetRgb(new double[] { 0 }, 0));
        }

        [Fact]
        public void CalRgbRequiresAValidWhitePointAndFallsBackOnBadGamma()
        {
            var xref = new FakeXRef();
            Assert.Throws<FormatError>(() => Parse(L(N("CalRGB"), xref.D()), xref));
            Assert.Throws<FormatError>(() => Parse(L(N("CalRGB"), xref.D("WhitePoint", L(1, 0.5, 1))), xref));
            ColorSpace bad = Parse(L(N("CalRGB"), xref.D("WhitePoint", L(1, 1, 1), "Gamma", L(-1, 1, 1))), xref);
            ColorSpace good = Parse(L(N("CalRGB"), xref.D("WhitePoint", L(1, 1, 1))), xref);
            Assert.Equal(good.GetRgb(new double[] { 0.2, 0.4, 0.6 }, 0), bad.GetRgb(new double[] { 0.2, 0.4, 0.6 }, 0));
        }

        [Fact]
        public void CalRgbOfIdentityMatrixHasWhiteAndBlackEndpoints()
        {
            var xref = new FakeXRef();
            ColorSpace cs = Parse(L(N("CalRGB"), xref.D("WhitePoint", L(0.9505, 1, 1.089), "Gamma", L(2.2, 2.2, 2.2),
                "Matrix", L(0.4124, 0.2126, 0.0193, 0.3576, 0.7152, 0.1192, 0.1805, 0.0722, 0.9505))), xref);
            Assert.Equal(new byte[] { 0, 0, 0 }, cs.GetRgb(new double[] { 0, 0, 0 }, 0));
            byte[] white = cs.GetRgb(new double[] { 1, 1, 1 }, 0);
            foreach (byte b in white) Assert.True(b >= 253);
        }

        [Fact]
        public void LabRequiresAWhitePointAndFallsBackOnABadRange()
        {
            var xref = new FakeXRef();
            Assert.Throws<FormatError>(() => Parse(L(N("Lab"), xref.D("Range", L(-100, 100, -100, 100))), xref));
            Assert.Throws<FormatError>(() => Parse(L(N("Lab"), xref.D("WhitePoint", L(1, 2, 1))), xref));
            ColorSpace bad = Parse(L(N("Lab"), xref.D("WhitePoint", L(0.9505, 1, 1.089), "Range", L(100, -100, 5, 1))), xref);
            ColorSpace good = Parse(L(N("Lab"), xref.D("WhitePoint", L(0.9505, 1, 1.089))), xref);
            double[] lab = { 60, 30, -40 };
            Assert.Equal(good.GetRgb(lab, 0), bad.GetRgb(lab, 0));
            Assert.False(good.UsesZeroToOneRange);
            Assert.True(good.IsDefaultDecode(new double[] { 3, 4, 5, 6, 7, 8 }, 8));
        }

        [Fact]
        public void LabClampsAAndBToTheRange()
        {
            var xref = new FakeXRef();
            ColorSpace cs = Parse(L(N("Lab"), xref.D("WhitePoint", L(0.9505, 1, 1.089), "Range", L(-50, 50, -50, 50))), xref);
            Assert.Equal(cs.GetRgb(new double[] { 50, 50, 50 }, 0), cs.GetRgb(new double[] { 50, 500, 500 }, 0));
            Assert.Equal(cs.GetRgb(new double[] { 50, -50, -50 }, 0), cs.GetRgb(new double[] { 50, -500, -500 }, 0));
        }

        // Buffers and images.

        [Fact]
        public void GetRgbBufferLeavesAlphaBytesAlone()
        {
            var dest = new byte[] { 9, 9, 9, 77, 9, 9, 9, 88 };
            ColorSpaceUtils.Gray.GetRgbBuffer(new byte[] { 255, 0 }, 0, 2, dest, 0, 8, 1);
            Assert.Equal(new byte[] { 255, 255, 255, 77, 0, 0, 0, 88 }, dest);
        }

        [Fact]
        public void GetRgbBufferScalesBitsPerComponent()
        {
            var dest = new byte[9];
            ColorSpaceUtils.Gray.GetRgbBuffer(new byte[] { 0, 1, 2, 3 }, 0, 3, dest, 0, 2, 0);
            Assert.Equal(new byte[] { 0, 0, 0, 85, 85, 85, 170, 170, 170 }, dest);

            // 16 bit samples.
            dest = new byte[6];
            ColorSpaceUtils.Rgb.GetRgbBuffer(new ushort[] { 0xffff, 0x8000, 0, 0, 0xffff, 0x4000 }, 0, 2, dest, 0, 16, 0);
            Assert.Equal(new byte[] { 255, 128, 0, 0, 255, 64 }, dest);
        }

        [Fact]
        public void GetRgbBufferHonoursSourceAndDestinationOffsets()
        {
            var dest = new byte[] { 1, 1, 1, 1, 1, 1, 1, 1 };
            ColorSpaceUtils.Rgb.GetRgbBuffer(new byte[] { 99, 10, 20, 30, 40, 50, 60 }, 1, 2, dest, 1, 8, 0);
            Assert.Equal(new byte[] { 1, 10, 20, 30, 40, 50, 60, 1 }, dest);
        }

        [Fact]
        public void MissingSamplesConvertLikeNaN()
        {
            // pdf.js reads undefined past the end of the data, which converts to 0.
            var dest = new byte[6];
            ColorSpaceUtils.Rgb.GetRgbBuffer(new byte[] { 10, 20, 30 }, 0, 2, dest, 0, 8, 0);
            Assert.Equal(new byte[] { 10, 20, 30, 0, 0, 0 }, dest);
            dest = new byte[6];
            ColorSpaceUtils.Gray.GetRgbBuffer(new byte[] { 200 }, 0, 2, dest, 0, 8, 0);
            Assert.Equal(new byte[] { 200, 200, 200, 0, 0, 0 }, dest);
        }

        [Fact]
        public void CmykBufferMatchesItemConversion()
        {
            var src = new byte[] { 255, 0, 0, 0, 0, 255, 0, 128, 0, 0, 0, 255, 0, 0, 0, 0 };
            var dest = new byte[12];
            ColorSpaceUtils.DeviceCmyk.GetRgbBuffer(src, 0, 4, dest, 0, 8, 0);
            for (int i = 0; i < 4; i++)
            {
                var item = new double[4];
                for (int c = 0; c < 4; c++) item[c] = src[i * 4 + c] / 255.0;
                Assert.Equal(ColorSpaceUtils.DeviceCmyk.GetRgb(item, 0), new[] { dest[i * 3], dest[i * 3 + 1], dest[i * 3 + 2] });
            }
            // No ink is white, full black is near black.
            Assert.Equal(new byte[] { 255, 255, 255 }, new[] { dest[9], dest[10], dest[11] });
            Assert.Equal(new byte[] { 44, 46, 53 }, new[] { dest[6], dest[7], dest[8] });
        }

        [Fact]
        public void FillRgbUsesAColorMapForLargeSingleComponentImages()
        {
            // An indexed image with more pixels than palette entries: 20 x 20 pixels, 8 bits, no resizing.
            ColorSpace cs = Parse(L(N("Indexed"), N("DeviceRGB"), 3, "\u0000\u0000\u0000\u00ff\u0000\u0000\u0000\u00ff\u0000\u0000\u0000\u00ff"));
            var comps = new byte[400];
            for (int i = 0; i < comps.Length; i++) comps[i] = (byte)(i % 4);
            var dest = new byte[400 * 4];
            cs.FillRgb(dest, 20, 20, 20, 20, 20, 8, comps, 1);
            for (int i = 0; i < 400; i++)
            {
                byte[] expected = cs.GetRgb(new double[] { i % 4 }, 0);
                Assert.Equal(expected, new[] { dest[i * 4], dest[i * 4 + 1], dest[i * 4 + 2] });
                Assert.Equal(0, dest[i * 4 + 3]);
            }
            Assert.Equal(new byte[] { 255, 0, 0 }, cs.GetRgb(new double[] { 1 }, 0));
        }

        [Fact]
        public void FillRgbResizesWithNearestNeighbour()
        {
            ColorSpace cs = ColorSpaceUtils.Gray;
            // 2 x 1 image, scaled up to 4 x 2.
            var dest = new byte[4 * 2 * 3];
            cs.FillRgb(dest, 2, 1, 4, 2, 2, 8, new byte[] { 10, 200 }, 0);
            var expected = new List<byte>();
            for (int row = 0; row < 2; row++)
            {
                foreach (byte v in new byte[] { 10, 10, 200, 200 }) expected.AddRange(new[] { v, v, v });
            }
            Assert.Equal(expected.ToArray(), dest);

            // Scaled down 4 x 2 -> 2 x 1 picks the first of each pair of columns and the first row.
            dest = new byte[2 * 3];
            cs.FillRgb(dest, 4, 2, 2, 1, 1, 8, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, 0);
            Assert.Equal(new byte[] { 1, 1, 1, 3, 3, 3 }, dest);
        }

        [Fact]
        public void FillRgbKeepsTheAlphaChannelWhenResizingRgb()
        {
            var dest = new byte[2 * 1 * 4];
            for (int i = 3; i < dest.Length; i += 4) dest[i] = 255;
            ColorSpaceUtils.Rgb.FillRgb(dest, 1, 1, 2, 1, 1, 8, new byte[] { 5, 6, 7 }, 1);
            Assert.Equal(new byte[] { 5, 6, 7, 255, 5, 6, 7, 255 }, dest);
        }

        [Fact]
        public void DeviceRgbaCopiesRgbIntoAnImageWithAlpha()
        {
            ColorSpace cs = Parse(N("DeviceRGBA"));
            Assert.Equal(4, cs.NumComps);
            Assert.True(cs.IsPassthrough(8));
            Assert.False(cs.IsPassthrough(4));
            var src = new byte[] { 1, 2, 3, 99, 4, 5, 6, 98 };
            var dest = new byte[] { 0, 0, 0, 255, 0, 0, 0, 128 };
            cs.FillRgb(dest, 2, 1, 2, 1, 1, 8, src, 1);
            // The alpha bytes of dest are kept; only RGB is ORed in.
            Assert.Equal(new byte[] { 1, 2, 3, 255, 4, 5, 6, 128 }, dest);

            var rgb = new byte[6];
            cs.FillRgb(rgb, 2, 1, 2, 1, 1, 8, src, 0);
            Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, rgb);

            var scaled = new byte[4 * 4];
            cs.FillRgb(scaled, 2, 1, 4, 1, 1, 8, src, 1);
            Assert.Equal(new byte[] { 1, 2, 3, 0, 1, 2, 3, 0, 4, 5, 6, 0, 4, 5, 6, 0 }, scaled);
            Assert.Throws<InvalidOperationException>(() => cs.GetRgb(new double[] { 0, 0, 0, 1 }, 0));
        }

        [Fact]
        public void GetColorMapOfADeviceGrayHasOneEntryPerSample()
        {
            byte[] map = ColorSpaceUtils.Gray.GetColorMap(2);
            Assert.Equal(new byte[] { 0, 0, 0, 85, 85, 85, 170, 170, 170, 255, 255, 255 }, map);
            // More than eight bits uses 16-bit samples.
            byte[] map10 = ColorSpaceUtils.Gray.GetColorMap(10);
            Assert.Equal(1024 * 3, map10.Length);
            Assert.Equal(255, map10[map10.Length - 1]);
            Assert.Equal(128, map10[512 * 3]);
        }

        [Fact]
        public void GetRgbHexFormatsLowercaseHex()
        {
            Assert.Equal("#0a0b0c", ColorSpaceUtils.Rgb.GetRgbHex(new[] { 10 / 255.0, 11 / 255.0, 12 / 255.0 }, 0));
            Assert.Equal("#ffffff", ColorSpaceUtils.Gray.GetRgbHex(new double[] { 1 }, 0));
        }

        [Fact]
        public void ValuesOutsideTheUnitRangeAreClamped()
        {
            Assert.Equal(new byte[] { 255, 0, 255 }, ColorSpaceUtils.Rgb.GetRgb(new double[] { 2, -1, 1 }, 0));
            Assert.Equal(new byte[] { 0, 0, 0 }, ColorSpaceUtils.Rgb.GetRgb(new[] { double.NaN, 0, 0 }, 0));
        }
    }
}
