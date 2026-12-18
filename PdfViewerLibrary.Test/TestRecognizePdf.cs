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
#if GTK
        [Fact(Skip = "PdfToTextUtility drives a PdfViewer form on a second thread, which GTK does not support (the host crashes); to be reworked in Phase 5 (exports).")]
#else
        [Fact]
#endif
        public void TestRecognize()
        {
            var recognizeFiles = PdfToTextUtility
                .CreateInstance()
                .RecognizeFiles(Directory.GetFiles("FilesToRecognize", "*.pdf"));
            Assert.True(recognizeFiles.All(i => !string.IsNullOrEmpty(i)));
        }
    }
}
