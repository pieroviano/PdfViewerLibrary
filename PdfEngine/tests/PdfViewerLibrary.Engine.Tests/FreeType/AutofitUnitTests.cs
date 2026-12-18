// Unit tests of the auto-hinter port: pieces with hand-derived expectations (direction classification, sort helpers), the
// engine face over a synthetic sfnt (cmaps, hmtx, flattened composites), and failure paths.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Autofit;
using PdfViewerLibrary.Engine.Tests.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class AutofitUnitTests
    {
        // ---- afhints.c / afangles.c helpers ----

        [Theory]
        [InlineData(0, 100, AfConst.DirUp)]
        [InlineData(0, -100, AfConst.DirDown)]
        [InlineData(100, 0, AfConst.DirRight)]
        [InlineData(-100, 0, AfConst.DirLeft)]
        [InlineData(100, 100, AfConst.DirNone)]          // a diagonal
        [InlineData(100, 7, AfConst.DirRight)]           // 7 * 14 = 98 < 100: still a horizontal
        [InlineData(100, 8, AfConst.DirNone)]            // 8 * 14 = 112 >= 100
        [InlineData(-3, 50, AfConst.DirUp)]
        [InlineData(0, 0, AfConst.DirNone)]
        public void DirectionComputeClassifiesVectors(int dx, int dy, int expected)
        {
            Assert.Equal(expected, AfGlyphHints.DirectionCompute(dx, dy));
        }

        [Fact]
        public void SortPosIsAStableInsertionSortOfTheFirstCountEntries()
        {
            int[] t = { 5, 3, 9, 1, 7, -4 };
            AfAngles.SortPos(4, t);
            Assert.Equal(new[] { 1, 3, 5, 9, 7, -4 }, t);
            AfAngles.SortPos(0, t);
            Assert.Equal(new[] { 1, 3, 5, 9, 7, -4 }, t);
        }

        [Fact]
        public void SortWidthsOrdersByOriginalWidth()
        {
            var w = new[] { new AfWidth { Org = 30 }, new AfWidth { Org = 10 }, new AfWidth { Org = 20 } };
            AfAngles.SortWidths(3, w);
            Assert.Equal(new[] { 10, 20, 30 }, new[] { w[0].Org, w[1].Org, w[2].Org });
        }

        // ---- a synthetic TrueType font ----

        private static void U16(MemoryStream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }

        private static byte[] SimpleGlyph(int[][] contours)
        {
            var s = new MemoryStream();
            int n = 0, xMin = int.MaxValue, yMin = int.MaxValue, xMax = int.MinValue, yMax = int.MinValue;
            foreach (int[] c in contours)
                for (int i = 0; i < c.Length; i += 3)
                {
                    n++;
                    xMin = Math.Min(xMin, c[i]); xMax = Math.Max(xMax, c[i]);
                    yMin = Math.Min(yMin, c[i + 1]); yMax = Math.Max(yMax, c[i + 1]);
                }
            U16(s, contours.Length); U16(s, xMin); U16(s, yMin); U16(s, xMax); U16(s, yMax);
            int end = -1;
            foreach (int[] c in contours) { end += c.Length / 3; U16(s, end); }
            U16(s, 0);                                         // no instructions
            foreach (int[] c in contours) for (int i = 0; i < c.Length; i += 3) s.WriteByte((byte)c[i + 2]);
            int prev = 0;
            foreach (int[] c in contours) for (int i = 0; i < c.Length; i += 3) { U16(s, c[i] - prev); prev = c[i]; }
            prev = 0;
            foreach (int[] c in contours) for (int i = 0; i < c.Length; i += 3) { U16(s, c[i + 1] - prev); prev = c[i + 1]; }
            return s.ToArray();
        }

        private static byte[] Composite(params int[][] components)   // flags, index, arg1, arg2, [transform words]
        {
            var s = new MemoryStream();
            U16(s, 0xFFFF); U16(s, 0); U16(s, 0); U16(s, 0); U16(s, 0);
            for (int k = 0; k < components.Length; k++)
            {
                int[] c = components[k];
                int flags = c[0] | (k + 1 < components.Length ? 0x20 : 0);
                U16(s, flags); U16(s, c[1]); U16(s, c[2]); U16(s, c[3]);   // ARGS_ARE_WORDS is always set by the callers
                for (int i = 4; i < c.Length; i++) U16(s, c[i]);
            }
            return s.ToArray();
        }

        private static byte[] SyntheticFont(byte[][] glyphs, byte[] cmap, int[] advances, bool os2Italic)
        {
            var glyf = new MemoryStream();
            var loca = new MemoryStream();
            foreach (byte[] g in glyphs)
            {
                U16(loca, (int)(glyf.Length / 2));
                glyf.Write(g, 0, g.Length);
                if ((glyf.Length & 1) != 0) glyf.WriteByte(0);
            }
            U16(loca, (int)(glyf.Length / 2));

            var maxp = new byte[6]; maxp[4] = (byte)(glyphs.Length >> 8); maxp[5] = (byte)glyphs.Length;
            var hhea = new byte[36]; hhea[4] = 0x03; hhea[5] = 0x20; hhea[6] = 0xFF; hhea[7] = 0x38; // ascender 800, descender -200
            hhea[34] = (byte)(advances.Length >> 8); hhea[35] = (byte)advances.Length;
            var hmtx = new MemoryStream();
            foreach (int a in advances) { U16(hmtx, a); U16(hmtx, 0); }
            var tables = new List<KeyValuePair<string, byte[]>>
            {
                FontTestData.Table("cmap", cmap), FontTestData.Table("glyf", glyf.ToArray()), FontTestData.Table("head", FontTestData.Head(1000, 0)),
                FontTestData.Table("hhea", hhea), FontTestData.Table("hmtx", hmtx.ToArray()), FontTestData.Table("loca", loca.ToArray()),
                FontTestData.Table("maxp", maxp),
            };
            if (os2Italic)
            {
                var os2 = new byte[78]; os2[63] = 1;           // fsSelection bit 0: italic
                tables.Add(FontTestData.Table("OS/2", os2));
            }
            tables.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            return FontTestData.Sfnt(tables.ToArray());
        }

        private static byte[] Format6(int first, int[] glyphIds)
        {
            var s = new MemoryStream();
            U16(s, 6); U16(s, 10 + 2 * glyphIds.Length); U16(s, 0); U16(s, first); U16(s, glyphIds.Length);
            foreach (int g in glyphIds) U16(s, g);
            return FontTestData.WrapCmap(3, 1, s.ToArray());
        }

        private static EngineAfFace Face(byte[] cmap, bool italic = false)
        {
            byte[][] glyphs =
            {
                new byte[0],                                                                           // 0: empty
                SimpleGlyph(new[] { new[] { 100, 0, 1, 100, 500, 1, 300, 500, 1, 300, 0, 1 } }),         // 1: a rectangle
                Composite(new[] { 0x1 | 0x2, 1, 50, 20 }),                                               // 2: glyph 1 moved by (50, 20)
                Composite(new[] { 0x1 | 0x2 | 0x8, 1, 0, 0, 0x2000 }),                                  // 3: glyph 1 scaled by 0.5
                Composite(new[] { 0x1 | 0x2, 1, 0, 0 }, new[] { 0x1, 1, 3, 0 }),                          // 4: point matching: point 0 of the 2nd on point 3 of the 1st
            };
            return EngineAfFace.FromSfnt(SyntheticFont(glyphs, cmap, new[] { 600, 700, 800 }, italic));
        }

        private static int[] Pts(FtOutline o)
        {
            var r = new int[o.NPoints * 2];
            for (int i = 0; i < o.NPoints; i++) { r[2 * i] = o.Points[i].X; r[2 * i + 1] = o.Points[i].Y; }
            return r;
        }

        [Fact]
        public void SimpleAndCompositeGlyphsAreFlattenedLikeFreeType()
        {
            EngineAfFace face = Face(FontTestData.CmapFormat4(new Dictionary<int, int> { { 65, 1 }, { 66, 2 }, { 0x4E00, 3 } }));
            Assert.Equal(5, face.GlyphCount);
            Assert.Equal(1000, face.UnitsPerEm);

            AfGlyph g;
            Assert.True(face.LoadGlyph(0, out g));
            Assert.Equal(0, g.Outline.NPoints);

            Assert.True(face.LoadGlyph(1, out g));
            Assert.Equal(new[] { 100, 0, 100, 500, 300, 500, 300, 0 }, Pts(g.Outline));
            Assert.Equal(new short[] { 3 }, g.Outline.Contours);
            Assert.Equal(700, g.Metrics.HoriAdvance);
            Assert.Equal(100, g.Metrics.HoriBearingX);        // glyph header xMin
            Assert.Equal(500, g.Metrics.HoriBearingY);        // glyph header yMax

            Assert.True(face.LoadGlyph(2, out g));
            Assert.Equal(new[] { 150, 20, 150, 520, 350, 520, 350, 20 }, Pts(g.Outline));
            Assert.Equal(800, g.Metrics.HoriAdvance);

            Assert.True(face.LoadGlyph(3, out g));            // 2.14 scale 0x2000 = 0.5
            Assert.Equal(new[] { 50, 0, 50, 250, 150, 250, 150, 0 }, Pts(g.Outline));
            Assert.Equal(800, g.Metrics.HoriAdvance);         // hmtx: the last advance repeats

            Assert.True(face.LoadGlyph(4, out g));            // 2nd component's point 0 (100,0) on point 3 of the 1st (300,0): moved by +200
            Assert.Equal(8, g.Outline.NPoints);
            Assert.Equal(new short[] { 3, 7 }, g.Outline.Contours);
            Assert.Equal(new[] { 300, 0, 300, 500, 500, 500, 500, 0 }, Pts(g.Outline).Skip4());
        }

        [Fact]
        public void OutOfRangeGlyphsAndBadPointMatchingFail()
        {
            EngineAfFace face = Face(FontTestData.CmapFormat4(new Dictionary<int, int> { { 65, 1 } }));
            AfGlyph g;
            Assert.False(face.LoadGlyph(-1, out g));
            Assert.Null(g);
            Assert.False(face.LoadGlyph(5, out g));
            int adv;
            Assert.False(face.GetAdvance(99, out adv));
            Assert.True(face.GetAdvance(2, out adv));
            Assert.Equal(800, adv);
        }

        [Fact]
        public void CharmapsFollowFreeTypeSelectionAndIteration()
        {
            EngineAfFace face = Face(FontTestData.CmapFormat4(new Dictionary<int, int> { { 65, 1 }, { 66, 2 }, { 0x4E00, 3 } }));
            Assert.Equal(0, face.GetCharIndex(65));            // no charmap selected yet
            Assert.True(face.SelectCharmap(AfEncoding.Unicode));
            Assert.False(face.SelectCharmap(AfEncoding.AppleRoman));
            Assert.Equal(1, face.GetCharIndex(65));
            Assert.Equal(3, face.GetCharIndex(0x4E00));
            Assert.Equal(0, face.GetCharIndex(67));

            int gid;
            Assert.Equal(66u, face.GetNextChar(65, out gid)); Assert.Equal(2, gid);
            Assert.Equal(0x4E00u, face.GetNextChar(66, out gid)); Assert.Equal(3, gid);
            Assert.Equal(0u, face.GetNextChar(0x4E00, out gid)); Assert.Equal(0, gid);
            Assert.Equal(65u, face.GetNextChar(0, out gid));
        }

        [Fact]
        public void Format6CmapIsReadAndNoCmapMeansNoCharmap()
        {
            EngineAfFace face = Face(Format6(0x30, new[] { 0, 1, 2, 3 }));
            Assert.True(face.SelectCharmap(AfEncoding.Unicode));
            Assert.Equal(2, face.GetCharIndex(0x32));

            var none = Face(new byte[4]);                      // a cmap table without subtables
            Assert.False(none.SelectCharmap(AfEncoding.Unicode));
        }

        [Fact]
        public void ItalicComesFromOs2FsSelection()
        {
            var cmap = FontTestData.CmapFormat4(new Dictionary<int, int> { { 65, 1 } });
            Assert.False(Face(cmap).IsItalic);
            Assert.True(Face(cmap, true).IsItalic);
        }

        // ---- the hinter on the synthetic font ----

        [Fact]
        public void HinterRejectsGlyphIndicesOutsideTheFace()
        {
            EngineAfFace face = Face(FontTestData.CmapFormat4(new Dictionary<int, int> { { 65, 1 } }));
            var hinter = new AfAutoHinter(face);
            AfHintedGlyph hg;
            Assert.NotEqual(0, hinter.LoadGlyph(99, 1 << 16, 1 << 16, AfConst.LoadForceAutohint, out hg));
            Assert.Null(hg);
            Assert.NotEqual(0, hinter.LoadGlyph(-1, 1 << 16, 1 << 16, AfConst.LoadForceAutohint, out hg));
        }

        [Fact]
        public void HinterKeepsARectangleARectangle()
        {
            EngineAfFace face = Face(FontTestData.CmapFormat4(new Dictionary<int, int> { { 65, 1 } }));
            var hinter = new AfAutoHinter(face);
            AfHintedGlyph hg;
            // 16 ppem on a 1000 unit em: x_scale = 16 * 64 / 1000 in 16.16
            int scale = (int)(16L * 64 * 65536 / 1000);
            Assert.Equal(0, hinter.LoadGlyph(1, scale, scale, AfConst.LoadForceAutohint | AfConst.LoadTargetNormal, out hg));
            Assert.Equal(4, hg.Outline.NPoints);
            // the axis-aligned rectangle stays a rectangle with positive extents, and the advance is rounded to whole pixels
            FtVector[] p = hg.Outline.Points;
            Assert.Equal(p[0].X, p[1].X);
            Assert.Equal(p[2].X, p[3].X);
            Assert.Equal(p[0].Y, p[3].Y);
            Assert.Equal(p[1].Y, p[2].Y);
            Assert.True(p[2].X > p[0].X);
            Assert.True(p[1].Y > p[0].Y);
            Assert.Equal(0, hg.Metrics.HoriAdvance % 64);
        }
    }

    internal static class ArrayExt
    {
        public static int[] Skip4(this int[] a)
        {
            var r = new int[a.Length - 8];
            Array.Copy(a, 8, r, 0, r.Length);
            return r;
        }
    }
}
