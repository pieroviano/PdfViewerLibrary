using System;
using System.IO;
using System.Linq;
using System.Threading;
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

        /// <summary>
        /// A recognition that cannot finish within the time out throws a <see cref="TimeoutException" />. The document has
        /// enough pages that a time out of one millisecond cannot be met, on the viewer and on the GTK implementation.
        /// </summary>
        [Fact]
        public void RecognizeFile_WithATimeOutShorterThanTheRecognition_ThrowsTimeoutException()
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("many-pages.pdf");
                File.WriteAllBytes(path, BuildManyPages(PageCount));
                var utility = PdfToTextUtility.CreateInstance();

                var error = Assert.Throws<TimeoutException>(() => utility.RecognizeFile(path, 1));

                Assert.Contains("Timeout", error.Message);
                WaitForAbandonedWorker();
            }
        }

        [Fact]
        public void RecognizeFiles_WithATimeOutShorterThanTheRecognition_ThrowsTimeoutException()
        {
            using (var files = new TestFiles())
            {
                var path = files.PathFor("many-pages.pdf");
                File.WriteAllBytes(path, BuildManyPages(PageCount));
                var utility = PdfToTextUtility.CreateInstance();

                Assert.Throws<TimeoutException>(() => utility.RecognizeFiles(new[] { path }, 1));
                WaitForAbandonedWorker();
            }
        }

        private const int PageCount = 1500;

        // On GTK the worker of a recognition that timed out cannot be stopped: it is a background thread that goes on
        // with the file. Wait until it has ended before the file goes away and the next test starts. The Windows build
        // joins its threads before it throws.
        private static void WaitForAbandonedWorker()
        {
#if GTK
            Assert.True(PdfToTextUtilityInternal.WaitForWorkers(120000), "The abandoned recognition worker did not end.");
#endif
        }

        // A PDF of the given number of pages, each with a few lines of text.
        private static byte[] BuildManyPages(int pages)
        {
            var objects = new System.Collections.Generic.List<string>();
            var kids = string.Join(" ", Enumerable.Range(0, pages).Select(i => (4 + 2 * i) + " 0 R"));
            objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
            objects.Add("<< /Type /Pages /Count " + pages + " /Kids [" + kids + "] >>");
            objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
            for (var i = 0; i < pages; i++)
            {
                var content = string.Concat(Enumerable.Range(0, 20).Select(line =>
                    "BT /F1 12 Tf 50 " + (740 - line * 30) + " Td (Page " + (i + 1) + " line " + line + " of the text to recognize) Tj ET\n"));
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents " + (5 + 2 * i) + " 0 R >>");
                objects.Add("<< /Length " + content.Length + " >>\nstream\n" + content + "endstream");
            }

            var text = new System.Text.StringBuilder("%PDF-1.4\n");
            var offsets = new System.Collections.Generic.List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(text.Length);
                text.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xref = text.Length;
            text.Append("xref\n0 ").Append(objects.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var offset in offsets)
            {
                text.Append(offset.ToString("D10")).Append(" 00000 n \n");
            }

            text.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
            return System.Text.Encoding.ASCII.GetBytes(text.ToString());
        }
    }
}
