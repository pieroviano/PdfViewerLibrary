using System.IO;
using System.Linq;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Defines test class TestRecognizePdf.
    /// </summary>
    public class TestRecognizePdf
    {
        /// <summary>
        /// Defines the test method TestRecognize.
        /// </summary>
        [Fact]
        public void TestRecognize()
        {
            var recognizeFiles = PdfToTextUtility
                .CreateInstance()
                .RecognizeFiles(Directory.GetFiles("FilesToRecognize", "*.pdf"));
            Assert.True(recognizeFiles.All(i => !string.IsNullOrEmpty(i)));
        }
    }
}
