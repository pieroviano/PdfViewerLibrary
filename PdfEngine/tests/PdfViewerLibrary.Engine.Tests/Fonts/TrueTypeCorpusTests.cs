using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    /// <summary>Compiles the glyphs of TrueType fonts embedded (FontFile2) in pdf.js corpus PDFs.</summary>
    public class TrueTypeCorpusTests
    {
        public static IEnumerable<object[]> Files()
        {
            foreach (string f in new[] { "S2.pdf", "Test-plusminus.pdf", "ThuluthFeatures.pdf", "ArabicCIDTrueType.pdf", "arial_unicode_ab_cidfont.pdf", "TrueType_without_cmap.pdf", "basicapi.pdf" })
                yield return new object[] { f };
        }

        internal static List<byte[]> FontFile2(string pdf)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(pdf));
            var fonts = new List<byte[]>();
            int n = file.Xref.EntryCount;
            for (int i = 0; i < n; i++)
            {
                XRefEntry e = file.Xref.GetEntry(i);
                if (e == null) continue;
                try
                {
                    var d = file.Xref.Fetch(Ref.Get(i, e.Gen)) as Dict;
                    if (d == null) continue;
                    var s = file.Xref.FetchIfRef(d.GetRaw("FontFile2")) as BaseStream;
                    if (s != null) fonts.Add(s.GetBytes());
                }
                catch (PdfException) { }
            }
            return fonts;
        }

        private sealed class Tables
        {
            public Dictionary<string, KeyValuePair<int, int>> Map = new Dictionary<string, KeyValuePair<int, int>>();
            public byte[] Data;
            public int U16(int o) { return (Data[o] << 8) | Data[o + 1]; }
            public int I16(int o) { return (short)U16(o); }
            public int U32(int o) { return (Data[o] << 24) | (Data[o + 1] << 16) | (Data[o + 2] << 8) | Data[o + 3]; }
            public static Tables Parse(byte[] d)
            {
                var t = new Tables { Data = d };
                int num = t.U16(4);
                for (int i = 0, p = 12; i < num; i++, p += 16)
                {
                    string tag = "" + (char)d[p] + (char)d[p + 1] + (char)d[p + 2] + (char)d[p + 3];
                    t.Map[tag] = new KeyValuePair<int, int>(t.U32(p + 8), t.U32(p + 12));
                }
                return t;
            }
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void GlyphOutlinesStayInsideTheGlyfBoundingBoxAndMatchHmtxBearings(string pdf)
        {
            List<byte[]> fonts = FontFile2(pdf);
            Assert.NotEmpty(fonts);
            int simple = 0, exactBox = 0, lsbMatch = 0, composite = 0;
            foreach (byte[] data in fonts)
            {
                Tables t = Tables.Parse(data);
                if (!t.Map.ContainsKey("glyf") || !t.Map.ContainsKey("loca") || !t.Map.ContainsKey("head")) continue;
                int head = t.Map["head"].Key;
                int units = t.U16(head + 18);
                bool longLoca = t.U16(head + 50) != 0;
                byte[] glyf = new byte[t.Map["glyf"].Value];
                Array.Copy(data, t.Map["glyf"].Key, glyf, 0, Math.Min(glyf.Length, data.Length - t.Map["glyf"].Key));
                byte[] loca = new byte[t.Map["loca"].Value];
                Array.Copy(data, t.Map["loca"].Key, loca, 0, loca.Length);
                List<byte[]> glyphs = FontRendererFactory.ParseGlyfTable(glyf, loca, longLoca);
                var font = new TrueTypeCompiled(glyphs, null, new[] { 1.0 / units, 0, 0, 1.0 / units, 0, 0 });
                int numHm = t.Map.ContainsKey("hhea") ? t.U16(t.Map["hhea"].Key + 34) : 0;
                int hmtx = t.Map.ContainsKey("hmtx") ? t.Map["hmtx"].Key : -1;

                for (int g = 0; g < glyphs.Count && g < 400; g++)
                {
                    byte[] code = glyphs[g];
                    if (code.Length < 10) { Assert.True(font.CompileGlyph(code, g).IsEmpty); continue; }
                    GlyphOutline o = font.CompileGlyph(code, g);
                    int contours = (short)((code[0] << 8) | code[1]);
                    if (contours < 0) { composite++; Assert.Equal(GlyphCommandType.Save, o.Commands[1].Type); continue; }
                    double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
                    int moves = 0;
                    foreach (GlyphCommand c in o.Commands)
                    {
                        if (c.Type == GlyphCommandType.MoveTo) moves++;
                        if (c.Type == GlyphCommandType.Save || c.Type == GlyphCommandType.Transform || c.Type == GlyphCommandType.Restore || c.Type == GlyphCommandType.ClosePath) continue;
                        double[] a = c.Args;
                        for (int k = 0; k < a.Length; k += 2)
                        {
                            minX = Math.Min(minX, a[k]); maxX = Math.Max(maxX, a[k]);
                            minY = Math.Min(minY, a[k + 1]); maxY = Math.Max(maxY, a[k + 1]);
                        }
                    }
                    Assert.Equal(contours, moves);
                    if (contours == 0) continue;
                    int xMin = (short)((code[2] << 8) | code[3]), yMin = (short)((code[4] << 8) | code[5]);
                    int xMax = (short)((code[6] << 8) | code[7]), yMax = (short)((code[8] << 8) | code[9]);
                    // Every point (control points included) lies inside the header box.
                    Assert.True(minX >= xMin - 1 && maxX <= xMax + 1 && minY >= yMin - 1 && maxY <= yMax + 1,
                        pdf + " glyph " + g + ": [" + minX + " " + minY + " " + maxX + " " + maxY + "] vs [" + xMin + " " + yMin + " " + xMax + " " + yMax + "]");
                    simple++;
                    if (minX == xMin && minY == yMin && maxX == xMax && maxY == yMax) exactBox++;
                    if (hmtx >= 0)
                    {
                        int lsb = g < numHm ? t.I16(hmtx + 4 * g + 2) : t.I16(hmtx + 4 * numHm + 2 * (g - numHm));
                        if (lsb == xMin) lsbMatch++;
                    }
                    // The baked path applies 1/unitsPerEm.
                    float[] path = o.GetPath();
                    Assert.Equal(GlyphOutline.OpMoveTo, path[0]);
                    Assert.Equal(GlyphOutline.OpClosePath, path[path.Length - 1]);
                    Assert.Equal(minX / units, Math.Min(MinCoordinate(path, 0), double.MaxValue), 3);
                }
            }
            Assert.True(simple > 0, "no simple glyphs found in " + pdf);
            Assert.True(exactBox >= simple * 0.9, pdf + ": exact boxes " + exactBox + " of " + simple);
            Assert.True(lsbMatch >= simple * 0.8, pdf + ": lsb matches " + lsbMatch + " of " + simple);
        }

        private static double MinCoordinate(float[] path, int axis)
        {
            double min = double.MaxValue;
            int i = 0;
            while (i < path.Length)
            {
                float op = path[i++];
                int pairs = op == GlyphOutline.OpMoveTo || op == GlyphOutline.OpLineTo ? 1 : op == GlyphOutline.OpQuadraticCurveTo ? 2 : op == GlyphOutline.OpCurveTo ? 3 : 0;
                for (int k = 0; k < pairs; k++, i += 2) min = Math.Min(min, path[i + axis]);
            }
            return min;
        }

        [Fact]
        public void FontWithAGlyphIdRoundTripThroughTheFactory()
        {
            // Test-plusminus embeds subsets whose cmap may be unsupported: only fonts accepted by the factory are checked.
            int created = 0;
            foreach (string pdf in new[] { "S2.pdf", "Test-plusminus.pdf", "ThuluthFeatures.pdf", "arial_unicode_ab_cidfont.pdf", "basicapi.pdf" })
            {
                foreach (byte[] data in FontFile2(pdf))
                {
                    CompiledFont f;
                    try { f = FontRendererFactory.Create(data, null, false); }
                    catch (FormatError) { continue; }
                    created++;
                    Assert.IsType<TrueTypeCompiled>(f);
                    Assert.True(f.Glyphs.Count > 1);
                    Assert.True(f.FontMatrix[0] > 0 && f.FontMatrix[0] < 0.01);
                }
            }
            Assert.True(created > 0);
        }
    }
}
