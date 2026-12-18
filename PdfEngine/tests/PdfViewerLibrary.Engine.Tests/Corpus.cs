using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace PdfViewerLibrary.Engine.Tests
{
    /// <summary>
    /// Locations of the test corpus inside the repository: the pdf.js submodule (PdfEngine/external/pdf.js, env var
    /// PDFENGINE_PDFJS_DIR), the recorded reference outputs (PdfEngine/corpus/reference, env var PDFENGINE_REFERENCE_DIR)
    /// and the corpus files listed in PdfEngine/corpus/manifest.json.
    /// </summary>
    internal static class Corpus
    {
        private static string _engineDir;

        /// <summary>The repository's PdfEngine folder, found by walking up from the test binaries.</summary>
        public static string EngineDir()
        {
            if (_engineDir != null) return _engineDir;
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir, "PdfEngine", "corpus", "manifest.json")))
                {
                    return _engineDir = Path.Combine(dir, "PdfEngine");
                }
                if (File.Exists(Path.Combine(dir, "corpus", "manifest.json"))) return _engineDir = dir;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("PdfEngine/corpus/manifest.json was not found above \"" +
                AppDomain.CurrentDomain.BaseDirectory + "\".");
        }

        public static string PdfJsDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(EngineDir(), "external", "pdf.js");
            if (!Directory.Exists(Path.Combine(dir, "test", "pdfs")))
            {
                throw new DirectoryNotFoundException("The pdf.js corpus was not found at \"" + dir +
                    "\". Run \"git submodule update --init\" or set PDFENGINE_PDFJS_DIR to a pdf.js checkout containing test/pdfs.");
            }
            return dir;
        }

        public static string PdfsDir()
        {
            return Path.Combine(PdfJsDir(), "test", "pdfs");
        }

        /// <summary>Corpus files that are not in pdf.js (PdfEngine/corpus/pdfs).</summary>
        public static string LocalPdfsDir()
        {
            return Path.Combine(EngineDir(), "corpus", "pdfs");
        }

        /// <summary>The corpus: the pdf.js files listed in the manifest, then the local corpus files.</summary>
        public static string[] CorpusPdfs()
        {
            List<string> files = new List<string>();
            JObject manifest = JObject.Parse(File.ReadAllText(Path.Combine(EngineDir(), "corpus", "manifest.json")));
            foreach (JToken f in (JArray)manifest["files"]) files.Add(Path.Combine(PdfsDir(), (string)f["file"]));
            if (Directory.Exists(LocalPdfsDir())) files.AddRange(Directory.GetFiles(LocalPdfsDir(), "*.pdf"));
            return files.ToArray();
        }

        /// <summary>Recorded reference outputs of the native engine (env var PDFENGINE_REFERENCE_DIR).</summary>
        public static string ReferenceDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_REFERENCE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(EngineDir(), "corpus", "reference");
            if (!Directory.Exists(dir))
            {
                throw new DirectoryNotFoundException("The reference outputs were not found at \"" + dir +
                    "\". Set PDFENGINE_REFERENCE_DIR to a folder of recorded outputs.");
            }
            return dir;
        }

        public static string PdfPath(string name)
        {
            string path = Path.Combine(PdfsDir(), name);
            if (!File.Exists(path)) path = Path.Combine(LocalPdfsDir(), name);
            if (!File.Exists(path)) throw new FileNotFoundException("Corpus file missing: " + name);
            return path;
        }

        public static byte[] ReadPdf(string name)
        {
            return File.ReadAllBytes(PdfPath(name));
        }
    }
}
