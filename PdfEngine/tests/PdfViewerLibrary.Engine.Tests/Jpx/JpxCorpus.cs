// Test helpers for the JPEG 2000 tests: access to the pdf.js corpus and extraction of the JPX streams of its PDFs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Jpx
{
    internal static class JpxCorpus
    {
        public static string PdfDirectory()
        {
            string root = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(root))
            {
                root = @"C:\CommonLibrary\_PortSources\pdf.js";
            }
            string dir = Path.Combine(root, Path.Combine("test", "pdfs"));
            Assert.True(Directory.Exists(dir),
                "The pdf.js corpus was not found at '" + dir + "'. Set PDFENGINE_PDFJS_DIR to the pdf.js checkout.");
            return dir;
        }

        /// <summary>
        /// Returns the data of the <paramref name="index"/>-th stream that follows a /JPXDecode name in the PDF
        /// (raw bytes between "stream" and "endstream", minus the final end of line).
        /// </summary>
        public static byte[] ExtractJpx(string pdfName, int index)
        {
            byte[] pdf = File.ReadAllBytes(Path.Combine(PdfDirectory(), pdfName));
            string s = Encoding.GetEncoding(28591).GetString(pdf);
            int from = 0, n = 0, idx;
            while ((idx = s.IndexOf("/JPXDecode", from, StringComparison.Ordinal)) >= 0)
            {
                from = idx + 10;
                int st = s.IndexOf("stream", idx, StringComparison.Ordinal);
                while (st >= 0 && st >= 3 && string.CompareOrdinal(s, st - 3, "endstream", 0, 9) == 0)
                {
                    st = s.IndexOf("stream", st + 6, StringComparison.Ordinal);
                }
                if (st < 0)
                {
                    break;
                }
                int ds = st + 6;
                if (s[ds] == '\r') ds++;
                if (s[ds] == '\n') ds++;
                int de = s.IndexOf("endstream", ds, StringComparison.Ordinal);
                if (de < 0)
                {
                    continue;
                }
                int e2 = de;
                if (pdf[e2 - 1] == 0x0a) e2--;
                if (pdf[e2 - 1] == 0x0d) e2--;
                if (n++ == index)
                {
                    var data = new byte[e2 - ds];
                    Buffer.BlockCopy(pdf, ds, data, 0, data.Length);
                    return data;
                }
            }
            throw new InvalidOperationException("No JPX stream #" + index + " in " + pdfName);
        }

        /// <summary>Reads width, height and components from the SIZ marker, independently of the decoder.</summary>
        public static void ReadSiz(byte[] data, out long width, out long height, out int components)
        {
            for (int i = 0; i + 3 < data.Length; i++)
            {
                if (data[i] == 0xff && data[i + 1] == 0x4f && data[i + 2] == 0xff && data[i + 3] == 0x51)
                {
                    int p = i + 4;
                    Func<int, long> u32 = o => ((long)data[p + o] << 24) | ((long)data[p + o + 1] << 16) |
                        ((long)data[p + o + 2] << 8) | data[p + o + 3];
                    width = u32(4) - u32(12);
                    height = u32(8) - u32(16);
                    components = (data[p + 36] << 8) | data[p + 37];
                    return;
                }
            }
            throw new InvalidOperationException("No SOC/SIZ in the data");
        }

        // FNV-1a, 32 bits (the checksums recorded from the pdf.js v3.11.174 decoder use the same function).
        public static uint Fnv(byte[] data, int start, int length)
        {
            uint h = 0x811c9dc5;
            unchecked
            {
                for (int i = start; i < start + length; i++)
                {
                    h ^= data[i];
                    h *= 0x01000193;
                }
            }
            return h;
        }

        public static uint Fnv(byte[] data)
        {
            return Fnv(data, 0, data.Length);
        }
    }
}
