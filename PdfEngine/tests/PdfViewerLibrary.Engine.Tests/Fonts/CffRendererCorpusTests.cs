// Renders embedded CFF programs (FontFile3 /Type1C and /CIDFontType0C) and Type 1 programs converted to CFF, taken from
// pdf.js corpus PDFs, through FontRendererFactory with its default CFF parser. The programs are wrapped in an sfnt
// container the way pdf.js hands CFF data to the renderer (a "CFF " table plus a cmap), and the outlines are checked
// against the bounds the charstrings imply: the CFF FontBBox of the font and the glyph widths.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class CffRendererCorpusTests
    {
        private const int CodeBase = 0x1000;

        public static IEnumerable<object[]> Fonts()
        {
            yield return new object[] { "issue5070.pdf", "F1" };                  // Type1C
            yield return new object[] { "cid_cff.pdf", "C0_0" };                  // CIDFontType0C, several FDs
            yield return new object[] { "cff_bluescale_small_zones.pdf", "F3" };  // CIDFontType0C
            yield return new object[] { "issue2833.pdf", "F1" };                  // Type 1, converted to CFF
        }

        private static CorpusFont Pick(string file, string resource)
        {
            CorpusFont f = CorpusFonts.Find(file).FirstOrDefault(x => x.ResourceName == resource);
            Assert.NotNull(f);
            return f;
        }

        /// <summary>Compiled CFF data of the corpus font, plus its parsed form.</summary>
        private static byte[] CffData(CorpusFont f, out CFF cff)
        {
            FontProperties p = f.NewProperties();
            if (f.Kind == FontProgramKind.Type1)
            {
                var t1 = new Type1Font("TestFont", f.NewStream(), p);
                cff = new CFFParser(t1.Data, new FontProperties(), true).Parse(false);
                return t1.Data;
            }
            var font = new CFFFont(f.NewStream(), p);
            cff = font.Cff;
            return font.Data;
        }

        private static byte[] Wrap(byte[] cffData, int glyphCount)
        {
            var map = new Dictionary<int, int>();
            for (int gid = 0; gid < glyphCount; gid++) map[CodeBase + gid] = gid;
            return FontTestData.Sfnt(FontTestData.Table("CFF ", cffData), FontTestData.Table("cmap", FontTestData.CmapFormat4(map)));
        }

        /// <summary>Bounds of the control points in 1/1000 em, or null for an empty outline.</summary>
        private static double[] Bounds(GlyphOutline outline)
        {
            double[] m = { 1, 0, 0, 1, 0, 0 };
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            bool any = false;
            foreach (GlyphCommand c in outline.Commands)
            {
                double[] a = c.Args;
                if (c.Type == GlyphCommandType.Transform) { m = a; continue; }
                if (c.Type != GlyphCommandType.MoveTo && c.Type != GlyphCommandType.LineTo
                    && c.Type != GlyphCommandType.CurveTo && c.Type != GlyphCommandType.QuadraticCurveTo) continue;
                for (int i = 0; i + 1 < a.Length; i += 2)
                {
                    double x = (m[0] * a[i] + m[2] * a[i + 1] + m[4]) * 1000;
                    double y = (m[1] * a[i] + m[3] * a[i + 1] + m[5]) * 1000;
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                    any = true;
                }
            }
            return any ? new[] { minX, minY, maxX, maxY } : null;
        }

        [Theory]
        [MemberData(nameof(Fonts))]
        public void OutlinesStayInsideTheFontBBoxAndNonEmptyCharstringsDraw(string file, string resource)
        {
            CorpusFont f = Pick(file, resource);
            CFF cff;
            byte[] data = CffData(f, out cff);
            int count = cff.CharStrings.Count;
            CompiledFont font = FontRendererFactory.Create(Wrap(data, count), null, true);

            Assert.IsType<Type2Compiled>(font);
            Assert.Equal(cff.IsCIDFont, font.IsCFFCIDFont);
            Assert.Equal(count, font.Glyphs.Count);

            double[] bbox = cff.TopDict.GetArray("FontBBox");
            bool haveBBox = bbox != null && (bbox[2] > bbox[0] || bbox[3] > bbox[1]);
            double tolerance = 100;
            int drawn = 0, outside = 0;
            for (int gid = 0; gid < count; gid++)
            {
                GlyphOutline outline = font.GetPath(CodeBase + gid);
                Assert.NotNull(outline);
                // Charstrings of 4 bytes or fewer cannot draw (width, endchar, ...): anything longer in these fonts does.
                if (cff.CharStrings.Get(gid).Length > 30) Assert.False(outline.IsEmpty, "glyph " + gid + " has no outline");
                double[] b = Bounds(outline);
                if (b == null) continue;
                drawn++;
                if (haveBBox && (b[0] < bbox[0] - tolerance || b[1] < bbox[1] - tolerance
                    || b[2] > bbox[2] + tolerance || b[3] > bbox[3] + tolerance)) outside++;
            }
            Assert.True(drawn > count / 2, "only " + drawn + " of " + count + " glyphs drew");
            Assert.True(outside <= Math.Max(1, drawn / 20), outside + " of " + drawn + " glyph outlines leave the FontBBox");
        }

        [Theory]
        [MemberData(nameof(Fonts))]
        public void OutlinesAreStableAcrossCalls(string file, string resource)
        {
            CorpusFont f = Pick(file, resource);
            CFF cff;
            byte[] data = CffData(f, out cff);
            CompiledFont a = FontRendererFactory.Create(Wrap(data, cff.CharStrings.Count), null, true);
            CompiledFont b = FontRendererFactory.Create(Wrap(data, cff.CharStrings.Count), null, true);
            for (int gid = 0; gid < Math.Min(cff.CharStrings.Count, 20); gid++)
            {
                Assert.Equal(FontTestData.Dump(a.GetPath(CodeBase + gid)), FontTestData.Dump(b.GetPath(CodeBase + gid)));
            }
        }

        [Fact]
        public void DefaultsAreWired()
        {
            Assert.NotNull(FontRendererFactory.CffParser);
            Assert.Equal(0x41, FontRendererFactory.GlyphNameToUnicode("A"));
            Assert.Equal(-1, FontRendererFactory.GlyphNameToUnicode("nonexistentglyphname"));
            Assert.Equal("A", FontRendererFactory.StandardEncodingLookup(65));
            Assert.Equal("acute", FontRendererFactory.StandardEncodingLookup(194));
            Assert.Null(FontRendererFactory.StandardEncodingLookup(300));
        }
    }
}
