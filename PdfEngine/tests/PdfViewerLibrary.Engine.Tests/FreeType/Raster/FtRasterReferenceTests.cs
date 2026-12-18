// Differential tests of the rasterizer port against the real FreeType 2.4.3 renderers (smooth, raster1, smooth-lcd,
// smooth-lcdv). The reference harness (FreeType/Reference/Raster) renders the SAME outlines (RasterCases) and records
// a hash of every result (error, bearings, bitmap) in FtRasterReference.Generated.cs plus full bitmaps for the dumped cases.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Raster;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType.Raster
{
    public class FtRasterReferenceTests
    {
        /// <summary>Env var naming a scratch directory: writes cases.bin there; compares with out.bin when ref.exe produced one.</summary>
        private const string DirVar = "FT_RASTER_REF_DIR";

        [Fact]
        public void WriteReferenceCasesAndCompareFullBitmapsWhenRequested()
        {
            string dir = Environment.GetEnvironmentVariable(DirVar);
            if (string.IsNullOrEmpty(dir)) return;
            List<RasterCase> cases = RasterCases.All();
            Directory.CreateDirectory(dir);
            RasterCases.Write(Path.Combine(dir, "cases.bin"), cases);
            string outPath = Path.Combine(dir, "out.bin");
            if (!File.Exists(outPath)) return;

            int compared = 0, bad = 0;
            var first = new List<string>();
            using (var r = new BinaryReader(File.OpenRead(outPath)))
            {
                int n = r.ReadInt32();
                Assert.Equal(cases.Count, n);
                for (int i = 0; i < n; i++)
                {
                    int err = r.ReadInt32();
                    int left = r.ReadInt32(), top = r.ReadInt32(), w = r.ReadInt32(), rows = r.ReadInt32(), pitch = r.ReadInt32(), pm = r.ReadInt32();
                    byte[] buf = r.ReadBytes(err == 0 ? rows * pitch : 0);
                    FtRenderedGlyph g;
                    int e = RasterCases.Render(cases[i], out g);
                    bool ok = e == err;
                    if (ok && err == 0)
                    {
                        ok = g.Left == left && g.Top == top && g.Bitmap.Width == w && g.Bitmap.Rows == rows && g.Bitmap.Pitch == pitch && g.Bitmap.PixelMode == pm;
                        for (int k = 0; ok && k < buf.Length; k++) ok = g.Bitmap.Buffer[k] == buf[k];
                    }
                    compared++;
                    if (!ok) { bad++; if (first.Count < 8) first.Add(i + " " + cases[i].Name + " err C=" + err + " cs=" + e); }
                }
            }
            Assert.True(bad == 0, bad + " of " + compared + " differ: " + string.Join("; ", first));
            File.WriteAllText(Path.Combine(dir, "compared.txt"), compared + " cases bit-exact\n");
        }
    }
}
