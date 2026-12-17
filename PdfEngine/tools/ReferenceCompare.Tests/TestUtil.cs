// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.IO;
using PdfEngine.ReferenceCompare;

namespace PdfEngine.ReferenceCompare.Tests
{
    internal static class TestUtil
    {
        public static string ReferenceDir()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_REFERENCE_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"C:\CommonLibrary\_PortCorpus\reference";
            if (!Directory.Exists(dir)) throw new DirectoryNotFoundException("Reference outputs not found at " + dir);
            return dir;
        }

        /// <summary>Deterministic pseudo-random gray image.</summary>
        public static PixelImage Noise(int w, int h, int seed)
        {
            var img = new PixelImage(w, h);
            uint s = (uint)seed * 2654435761u + 1;
            for (int p = 0; p < w * h; p++)
            {
                s = s * 1664525u + 1013904223u;
                byte v = (byte)(s >> 24);
                img.Rgb[p * 3] = v; img.Rgb[p * 3 + 1] = v; img.Rgb[p * 3 + 2] = v;
            }
            return img;
        }

        public static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "refcompare-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }
    }
}
