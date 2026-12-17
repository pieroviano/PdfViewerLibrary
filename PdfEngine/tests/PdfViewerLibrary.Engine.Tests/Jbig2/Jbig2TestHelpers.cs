// Test helpers for the JBIG2 tests: pulls JBIG2 image streams out of the pdf.js corpus PDFs and decodes them
// through the registered filter.
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using EngineStream = PdfViewerLibrary.Engine.Core.Stream;

namespace PdfViewerLibrary.Engine.Tests.Jbig2
{
    internal sealed class Jbig2Sample
    {
        public int Width;
        public int Height;
        public byte[] Data;
        public byte[] Globals;
    }

    internal static class Jbig2TestHelpers
    {
        public static string PdfDirectory
        {
            get
            {
                string root = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
                if (string.IsNullOrEmpty(root)) root = @"C:\CommonLibrary\_PortSources\pdf.js";
                string dir = Path.Combine(root, "test", "pdfs");
                if (!Directory.Exists(dir))
                {
                    throw new DirectoryNotFoundException("The pdf.js corpus was not found at '" + dir +
                        "'. Set PDFENGINE_PDFJS_DIR to the pdf.js checkout.");
                }
                return dir;
            }
        }

        public static Jbig2Sample Load(string pdfName)
        {
            string path = Path.Combine(PdfDirectory, pdfName);
            if (!File.Exists(path)) throw new FileNotFoundException("Corpus file not found: " + path);
            string text = Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(path));

            int filter = text.IndexOf("/JBIG2Decode", StringComparison.Ordinal);
            if (filter < 0) throw new InvalidDataException(pdfName + " has no JBIG2Decode stream");
            int objStart = text.LastIndexOf(" obj", filter, StringComparison.Ordinal);
            string dict = text.Substring(objStart, filter - objStart);
            int streamKeyword = text.IndexOf("stream", filter, StringComparison.Ordinal);
            dict += text.Substring(filter, streamKeyword - filter);

            var sample = new Jbig2Sample
            {
                Width = IntOrZero(dict, @"/Width\s+(\d+)"),
                Height = IntOrZero(dict, @"/Height\s+(\d+)"),
                Data = StreamData(text, streamKeyword),
            };
            Match globals = Regex.Match(dict, @"/JBIG2Globals\s+(\d+)\s+(\d+)\s+R");
            if (globals.Success)
            {
                int objPos = text.IndexOf("\n" + globals.Groups[1].Value + " " + globals.Groups[2].Value + " obj",
                    StringComparison.Ordinal);
                int globalsStream = text.IndexOf("stream", objPos, StringComparison.Ordinal);
                sample.Globals = StreamData(text, globalsStream);
            }
            return sample;
        }

        private static int IntOrZero(string dict, string pattern)
        {
            Match m = Regex.Match(dict, pattern);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // Data after the "stream" keyword up to "endstream", without the end-of-line before it.
        private static byte[] StreamData(string text, int streamKeyword)
        {
            int start = streamKeyword + "stream".Length;
            if (text[start] == '\r') start++;
            if (text[start] == '\n') start++;
            int end = text.IndexOf("endstream", start, StringComparison.Ordinal);
            if (text[end - 1] == '\n') end--;
            if (text[end - 1] == '\r') end--;
            return CoreUtils.StringToBytes(text.Substring(start, end - start));
        }

        /// <summary>Decodes through the registered JBIG2Decode filter and returns the inverted, packed page.</summary>
        public static byte[] Decode(byte[] data, byte[] globals)
        {
            Dict parms = null;
            if (globals != null)
            {
                parms = new Dict();
                parms.Set("JBIG2Globals", new EngineStream(globals));
            }
            BaseStream filter = FilterFactory.Create(new EngineStream(data), "JBIG2Decode", data.Length, parms);
            return filter.GetBytes();
        }

        public static uint Fnv1a(byte[] bytes)
        {
            uint hash = 2166136261;
            foreach (byte b in bytes) hash = unchecked((hash ^ b) * 16777619);
            return hash;
        }
    }
}
