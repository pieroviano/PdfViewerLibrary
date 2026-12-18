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
