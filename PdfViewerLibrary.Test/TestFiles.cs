using System;
using System.IO;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// A temporary directory holding a freshly generated <see cref="TestPdfBuilder" /> PDF; deleted on dispose.
    /// </summary>
    internal sealed class TestFiles : IDisposable
    {
        public TestFiles()
        {
            Directory = Path.Combine(Path.GetTempPath(), "PdfViewerLibraryTests_" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(Directory);
            PdfPath = Path.Combine(Directory, "test.pdf");
            File.WriteAllBytes(PdfPath, TestPdfBuilder.Build());
        }

        public string Directory { get; }

        public string PdfPath { get; }

        public string PathFor(string fileName)
        {
            return Path.Combine(Directory, fileName);
        }

        public static IPdfWrapper Open(string pdfPath)
        {
            return Open(pdfPath, PdfViewerLibrary.Enums.PdfEngineKind.Native);
        }

        public static IPdfWrapper Open(string pdfPath, PdfViewerLibrary.Enums.PdfEngineKind engine)
        {
            var wrapper = new PdfWrapperCreator().GetPdfWrapper(engine);
            Xunit.Assert.True(wrapper.LoadPdf(pdfPath));
            return wrapper;
        }

        public void Dispose()
        {
            try
            {
                System.IO.Directory.Delete(Directory, true);
            }
            catch (IOException)
            {
                // A native handle may still hold a file; the OS temp cleanup will remove it.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
