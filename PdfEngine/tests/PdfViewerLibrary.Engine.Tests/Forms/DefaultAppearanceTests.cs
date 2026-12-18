// Original tests (Apache-2.0) after pdf.js test/unit/default_appearance_spec.js (commit 79cabe36), run against
// DefaultAppearanceUtils, plus tests of the number and string helpers of the form appearances.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class DefaultAppearanceTests
    {
        private static void AssertData(string name, double size, byte[] color, DefaultAppearanceData d)
        {
            Assert.Equal(name, d.FontName);
            Assert.Equal(size, d.FontSize);
            Assert.Equal(color, d.FontColor);
        }

        [Fact]
        public void ParsesAndCreatesTheDefaultAppearance()
        {
            var xref = new FakeXRef();
            const string da = "/F1 12 Tf 0.1 0.2 0.3 rg";
            DefaultAppearanceData d = DefaultAppearanceUtils.Parse(da, xref);
            AssertData("F1", 12, new byte[] { 26, 51, 76 }, d);
            Assert.Equal(da, DefaultAppearanceUtils.Create(d));

            AssertData("F2", 13, new byte[] { 76, 51, 26 },
                DefaultAppearanceUtils.Parse("0.1 0.2 0.3 rg /F1 12 Tf 0.3 0.2 0.1 rg /F2 13 Tf", xref));
        }

        [Fact]
        public void ParsesTheDefaultAppearanceWithSaveRestore()
        {
            AssertData("F1", 12, new byte[] { 26, 51, 76 },
                DefaultAppearanceUtils.Parse("q Q 0.1 0.2 0.3 rg /F1 12 Tf q 0.3 0.2 0.1 rg /F2 13 Tf Q", new FakeXRef()));
        }

        [Theory]
        [InlineData("/Helv 0 Tf 0 g", "Helv", 0, 0, 0, 0)]
        [InlineData("/Helv 9 Tf 1 0 0 rg", "Helv", 9, 255, 0, 0)]
        [InlineData("/Helv 9 Tf 0.5 g", "Helv", 9, 128, 128, 128)]
        public void ParsesTheColourOperators(string da, string name, double size, int r, int g, int b)
        {
            DefaultAppearanceData d = DefaultAppearanceUtils.Parse(da, new FakeXRef());
            AssertData(name, size, new[] { (byte)r, (byte)g, (byte)b }, d);
        }

        [Fact]
        public void NoFontMeansTheDefaults()
        {
            DefaultAppearanceData d = DefaultAppearanceUtils.Parse("", new FakeXRef());
            Assert.Equal(new byte[] { 0, 0, 0 }, d.FontColor);
            Assert.Equal(0, d.FontSize);
        }

        private static DefaultAppearanceData FromStream(string content, Dict dict = null)
        {
            var stream = new StringStream(content, dict ?? new Dict());
            return DefaultAppearanceUtils.ParseAppearanceStream(stream, new FakeXRef(), new GlobalColorSpaceCache());
        }

        [Fact]
        public void ParsesTheSameAppearanceStreamTwiceAndRewindsIt()
        {
            var stream = new StringStream("BT /F1 12 Tf /DeviceRGB cs 1 0 0 sc (text) Tj ET", new Dict());
            for (int i = 0; i < 2; i++)
            {
                AssertData("F1", 12, new byte[] { 255, 0, 0 }, DefaultAppearanceUtils.ParseAppearanceStream(stream, new FakeXRef(), new GlobalColorSpaceCache()));
                Assert.Equal(0, stream.Pos);
            }
        }

        [Fact]
        public void ParsesAFreeTextAppearanceFromAcrobat()
        {
            AssertData("Helv", 14, new byte[] { 107, 217, 41 }, FromStream(@"
      0 w
      46.5 621.0552 156.389 18.969 re
      n
      q
      1 0 0 1 0 0 cm
      46.5 621.0552 156.389 18.969 re
      W
      n
      0 g
      1 w
      BT
      /Helv 14 Tf
      0.419998 0.850006 0.160004 rg
      46.5 626.77 Td
      (Hello ) Tj
      35.793 0 Td
      (World ) Tj
      ET
      Q"));
        }

        [Fact]
        public void ParsesAFreeTextAppearanceFromFirefox()
        {
            AssertData("Helv", 18, new byte[] { 237, 43, 112 }, FromStream(@"
      q
      0 0 203.7 28.3 re W n
      BT
      1 0 0 1 0 34.6 Tm 0 Tc 0.93 0.17 0.44 rg
      /Helv 18 Tf
      0 -24.3 Td (Hello World From Firefox) Tj
      ET
      Q"));
        }

        [Fact]
        public void ParsesAFreeTextAppearanceFromEdge()
        {
            AssertData("Helv", 16.5, new byte[] { 16, 124, 16 }, FromStream(@"
      q
      0 0 292.5 18.75 re W n
      BT
      0 Tc
      0.0627451 0.486275 0.0627451 rg
      0 3.8175 Td
      /Helv 16.5 Tf
      (Hello World from Edge without Acrobat) Tj
      ET
      Q"));
        }

        [Fact]
        public void ParsesAFreeTextAppearanceFromPreviewWithAnIccColourSpace()
        {
            var xref = new FakeXRef();
            Dict indexed = xref.D("Alternate", N("DeviceRGB"), "N", 3, "Length", 0);
            Dict colorSpaces = xref.D("Cs1", L(N("ICCBased"), new StringStream("", indexed)));
            Dict appearanceDict = xref.D("Resources", xref.D("ColorSpace", colorSpaces));
            var stream = new StringStream(@"
      q Q q 2.128482 2.128482 247.84 26 re W n /Cs1 cs 0.52799 0.3071 0.99498 sc
      q 1 0 0 -1 -108.3364 459.8485 cm BT 22.00539 0 0 -22.00539 110.5449 452.72
      Tm /TT1 1 Tf [ (H) -0.2 (e) -0.2 (l) -0.2 (l) -0.2 (o) ] TJ ET Q Q", appearanceDict);
            AssertData("TT1", 22.00539, new byte[] { 135, 78, 254 },
                DefaultAppearanceUtils.ParseAppearanceStream(stream, xref, new GlobalColorSpaceCache()));
        }

        [Fact]
        public void ColourStringsMatchPdfJs()
        {
            Assert.Equal("0 g", DefaultAppearanceUtils.GetPdfColor(new byte[] { 0, 0, 0 }, true));
            Assert.Equal("0 G", DefaultAppearanceUtils.GetPdfColor(new byte[] { 0, 0, 0 }, false));
            Assert.Equal("1 0 0 rg", DefaultAppearanceUtils.GetPdfColor(new byte[] { 255, 0, 0 }, true));
            Assert.Equal("0 0 1 RG", DefaultAppearanceUtils.GetPdfColor(new byte[] { 0, 0, 255 }, false));
        }

        // ---- helpers ----

        [Theory]
        [InlineData(1.005, "1")]
        [InlineData(3.72, "3.72")]
        [InlineData(0.1, "0.1")]
        [InlineData(2.0, "2")]
        [InlineData(-0.001, "0")]
        [InlineData(12.345, "12.35")]
        [InlineData(1234.5678, "1234.57")]
        public void NumberToStringRoundsToTwoDecimals(double value, string expected)
        {
            Assert.Equal(expected, FormUtils.NumberToString(value));
        }

        [Fact]
        public void StringsAreWrittenAsAsciiOrUtf16BE()
        {
            Assert.Equal("hello", FormUtils.StringToAsciiOrUtf16BE("hello"));
            Assert.Equal("\u00fe\u00ff\0C\0a\0f\0\u00e9", FormUtils.StringToAsciiOrUtf16BE("Caf\u00e9"));
            Assert.Equal("\u00fe\u00ff0S", FormUtils.StringToAsciiOrUtf16BE("\u3053"));
        }

        [Fact]
        public void ModificationDateHasTheFixedFormat()
        {
            Assert.Equal("20260102030405", FormUtils.GetModificationDate(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)));
        }
    }
}
