using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;
using T = PdfViewerLibrary.Engine.Tests.Fonts.FontTestData;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class TrueTypeRendererTests
    {
        private static readonly GPoint[] Square =
        {
            new GPoint(0, 0, true), new GPoint(100, 0, true), new GPoint(100, 100, true), new GPoint(0, 100, true),
        };
        private const string FM = "Transform(0.001, 0, 0, 0.001, 0, 0)";

        private static TrueTypeCompiled Font(params byte[][] glyphs)
        {
            byte[] data = T.TrueTypeFont(glyphs, new Dictionary<int, int> { { 'A', 1 }, { 'B', 2 }, { 'C', 3 } }, 1000, false);
            return (TrueTypeCompiled)FontRendererFactory.Create(data, null, false);
        }

        private static GlyphOutline Compile(byte[] glyph, params byte[][] others)
        {
            var all = new List<byte[]> { new byte[0], glyph };
            all.AddRange(others);
            TrueTypeCompiled f = Font(all.ToArray());
            return f.CompileGlyph(f.Glyphs[1], 1);
        }

        [Fact]
        public void SquareContourIsClosedByTheStartPoint()
        {
            GlyphOutline o = Compile(T.SimpleGlyph(new[] { Square }, false));
            Assert.Equal(FM + " MoveTo(0, 0) LineTo(100, 0) LineTo(100, 100) LineTo(0, 100) LineTo(0, 0) ClosePath()", T.Dump(o));
            Assert.Equal(new[] { 0.001, 0, 0, 0.001, 0, 0 }, o.FontMatrix);
        }

        [Fact]
        public void GetPathBakesTheFontMatrix()
        {
            float[] p = Compile(T.SimpleGlyph(new[] { Square }, false)).GetPath();
            float[] expected = { 0, 0, 0, 1, 0.1f, 0, 1, 0.1f, 0.1f, 1, 0, 0.1f, 1, 0, 0, 4 };
            Assert.Equal(expected.Length, p.Length);
            for (int i = 0; i < p.Length; i++) Assert.Equal(expected[i], p[i], 5);
        }

        [Fact]
        public void OffCurveHandling()
        {
            // on, off, on: a single quadratic.
            Assert.Equal(FM + " MoveTo(0, 0) QuadraticCurveTo(50, 100, 100, 0) LineTo(0, 0) ClosePath()",
                T.Dump(Compile(T.SimpleGlyph(new[] { new[] { new GPoint(0, 0, true), new GPoint(50, 100, false), new GPoint(100, 0, true) } }, false))));
            // Starts off-curve: the last (on-curve) point becomes the start.
            Assert.Equal(FM + " MoveTo(0, 0) QuadraticCurveTo(50, 100, 100, 0) LineTo(0, 0) ClosePath()",
                T.Dump(Compile(T.SimpleGlyph(new[] { new[] { new GPoint(50, 100, false), new GPoint(100, 0, true), new GPoint(0, 0, true) } }, false))));
            // Both ends off-curve: implicit start at their midpoint, implicit points between consecutive off-curve points.
            Assert.Equal(FM + " MoveTo(50, 50) QuadraticCurveTo(0, 0, 50, 0) QuadraticCurveTo(100, 0, 100, 50) QuadraticCurveTo(100, 100, 50, 50) ClosePath()",
                T.Dump(Compile(T.SimpleGlyph(new[] { new[] { new GPoint(0, 0, false), new GPoint(100, 0, false), new GPoint(100, 100, false) } }, false))));
        }

        [Fact]
        public void SecondContourFirstClosesTheFirstSubpath()
        {
            var tri = new[] { new GPoint(200, 0, true), new GPoint(300, 0, true), new GPoint(250, 100, true) };
            Assert.Equal(FM + " MoveTo(0, 0) LineTo(100, 0) LineTo(100, 100) LineTo(0, 100) LineTo(0, 0)"
                + " LineTo(0, 0) MoveTo(200, 0) LineTo(300, 0) LineTo(250, 100) LineTo(200, 0) ClosePath()",
                T.Dump(Compile(T.SimpleGlyph(new[] { Square, tri }, false))));
        }

        [Fact]
        public void ShortVectorsRepeatsAndInstructionsDecodeLikeTheLongForm()
        {
            var pts = new List<GPoint> { new GPoint(0, 0, true) };
            for (int i = 1; i <= 6; i++) pts.Add(new GPoint(i * 10, 0, true));   // repeated flags, dy == 0
            pts.Add(new GPoint(60, -300, true));                                  // negative short y
            pts.Add(new GPoint(-80, -300, true));                                 // negative short x, same y
            pts.Add(new GPoint(-80, 900, false));                                 // 16-bit y delta
            pts.Add(new GPoint(-2000, 900, true));                                // 16-bit x delta
            var contour = new[] { pts.ToArray() };
            string longForm = T.Dump(Compile(T.SimpleGlyph(contour, false)));
            string shortForm = T.Dump(Compile(T.SimpleGlyph(contour, true, new byte[] { 0xb0, 0x01, 0x02, 0x03, 0x04 })));
            Assert.Equal(longForm, shortForm);
            Assert.Contains("LineTo(60, -300) LineTo(-80, -300) QuadraticCurveTo(-80, 900, -2000, 900)", longForm);
        }

        [Fact]
        public void CompositeGlyphEmitsSaveTransformRestorePerComponent()
        {
            byte[] sq = T.SimpleGlyph(new[] { Square }, false);
            byte[] comp = T.CompositeGlyph(
                new Component { GlyphIndex = 1, Flags = 0x02, Arg1 = 10, Arg2 = -20 },
                new Component { GlyphIndex = 1, Flags = 0x03 | 0x08, Arg1 = -300, Arg2 = 400, Scale = new[] { 0.5 } });
            GlyphOutline o = CompileAt(2, sq, comp);
            string sqCmds = "MoveTo(0, 0) LineTo(100, 0) LineTo(100, 100) LineTo(0, 100) LineTo(0, 0)";
            Assert.Equal(FM + " Save() Transform(1, 0, 0, 1, 10, -20) " + sqCmds + " Restore()"
                + " Save() Transform(0.5, 0, 0, 0.5, -300, 400) " + sqCmds + " Restore() ClosePath()", T.Dump(o));
            float[] p = o.GetPath();
            // Second square, corner (100,100): (100*0.5-300, 100*0.5+400) * 0.001.
            int idx = Array.IndexOf(p, -0.25f);
            Assert.True(idx > 0);
            Assert.Equal(0.4f, p[idx + 1], 5); // corner (100,0)
        }

        private static GlyphOutline CompileAt(int gid, params byte[][] glyphs)
        {
            var all = new List<byte[]> { new byte[0] };
            all.AddRange(glyphs);
            TrueTypeCompiled f = Font(all.ToArray());
            return f.CompileGlyph(f.Glyphs[gid], gid);
        }

        [Fact]
        public void CompositeScaleVariants()
        {
            byte[] sq = T.SimpleGlyph(new[] { Square }, false);
            byte[] comp = T.CompositeGlyph(
                new Component { GlyphIndex = 1, Flags = 0x02 | 0x40, Arg1 = 1, Arg2 = 2, Scale = new[] { 0.5, 0.25 } },
                new Component { GlyphIndex = 1, Flags = 0x02 | 0x80, Arg1 = 3, Arg2 = 4, Scale = new[] { 0.5, 0.25, -0.25, 1.0 } },
                new Component { GlyphIndex = 1, Flags = 0, Arg1 = 7, Arg2 = 9 }); // point matching: offset stays 0
            string d = T.Dump(CompileAt(2, sq, comp));
            Assert.Contains("Transform(0.5, 0, 0, 0.25, 1, 2)", d);
            Assert.Contains("Transform(0.5, 0.25, -0.25, 1, 3, 4)", d);
            Assert.Contains("Transform(1, 0, 0, 1, 0, 0)", d);
        }

        [Fact]
        public void CompositeWithMissingEmptyAndRecursiveComponents()
        {
            byte[] sq = T.SimpleGlyph(new[] { Square }, false);
            byte[] comp = T.CompositeGlyph(
                new Component { GlyphIndex = 99, Flags = 0x02, Arg1 = 1, Arg2 = 1 },   // missing: skipped entirely
                new Component { GlyphIndex = 0, Flags = 0x02, Arg1 = 2, Arg2 = 2 },    // empty: transform only
                new Component { GlyphIndex = 2, Flags = 0x02, Arg1 = 3, Arg2 = 3 },    // itself: skipped by the recursion guard
                new Component { GlyphIndex = 1, Flags = 0x02, Arg1 = 4, Arg2 = 4 });
            Assert.Equal(FM + " Save() Transform(1, 0, 0, 1, 2, 2) Restore() Save() Transform(1, 0, 0, 1, 3, 3) Restore()"
                + " Save() Transform(1, 0, 0, 1, 4, 4) MoveTo(0, 0) LineTo(100, 0) LineTo(100, 100) LineTo(0, 100) LineTo(0, 0) Restore() ClosePath()",
                T.Dump(CompileAt(2, sq, comp)));
        }

        [Fact]
        public void NegativeArgumentsAreSignedOnlyWhenTheyAreOffsets()
        {
            byte[] sq = T.SimpleGlyph(new[] { Square }, false);
            byte[] comp = T.CompositeGlyph(
                new Component { GlyphIndex = 1, Flags = 0x03, Arg1 = -1000, Arg2 = -2 });
            Assert.Contains("Transform(1, 0, 0, 1, -1000, -2)", T.Dump(CompileAt(2, sq, comp)));
        }

        [Fact]
        public void EmptyGlyphsAreNoops()
        {
            TrueTypeCompiled f = Font(T.SimpleGlyph(new[] { Square }, false));
            Assert.Same(GlyphOutline.Empty, f.CompileGlyph(new byte[0], 0));
            Assert.Same(GlyphOutline.Empty, f.CompileGlyph(null, 5));
            Assert.Empty(GlyphOutline.Empty.GetPath());
            Assert.True(GlyphOutline.Empty.IsEmpty);
        }

        [Fact]
        public void TruncatedGlyphThrows()
        {
            TrueTypeCompiled f = Font(T.SimpleGlyph(new[] { Square }, false));
            Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[10], 1));
            byte[] good = T.SimpleGlyph(new[] { Square }, false);
            var cut = new byte[good.Length - 6];
            Array.Copy(good, cut, cut.Length);
            Assert.Throws<FormatError>(() => f.CompileGlyph(cut, 1));
        }

        [Fact]
        public void FactoryUsesUnitsPerEmAndFallsBackToTheGivenMatrix()
        {
            byte[] g = T.SimpleGlyph(new[] { Square }, false);
            var map = new Dictionary<int, int> { { 'A', 1 } };
            var f2048 = FontRendererFactory.Create(T.TrueTypeFont(new[] { new byte[0], g }, map, 2048, true), new double[] { 9, 0, 0, 9, 0, 0 }, false);
            Assert.Equal(new[] { 1 / 2048.0, 0, 0, 1 / 2048.0, 0, 0 }, f2048.FontMatrix);
            var f0 = FontRendererFactory.Create(T.TrueTypeFont(new[] { new byte[0], g }, map, 0, false), new double[] { 0.5, 0, 0, 0.5, 0, 0 }, false);
            Assert.Equal(new[] { 0.5, 0, 0, 0.5, 0, 0 }, f0.FontMatrix);
            var fDefault = FontRendererFactory.Create(T.TrueTypeFont(new[] { new byte[0], g }, map, 0, false), null, false);
            Assert.Equal(new[] { 0.000488, 0, 0, 0.000488, 0, 0 }, fDefault.FontMatrix);
            Assert.IsType<TrueTypeCompiled>(f2048);
        }

        [Fact]
        public void LongLocaAndShortLocaGiveTheSameGlyphs()
        {
            byte[] g1 = T.SimpleGlyph(new[] { Square }, false);
            byte[] g2 = T.SimpleGlyph(new[] { new[] { new GPoint(5, 5, true), new GPoint(9, 5, true), new GPoint(9, 9, true) } }, true);
            var map = new Dictionary<int, int> { { 'A', 1 }, { 'B', 2 } };
            foreach (bool longLoca in new[] { false, true })
            {
                var f = FontRendererFactory.Create(T.TrueTypeFont(new[] { new byte[0], g1, g2 }, map, 1000, longLoca), null, false);
                Assert.Equal(3, f.Glyphs.Count);
                Assert.Empty(f.Glyphs[0]);
                Assert.Contains("MoveTo(5, 5) LineTo(9, 5) LineTo(9, 9) LineTo(5, 5)", T.Dump(f.GetPath('B')));
            }
        }

        [Fact]
        public void GetPathCachesPerGlyphAndCharacter()
        {
            byte[] g = T.SimpleGlyph(new[] { Square }, false);
            // 'A' and 'B' share glyph 1.
            var f = FontRendererFactory.Create(T.TrueTypeFont(new[] { new byte[0], g }, new Dictionary<int, int> { { 'A', 1 }, { 'B', 1 } }, 1000, false), null, false);
            Assert.False(f.HasBuiltPath('A'));
            GlyphOutline a = f.GetPath("A");
            Assert.NotNull(a);
            Assert.True(f.HasBuiltPath('A'));
            Assert.Null(f.GetPath("A"));          // already compiled for this character
            GlyphOutline b = f.GetPath("B");      // another character of the same glyph is handed out again
            Assert.Same(a, b);
            Assert.Null(f.GetPath("B"));
            // Unmapped characters use glyph 0, which is empty.
            Assert.True(f.GetPath("Z").IsEmpty);
        }

        [Fact]
        public void CorruptGlyphErrorIsRememberedPerGlyph()
        {
            byte[] bad = new byte[10]; // numberOfContours 0, instruction length beyond the end
            var f = FontRendererFactory.Create(T.TrueTypeFont(new[] { new byte[0], bad }, new Dictionary<int, int> { { 'A', 1 }, { 'B', 1 } }, 1000, false), null, false);
            Assert.Throws<PdfException>(() => f.GetPath("A"));
            Assert.Null(f.GetPath("A"));                                // same glyph and character: pdf.js returns null
            Assert.Throws<PdfException>(() => f.GetPath("B"));         // another character reuses the stored error
        }

        // ---- cmap ----

        private static byte[] Sfnt(byte[] cmap)
        {
            byte[] g = T.SimpleGlyph(new[] { Square }, false);
            var glyf = new MemoryStream();
            var loca = new MemoryStream();
            T.U16(loca, 0);
            for (int i = 0; i < 600; i++) T.U16(loca, 0);
            return T.Sfnt(T.Table("cmap", cmap), T.Table("glyf", g), T.Table("head", T.Head(1000, 0)), T.Table("loca", loca.ToArray()));
        }

        [Fact]
        public void CmapFormat4WithIdRangeOffset()
        {
            var s = new MemoryStream();
            T.U16(s, 4); T.U16(s, 32 + 6); T.U16(s, 0); T.U16(s, 4); T.U16(s, 0); T.U16(s, 0); T.U16(s, 0);
            T.U16(s, 0x43); T.U16(s, 0xffff);   // end
            T.U16(s, 0);                        // pad
            T.U16(s, 0x41); T.U16(s, 0xffff);   // start
            T.U16(s, 3); T.U16(s, 1);           // idDelta
            T.U16(s, 4); T.U16(s, 0);           // idRangeOffset: glyphIdArray starts 4 bytes after this entry
            T.U16(s, 5); T.U16(s, 6); T.U16(s, 7);
            byte[] sf = Sfnt(T.WrapCmap(3, 1, s.ToArray()));
            var f = FontRendererFactory.Create(sf, null, false);
            Assert.Equal(8, CompiledFontLookup(f, 'A'));
            Assert.Equal(9, CompiledFontLookup(f, 'B'));
            Assert.Equal(10, CompiledFontLookup(f, 'C'));
            Assert.Equal(0, CompiledFontLookup(f, 'D'));
            Assert.Equal(0, CompiledFontLookup(f, 0x20));
        }

        private static int CompiledFontLookup(CompiledFont f, int code)
        {
            return CompiledFontAccess.Lookup(f, code);
        }

        [Fact]
        public void CmapFormat12AndSecondSubtableRecord()
        {
            var sub = new MemoryStream();
            T.U16(sub, 12); T.U16(sub, 0); T.U32(sub, 16 + 24); T.U32(sub, 0); T.U32(sub, 2);
            T.U32(sub, 0x41); T.U32(sub, 0x5a); T.U32(sub, 100);     // A..Z -> 100..
            T.U32(sub, 0x1f600); T.U32(sub, 0x1f64f); T.U32(sub, 0x10001); // wraps with & 0xffff
            byte[] subtable = sub.ToArray();
            var cmap = new MemoryStream();
            T.U16(cmap, 0); T.U16(cmap, 2);
            T.U16(cmap, 0); T.U16(cmap, 3); T.U32(cmap, 4 + 16 + 40);   // first record: garbage offset (a format 99 table)
            T.U16(cmap, 3); T.U16(cmap, 10); T.U32(cmap, 20);
            cmap.Write(subtable, 0, subtable.Length);
            T.U16(cmap, 99);
            var f = FontRendererFactory.Create(Sfnt(cmap.ToArray()), null, false);
            Assert.Equal(100, CompiledFontLookup(f, 'A'));
            Assert.Equal(125, CompiledFontLookup(f, 'Z'));
            Assert.Equal(0, CompiledFontLookup(f, 0x5b));
            Assert.Equal(1, CompiledFontLookup(f, 0x1f600));
            Assert.Equal(1 + 0x4f, CompiledFontLookup(f, 0x1f64f));
            // GetPath takes the first code point of a surrogate pair.
            Assert.NotNull(f.GetPath("\uD83D\uDE00")); Assert.True(f.HasBuiltPath(0x1f600));
        }

        [Fact]
        public void UnsupportedCmapFormatThrows()
        {
            var sub = new MemoryStream();
            T.U16(sub, 0); T.U16(sub, 262); T.U16(sub, 0);
            sub.Write(new byte[256], 0, 256);
            var ex = Assert.Throws<FormatError>(() => FontRendererFactory.Create(Sfnt(T.WrapCmap(1, 0, sub.ToArray())), null, false));
            Assert.Contains("unsupported cmap: 0", ex.Message);
        }

        [Fact]
        public void MissingLocaOrTruncatedTableDirectoryThrows()
        {
            byte[] g = T.SimpleGlyph(new[] { Square }, false);
            byte[] noLoca = T.Sfnt(T.Table("glyf", g), T.Table("head", T.Head(1000, 0)));
            Assert.Throws<FormatError>(() => FontRendererFactory.Create(noLoca, null, false));
            Assert.Throws<FormatError>(() => FontRendererFactory.Create(new byte[6], null, false));
        }
    }
}
