using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    /// <summary>Finds the FontFile2 streams of a corpus pdf by the first 12 hex digits of their SHA-1.</summary>
    internal static class TtCorpusFonts
    {
        private static readonly Dictionary<string, Dictionary<string, byte[]>> Cache = new Dictionary<string, Dictionary<string, byte[]>>();

        public static byte[] Get(string pdfName, string sha1Prefix)
        {
            Dictionary<string, byte[]> fonts;
            lock (Cache)
            {
                if (!Cache.TryGetValue(pdfName, out fonts))
                {
                    fonts = Extract(pdfName);
                    Cache[pdfName] = fonts;
                }
            }
            byte[] data;
            if (!fonts.TryGetValue(sha1Prefix, out data)) throw new InvalidOperationException("Font " + sha1Prefix + " not found in " + pdfName);
            return data;
        }

        private static Dictionary<string, byte[]> Extract(string pdfName)
        {
            var result = new Dictionary<string, byte[]>();
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf(pdfName));
            int n = pdf.Xref.EntryCount;
            for (int i = 0; i < n && i < 20000; i++)
            {
                object o;
                try { o = pdf.Xref.Fetch(Ref.Get(i, 0)); }
                catch (Exception) { continue; }
                var d = o as Dict;
                if (d == null) continue;
                object ff = d.GetRaw("FontFile2");
                if (ff == null) continue;
                try
                {
                    var s = pdf.Xref.FetchIfRef(ff) as BaseStream;
                    if (s == null) continue;
                    byte[] b = s.GetBytes();
                    if (b.Length < 100) continue;
                    string h;
                    using (SHA1 sha = SHA1.Create()) h = BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "").Substring(0, 12).ToLowerInvariant();
                    if (!result.ContainsKey(h)) result[h] = b;
                }
                catch (Exception) { }
            }
            return result;
        }
    }
}
