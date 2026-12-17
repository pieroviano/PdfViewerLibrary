using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Tests.Dct
{
    /// <summary>A raw DCTDecode image stream found in a corpus PDF.</summary>
    internal sealed class CorpusJpeg
    {
        public string File;
        public int Width, Height;
        public string ColorSpace; // Gray, RGB, CMYK or null
        public bool HasDecodeArray;
        public byte[] Data;
        public override string ToString() { return File + " " + Width + "x" + Height + " " + ColorSpace; }
    }

    internal static class CorpusJpegs
    {
        public static string PdfJsDir
        {
            get
            {
                string dir = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
                if (string.IsNullOrEmpty(dir)) dir = @"C:\CommonLibrary\_PortSources\pdf.js";
                if (!Directory.Exists(Path.Combine(dir, "test", "pdfs")))
                {
                    throw new InvalidOperationException("The pdf.js corpus was not found at '" + dir +
                        "'. Set PDFENGINE_PDFJS_DIR to the pdf.js checkout (it must contain test/pdfs).");
                }
                return dir;
            }
        }

        /// <summary>The SOF marker (0xFFC0, 0xFFC1 or 0xFFC2) of a JPEG, or 0 if none is found.</summary>
        public static int SofMarker(byte[] d)
        {
            int i = 2;
            while (i + 4 <= d.Length && d[i] == 0xff)
            {
                int m = d[i + 1];
                if (m >= 0xc0 && m <= 0xc2) return 0xff00 | m;
                if (m == 0xda) return 0;
                i += 2 + ((d[i + 2] << 8) | d[i + 3]);
            }
            return 0;
        }

        public static string PdfPath(string name)
        {
            string path = Path.Combine(PdfJsDir, "test", "pdfs", name);
            if (!File.Exists(path)) throw new FileNotFoundException("Corpus file missing: " + path);
            return path;
        }

        /// <summary>Image streams whose only filter is DCTDecode and whose data starts with an SOI marker.</summary>
        public static List<CorpusJpeg> Extract(string pdfPath)
        {
            var result = new List<CorpusJpeg>();
            byte[] bytes = File.ReadAllBytes(pdfPath);
            string text = Encoding.GetEncoding(28591).GetString(bytes);
            int pos = 0;
            while ((pos = text.IndexOf("/DCTDecode", pos, StringComparison.Ordinal)) >= 0)
            {
                int idx = pos;
                pos += 10;
                int objStart = text.LastIndexOf(" obj", idx, StringComparison.Ordinal);
                int streamKw = text.IndexOf("stream", idx, StringComparison.Ordinal);
                if (objStart < 0 || streamKw < 0) continue;
                string dict = text.Substring(objStart, streamKw - objStart);
                if (dict.Contains("endobj") || dict.Contains("endstream")) continue;
                if (Regex.IsMatch(dict, @"/Filter\s*\[[^\]]*/[A-Za-z0-9]+\s*/DCTDecode") ||
                    Regex.IsMatch(dict, @"/Filter\s*\[\s*/DCTDecode\s*/")) continue;
                int start = streamKw + 6;
                if (start < text.Length && text[start] == '\r') start++;
                if (start < text.Length && text[start] == '\n') start++;
                int end = text.IndexOf("endstream", start, StringComparison.Ordinal);
                if (end < 0) continue;
                if (start + 1 >= bytes.Length || bytes[start] != 0xff || bytes[start + 1] != 0xd8) continue;
                var data = new byte[end - start];
                Buffer.BlockCopy(bytes, start, data, 0, data.Length);
                var w = Regex.Match(dict, @"/Width\s+(\d+)");
                var h = Regex.Match(dict, @"/Height\s+(\d+)");
                var cs = Regex.Match(dict, @"/ColorSpace\s*/Device(Gray|RGB|CMYK)");
                result.Add(new CorpusJpeg
                {
                    File = Path.GetFileName(pdfPath),
                    Width = w.Success ? int.Parse(w.Groups[1].Value) : 0,
                    Height = h.Success ? int.Parse(h.Groups[1].Value) : 0,
                    ColorSpace = cs.Success ? cs.Groups[1].Value : null,
                    HasDecodeArray = Regex.IsMatch(dict, @"/Decode\s*\["),
                    Data = data,
                });
            }
            return result;
        }
    }
}
