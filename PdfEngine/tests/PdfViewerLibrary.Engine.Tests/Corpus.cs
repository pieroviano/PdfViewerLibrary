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

        /// <summary>Recorded reference outputs of the current engine (env var PDFENGINE_REFERENCE_DIR).</summary>
        public static string ReferenceDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_REFERENCE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"C:\CommonLibrary\_PortCorpus\reference";
            if (!Directory.Exists(dir))
            {
                throw new DirectoryNotFoundException("The reference outputs were not found at \"" + dir +
                    "\". Set PDFENGINE_REFERENCE_DIR (see PdfEngine/corpus/ACCEPTANCE.md).");
            }
            return dir;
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
