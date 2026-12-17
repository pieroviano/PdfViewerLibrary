// Port of: core/fxge/dib/blend_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class BlendUnitTests
    {
        [Fact]
        public void Normal()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Normal, 0, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Normal, 99, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Normal, 255, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Normal, 0, 99));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Normal, 99, 99));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Normal, 255, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Normal, 0, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Normal, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Normal, 255, 255));
        }

        [Fact]
        public void Multiply()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Multiply, 0, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Multiply, 99, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Multiply, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Multiply, 0, 99));
            Assert.Equal(38, FxBlend.Blend(BlendMode.Multiply, 99, 99));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Multiply, 255, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Multiply, 0, 255));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Multiply, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Multiply, 255, 255));
        }

        [Fact]
        public void Screen()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Screen, 0, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Screen, 99, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Screen, 255, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Screen, 0, 99));
            Assert.Equal(160, FxBlend.Blend(BlendMode.Screen, 99, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Screen, 255, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Screen, 0, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Screen, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Screen, 255, 255));
        }

        [Fact]
        public void Overlay()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Overlay, 0, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Overlay, 99, 0));
            Assert.Equal(143, FxBlend.Blend(BlendMode.Overlay, 199, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Overlay, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Overlay, 0, 99));
            Assert.Equal(76, FxBlend.Blend(BlendMode.Overlay, 99, 99));
            Assert.Equal(187, FxBlend.Blend(BlendMode.Overlay, 199, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Overlay, 255, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Overlay, 0, 199));
            Assert.Equal(154, FxBlend.Blend(BlendMode.Overlay, 99, 199));
            Assert.Equal(231, FxBlend.Blend(BlendMode.Overlay, 199, 199));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Overlay, 255, 199));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Overlay, 0, 255));
            Assert.Equal(198, FxBlend.Blend(BlendMode.Overlay, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Overlay, 199, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Overlay, 255, 255));
        }

        [Fact]
        public void Darken()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Darken, 0, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Darken, 99, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Darken, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Darken, 0, 99));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Darken, 99, 99));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Darken, 255, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Darken, 0, 255));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Darken, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Darken, 255, 255));
        }

        [Fact]
        public void Lighten()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Lighten, 0, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Lighten, 99, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Lighten, 255, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Lighten, 0, 99));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Lighten, 99, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Lighten, 255, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Lighten, 0, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Lighten, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Lighten, 255, 255));
        }

        [Fact]
        public void ColorDodge()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorDodge, 0, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.ColorDodge, 99, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorDodge, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorDodge, 0, 99));
            Assert.Equal(161, FxBlend.Blend(BlendMode.ColorDodge, 99, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorDodge, 255, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorDodge, 0, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorDodge, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorDodge, 255, 255));
        }

        [Fact]
        public void ColorBurn()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorBurn, 0, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorBurn, 99, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorBurn, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorBurn, 0, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorBurn, 99, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorBurn, 255, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.ColorBurn, 0, 255));
            Assert.Equal(99, FxBlend.Blend(BlendMode.ColorBurn, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.ColorBurn, 255, 255));
        }

        [Fact]
        public void HardLight()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.HardLight, 0, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.HardLight, 99, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.HardLight, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.HardLight, 0, 99));
            Assert.Equal(76, FxBlend.Blend(BlendMode.HardLight, 99, 99));
            Assert.Equal(198, FxBlend.Blend(BlendMode.HardLight, 255, 99));
            Assert.Equal(143, FxBlend.Blend(BlendMode.HardLight, 0, 199));
            Assert.Equal(187, FxBlend.Blend(BlendMode.HardLight, 99, 199));
            Assert.Equal(255, FxBlend.Blend(BlendMode.HardLight, 255, 199));
            Assert.Equal(255, FxBlend.Blend(BlendMode.HardLight, 0, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.HardLight, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.HardLight, 255, 255));
        }

        [Fact]
        public void SoftLight()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.SoftLight, 0, 0));
            Assert.Equal(39, FxBlend.Blend(BlendMode.SoftLight, 99, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.SoftLight, 255, 0));
            Assert.Equal(0, FxBlend.Blend(BlendMode.SoftLight, 0, 99));
            Assert.Equal(86, FxBlend.Blend(BlendMode.SoftLight, 99, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.SoftLight, 255, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.SoftLight, 0, 199));
            Assert.Equal(81, FxBlend.Blend(BlendMode.SoftLight, 47, 199));
            Assert.Equal(132, FxBlend.Blend(BlendMode.SoftLight, 99, 199));
            Assert.Equal(255, FxBlend.Blend(BlendMode.SoftLight, 255, 199));
            Assert.Equal(0, FxBlend.Blend(BlendMode.SoftLight, 0, 255));
            Assert.Equal(109, FxBlend.Blend(BlendMode.SoftLight, 47, 255));
            Assert.Equal(159, FxBlend.Blend(BlendMode.SoftLight, 99, 255));
            Assert.Equal(255, FxBlend.Blend(BlendMode.SoftLight, 255, 255));
        }

        [Fact]
        public void Difference()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Difference, 0, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Difference, 99, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Difference, 255, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Difference, 0, 99));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Difference, 99, 99));
            Assert.Equal(156, FxBlend.Blend(BlendMode.Difference, 255, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Difference, 0, 255));
            Assert.Equal(156, FxBlend.Blend(BlendMode.Difference, 99, 255));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Difference, 255, 255));
        }

        [Fact]
        public void Exclusion()
        {
            Assert.Equal(0, FxBlend.Blend(BlendMode.Exclusion, 0, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Exclusion, 99, 0));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Exclusion, 255, 0));
            Assert.Equal(99, FxBlend.Blend(BlendMode.Exclusion, 0, 99));
            Assert.Equal(122, FxBlend.Blend(BlendMode.Exclusion, 99, 99));
            Assert.Equal(156, FxBlend.Blend(BlendMode.Exclusion, 255, 99));
            Assert.Equal(255, FxBlend.Blend(BlendMode.Exclusion, 0, 255));
            Assert.Equal(156, FxBlend.Blend(BlendMode.Exclusion, 99, 255));
            Assert.Equal(0, FxBlend.Blend(BlendMode.Exclusion, 255, 255));
        }

    }
}
