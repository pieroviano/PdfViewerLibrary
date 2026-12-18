#pragma warning disable CS0618 // checks the deprecated native wrappers
using System;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests of the export and rendering parameter wrappers.
    /// </summary>
    public class PdfParametersTests
    {
        [Fact]
        public void ExportHtmlParamsHelper_ReturnsTheNativeDefaults()
        {
            var parameters = ExportHtmlParamsHelper.GetInstance();

            Assert.Equal("png", parameters.ImageExtension);
            Assert.Equal("UTF-8", parameters.EncodeName);
            Assert.Equal(1.5, parameters.Zoom);
            Assert.Equal(85, parameters.JpegQuality);
            Assert.True(parameters.ComplexMode);
            Assert.True(parameters.HtmlLinks);
            Assert.False(parameters.NoFrames);
            Assert.False(parameters.IgnoreImages);
            Assert.False(parameters.OutputHiddenText);
        }

        [Fact]
        public void ExportHtmlParams_PropertiesRoundTripToTheNativeParameters()
        {
            var parameters = ExportHtmlParamsHelper.GetInstance(Enums.PdfEngineKind.Native);

            parameters.ImageExtension = "jpg";
            parameters.EncodeName = "Latin1";
            parameters.Zoom = 2.0;
            parameters.JpegQuality = 33;
            parameters.ComplexMode = false;
            parameters.HtmlLinks = false;
            parameters.NoFrames = true;
            parameters.IgnoreImages = true;
            parameters.OutputHiddenText = true;

            Assert.Equal("jpg", parameters.ImageExtension);
            Assert.Equal("Latin1", parameters.EncodeName);
            Assert.Equal(2.0, parameters.Zoom);
            Assert.Equal(33, parameters.JpegQuality);
            Assert.False(parameters.ComplexMode);
            Assert.False(parameters.HtmlLinks);
            Assert.True(parameters.NoFrames);
            Assert.True(parameters.IgnoreImages);
            Assert.True(parameters.OutputHiddenText);
            var native = X64Detector.Is64BitProcess
                ? ((Wrapping.x64.ExportHtmlParams)parameters).Item
                : ((Wrapping.x86.ExportHtmlParams)parameters).Item;
            Assert.Equal("jpg", native.ImageExtension);
            Assert.Equal(33, native.JpegQuality);
        }

        [Fact]
        public void ExportHtmlParams_WrapsAnExistingNativeInstance()
        {
            var native = new PdfLibNetLibrary.ExportHtmlParams { JpegQuality = 12 };

            IExportHtmlParams x64 = new Wrapping.x64.ExportHtmlParams(native);
            IExportHtmlParams x86 = new Wrapping.x86.ExportHtmlParams(native);

            Assert.Equal(12, x64.JpegQuality);
            Assert.Equal(12, x86.JpegQuality);
        }

        [Fact]
        public void ExportHtmlParams_RejectsANullNativeInstance()
        {
            Assert.Throws<ArgumentNullException>(() => new Wrapping.x64.ExportHtmlParams(null));
            Assert.Throws<ArgumentNullException>(() => new Wrapping.x86.ExportHtmlParams(null));
        }

        [Fact]
        public void PdfParamHelper_RenderingFlagsRoundTrip()
        {
            var parameters = PdfParamHelper.GetInstance();
            var antiAlias = parameters.AntiAlias;
            var vectorAntiAlias = parameters.VectorAntiAlias;
            var errorQuiet = parameters.ErrorQuiet;
            try
            {
                parameters.AntiAlias = !antiAlias;
                parameters.VectorAntiAlias = !vectorAntiAlias;
                parameters.ErrorQuiet = !errorQuiet;

                // A new instance reads the same process-wide xpdf settings.
                var other = PdfParamHelper.GetInstance();
                Assert.Equal(!antiAlias, other.AntiAlias);
                Assert.Equal(!vectorAntiAlias, other.VectorAntiAlias);
                Assert.Equal(!errorQuiet, other.ErrorQuiet);
            }
            finally
            {
                parameters.AntiAlias = antiAlias;
                parameters.VectorAntiAlias = vectorAntiAlias;
                parameters.ErrorQuiet = errorQuiet;
            }
        }
    }
}
