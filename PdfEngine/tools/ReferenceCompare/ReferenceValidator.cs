// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace PdfEngine.ReferenceCompare
{
    public sealed class ValidationRow
    {
        public string Document { get; set; }
        public int Page { get; set; }
        /// <summary>"identity-150-aa", or "aa-vs-noaa-150".</summary>
        public string Case { get; set; }
        public ImageCompareResult Result { get; set; }
    }

    /// <summary>
    /// Validates the image metrics on the reference set itself: an image against itself must pass; the aa and noaa
    /// renders of the same page differ at the edges only (many pixels over tolerance, high SSIM).
    /// </summary>
    public static class ReferenceValidator
    {
        public static List<ValidationRow> Run(string referenceDir, ComparisonOptions options, string filter, int maxPages, int maxDegree)
        {
            var rows = new List<ValidationRow>();
            var work = new List<KeyValuePair<string, int>>();
            foreach (string dir in Directory.GetDirectories(referenceDir))
            {
                string name = Path.GetFileName(dir);
                if (!string.IsNullOrEmpty(filter) && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                for (int p = 1; p <= maxPages; p++)
                    if (File.Exists(Path.Combine(dir, Name(p, "150-aa"))) && File.Exists(Path.Combine(dir, Name(p, "150-noaa"))))
                        work.Add(new KeyValuePair<string, int>(name, p));
            }
            var gate = new object();
            Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = maxDegree }, item =>
            {
                string dir = Path.Combine(referenceDir, item.Key);
                PixelImage aa = PixelImage.Load(Path.Combine(dir, Name(item.Value, "150-aa")));
                PixelImage noaa = PixelImage.Load(Path.Combine(dir, Name(item.Value, "150-noaa")));
                var identity = new ValidationRow { Document = item.Key, Page = item.Value, Case = "identity-150-aa", Result = ImageComparer.Compare(aa, aa, options) };
                var diff = new ValidationRow { Document = item.Key, Page = item.Value, Case = "aa-vs-noaa-150", Result = ImageComparer.Compare(aa, noaa, options) };
                lock (gate) { rows.Add(identity); rows.Add(diff); }
            });
            rows.Sort((x, y) =>
            {
                int c = string.CompareOrdinal(x.Document, y.Document);
                if (c != 0) return c;
                c = x.Page.CompareTo(y.Page);
                return c != 0 ? c : string.CompareOrdinal(x.Case, y.Case);
            });
            return rows;
        }

        static string Name(int page, string variant) { return "render-" + page.ToString("000") + "-" + variant + ".png"; }
    }
}
