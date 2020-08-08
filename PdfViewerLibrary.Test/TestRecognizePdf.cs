using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Test
{
    [TestClass()]
    public class TestRecognizePdf
    {
        [TestMethod()]
        public void TestRecognize()
        {
            var recognizeFiles = PdfToTextUtility.CreateInstance().RecognizeFiles(Directory.GetFiles("FilesToRecognize", "*.pdf"));
            Assert.IsTrue(recognizeFiles.All(i=> !string.IsNullOrEmpty(i)));
        }
    }
}