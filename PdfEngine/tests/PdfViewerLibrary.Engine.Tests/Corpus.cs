using System;
using System.IO;

namespace PdfViewerLibrary.Engine.Tests
{
    /// <summary>Location of the pdf.js test corpus (env var PDFENGINE_PDFJS_DIR, default C:\CommonLibrary\_PortSources\pdf.js).</summary>
    internal static class Corpus
    {
        public static string PdfJsDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"C:\CommonLibrary\_PortSources\pdf.js";
            if (!Directory.Exists(Path.Combine(dir, "test", "pdfs")))
            {
                throw new DirectoryNotFoundException("The pdf.js corpus was not found at \"" + dir +
                    "\". Set PDFENGINE_PDFJS_DIR to a pdf.js checkout containing test/pdfs.");
            }
            return dir;
        }

        public static string PdfsDir()
        {
            return Path.Combine(PdfJsDir(), "test", "pdfs");
        }

        public static string PdfPath(string name)
        {
            string path = Path.Combine(PdfsDir(), name);
            if (!File.Exists(path)) throw new FileNotFoundException("Corpus file missing: " + path);
            return path;
        }

        public static byte[] ReadPdf(string name)
        {
            return File.ReadAllBytes(PdfPath(name));
        }
    }
}
