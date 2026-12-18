// Deterministic set of rasterizer inputs shared by the tests and by the C reference harness (Reference/Raster/ref.c):
// real glyph outlines of corpus TrueType, CFF and Type 1 fonts scaled with the FreeType scale computation at many sizes,
// subpixel-shifted origins, outline flag variants, plus seeded synthetic outlines. The cases are serialised to a binary
// file that the C harness renders with the real FreeType 2.4.3 renderers.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Raster;
using PdfViewerLibrary.Engine.Tests.Fonts;

namespace PdfViewerLibrary.Engine.Tests.FreeType.Raster
{
    internal sealed class RasterCase
    {
        public string Name;
        public FtOutline Outline;
        public FtRenderMode Mode;
        public int OriginX, OriginY;
        public bool HasOrigin;
        public bool Dump;
    }

    internal static class RasterCases
    {
        private sealed class SourceGlyph
        {
            public string Name;
            public FtOutline Units;
            public int Upem;
        }

        private static List<RasterCase> cache;

        public static List<RasterCase> All()
        {
            if (cache == null) cache = Build();
            return cache;
        }

        // ---- deterministic random ----

        private sealed class Rng
        {
            private uint s;
            public Rng(uint seed) { s = seed; }
            public uint Next() { s = unchecked(s * 1103515245u + 12345u); return (s >> 8) & 0xFFFFFF; }
            public int Range(int n) { return (int)(Next() % (uint)n); }
        }

        // ---- glyph sources ----

        private static int U16(byte[] d, int o) { return (d[o] << 8) | d[o + 1]; }

        private static void AddTrueType(List<SourceGlyph> list, string pdf, int perFont)
        {
            int fontIndex = 0;
            foreach (byte[] data in TrueTypeCorpusTests.FontFile2(pdf))
            {
                fontIndex++;
                int numTables = U16(data, 4);
                int glyfOff = -1, glyfLen = 0, locaOff = -1, locaLen = 0, headOff = -1;
                for (int i = 0, p = 12; i < numTables; i++, p += 16)
                {
                    string tag = "" + (char)data[p] + (char)data[p + 1] + (char)data[p + 2] + (char)data[p + 3];
                    int off = (data[p + 8] << 24) | (data[p + 9] << 16) | (data[p + 10] << 8) | data[p + 11];
                    int len = (data[p + 12] << 24) | (data[p + 13] << 16) | (data[p + 14] << 8) | data[p + 15];
                    if (tag == "glyf") { glyfOff = off; glyfLen = len; }
                    else if (tag == "loca") { locaOff = off; locaLen = len; }
                    else if (tag == "head") headOff = off;
                }
                if (glyfOff < 0 || locaOff < 0 || headOff < 0) continue;
                int upem = U16(data, headOff + 18);
                var glyf = new byte[glyfLen];
                Array.Copy(data, glyfOff, glyf, 0, Math.Min(glyfLen, data.Length - glyfOff));
                var loca = new byte[locaLen];
                Array.Copy(data, locaOff, loca, 0, locaLen);
                List<byte[]> codes = FontRendererFactory.ParseGlyfTable(glyf, loca, U16(data, headOff + 50) != 0);
                var font = new TrueTypeCompiled(codes, null, new[] { 1.0 / upem, 0, 0, 1.0 / upem, 0, 0 });
                int taken = 0;
                for (int g = 0; g < codes.Count && taken < perFont; g++)
                {
                    if (codes[g] == null || codes[g].Length < 12) continue;
                    FtOutline u;
                    try { u = OutlineConversion.ToFontUnits(font.CompileGlyph(codes[g], g)); }
                    catch (Exception) { continue; }
                    if (u.NPoints < 3 || u.NContours == 0) continue;
                    list.Add(new SourceGlyph { Name = "tt:" + pdf + "#" + fontIndex + ":" + g, Units = u, Upem = upem });
                    taken++;
                }
            }
        }

        private static void AddCff(List<SourceGlyph> list, string pdf, string resource, int perFont)
        {
            CorpusFont f = null;
            foreach (CorpusFont c in CorpusFonts.Find(pdf)) if (c.ResourceName == resource) { f = c; break; }
            if (f == null) return;

            byte[] cffData;
            int glyphCount;
            if (f.Kind == FontProgramKind.Type1)
            {
                var t1 = new Type1Font("TestFont", f.NewStream(), f.NewProperties());
                cffData = t1.Data;
                glyphCount = t1.NumGlyphs;
            }
            else
            {
                var cffFont = new CFFFont(f.NewStream(), f.NewProperties());
                cffData = cffFont.Data;
                glyphCount = cffFont.Cff.CharStrings.Count;
            }
            var map = new Dictionary<int, int>();
            for (int gid = 0; gid < glyphCount; gid++) map[0x1000 + gid] = gid;
            byte[] sfnt = FontTestData.Sfnt(FontTestData.Table("CFF ", cffData), FontTestData.Table("cmap", FontTestData.CmapFormat4(map)));
            CompiledFont font = FontRendererFactory.Create(sfnt, null, true);
            int upem = OutlineConversion.UnitsPerEmFromFontMatrix(font.FontMatrix);

            int taken = 0;
            for (int gid = 1; gid < glyphCount && taken < perFont; gid++)
            {
                GlyphOutline go = font.GetPath(0x1000 + gid);
                if (go == null || go.IsEmpty) continue;
                FtOutline u = OutlineConversion.ToFontUnits(go);
                if (u.NPoints < 3 || u.NContours == 0) continue;
                list.Add(new SourceGlyph { Name = "cff:" + pdf + "/" + resource + ":" + gid, Units = u, Upem = upem });
                taken++;
            }
        }

        public static List<string> CorpusFontSummary()
        {
            var r = new List<string>();
            foreach (SourceGlyph g in Sources()) r.Add(g.Name);
            return r;
        }

        private static List<SourceGlyph> sources;

        private static List<SourceGlyph> Sources()
        {
            if (sources != null) return sources;
            var list = new List<SourceGlyph>();
            AddTrueType(list, "S2.pdf", 20);
            AddTrueType(list, "Test-plusminus.pdf", 16);
            AddTrueType(list, "basicapi.pdf", 16);
            AddTrueType(list, "ThuluthFeatures.pdf", 10);
            AddCff(list, "issue5070.pdf", "F1", 24);
            AddCff(list, "cid_cff.pdf", "C0_0", 12);
            AddCff(list, "cff_bluescale_small_zones.pdf", "F3", 12);
            AddCff(list, "issue2833.pdf", "F1", 14);
            AddCff(list, "issue845r.pdf", "T1_0", 12);
            AddCff(list, "TAMReview.pdf", "F4", 12);
            sources = list;
            return list;
        }

        private static FtOutline ScaleToPpem(FtOutline units, int upem, int ppem)
        {
            var face = new FtFaceInfo { UnitsPerEM = upem };
            FtSizeMetrics m;
            if (FtSize.FT_Set_Char_Size(ref face, ppem * 64, ppem * 64, 72, 72, out m) != FtErr.Ok) throw new InvalidOperationException();
            return OutlineConversion.Scale(units, m.XScale, m.YScale);
        }

        // ---- flags and origins ----

        private static readonly int[] GrayFlags =
        {
            0, 0, 0, FtConst.OutlineEvenOddFill, FtConst.OutlineHighPrecision, FtConst.OutlineEvenOddFill | FtConst.OutlineReverseFill,
        };

        private static readonly int[] MonoFlags =
        {
            0, 0, 0,
            FtConst.OutlineSmartDropouts,
            FtConst.OutlineIncludeStubs,
            FtConst.OutlineIgnoreDropouts,
            FtConst.OutlineSmartDropouts | FtConst.OutlineIncludeStubs,
            FtConst.OutlineHighPrecision,
            FtConst.OutlineSinglePass,
            FtConst.OutlineSmartDropouts | FtConst.OutlineSinglePass,
            FtConst.OutlineHighPrecision | FtConst.OutlineSmartDropouts | FtConst.OutlineIncludeStubs,
        };

        private static readonly int[][] Origins = { new[] { 0, 0 }, new[] { 19, -37 }, new[] { -45, 61 }, new[] { 32, 32 }, new[] { 63, 1 } };

        private static RasterCase Case(string name, FtOutline o, int extraFlags, FtRenderMode mode, int[] origin)
        {
            FtOutline c = o.Clone();
            c.Flags |= extraFlags;
            var rc = new RasterCase { Name = name, Outline = c, Mode = mode };
            if (origin != null && (origin[0] != 0 || origin[1] != 0))
            {
                rc.HasOrigin = true;
                rc.OriginX = origin[0];
                rc.OriginY = origin[1];
            }
            return rc;
        }

        // ---- synthetic outlines ----

        private static FtOutline Synthetic(Rng rng, int extent, bool valid, int maxContours = 4, int maxSegs = 8)
        {
            var pts = new List<FtVector>();
            var tags = new List<byte>();
            var ends = new List<short>();
            int contours = 1 + rng.Range(maxContours);
            for (int c = 0; c < contours; c++)
            {
                int cx = rng.Range(extent) - extent / 2, cy = rng.Range(extent) - extent / 2;
                int spread = 64 + rng.Range(extent / 2 + 1);
                int segs = 2 + rng.Range(maxSegs);
                int firstPt = pts.Count;
                bool startConic = rng.Range(6) == 0;
                if (startConic)
                {
                    pts.Add(new FtVector(cx + rng.Range(spread) - spread / 2, cy + rng.Range(spread) - spread / 2));
                    tags.Add(FtConst.CurveTagConic);
                }
                else
                {
                    pts.Add(new FtVector(cx + rng.Range(spread) - spread / 2, cy + rng.Range(spread) - spread / 2));
                    tags.Add(FtConst.CurveTagOn);
                }
                for (int s = 0; s < segs; s++)
                {
                    int kind = rng.Range(6);
                    Func<FtVector> p = () => new FtVector(cx + rng.Range(spread) - spread / 2, cy + rng.Range(spread) - spread / 2);
                    if (kind <= 1) { pts.Add(p()); tags.Add(FtConst.CurveTagOn); }
                    else if (kind == 2) { pts.Add(p()); tags.Add(FtConst.CurveTagConic); pts.Add(p()); tags.Add(FtConst.CurveTagOn); }
                    else if (kind == 3) { pts.Add(p()); tags.Add(FtConst.CurveTagConic); pts.Add(p()); tags.Add(FtConst.CurveTagConic); pts.Add(p()); tags.Add(FtConst.CurveTagOn); }
                    else { pts.Add(p()); tags.Add(FtConst.CurveTagCubic); pts.Add(p()); tags.Add(FtConst.CurveTagCubic); pts.Add(p()); tags.Add(FtConst.CurveTagOn); }
                }
                // A contour that starts with a conic control must not end with a cubic control.
                if (valid && startConic && tags[tags.Count - 1] == FtConst.CurveTagCubic) { pts.Add(new FtVector(cx, cy)); tags.Add(FtConst.CurveTagOn); }
                if (!valid && rng.Range(2) == 0) { pts.Add(new FtVector(cx, cy)); tags.Add(FtConst.CurveTagCubic); }
                ends.Add((short)(pts.Count - 1));
            }
            FtOutline o;
            FtOutline.FT_Outline_New(pts.Count, ends.Count, out o);
            pts.CopyTo(o.Points);
            tags.CopyTo(o.Tags);
            ends.CopyTo(o.Contours);
            return o;
        }

        private static FtOutline Poly(int[][] pts, string tags, params int[] ends)
        {
            FtOutline o;
            FtOutline.FT_Outline_New(pts.Length, ends.Length, out o);
            for (int i = 0; i < pts.Length; i++)
            {
                o.Points[i] = new FtVector(pts[i][0], pts[i][1]);
                o.Tags[i] = (byte)(tags[i] == 'o' ? FtConst.CurveTagOn : tags[i] == 'c' ? FtConst.CurveTagConic : FtConst.CurveTagCubic);
            }
            for (int i = 0; i < ends.Length; i++) o.Contours[i] = (short)ends[i];
            return o;
        }

        private static List<RasterCase> Build()
        {
            var cases = new List<RasterCase>();

            // 1. Named, hand-made shapes whose full bitmaps are dumped into the committed reference data.
            // Outer circle (clockwise in TrueType orientation) and inner counter, both from alternating on/conic points.
            FtOutline ring = Poly(new[] { new[] { 320, 0 }, new[] { 640, 0 }, new[] { 640, 320 }, new[] { 640, 640 }, new[] { 320, 640 }, new[] { 0, 640 }, new[] { 0, 320 }, new[] { 0, 0 },
                                          new[] { 320, 160 }, new[] { 160, 160 }, new[] { 160, 320 }, new[] { 160, 480 }, new[] { 320, 480 }, new[] { 480, 480 }, new[] { 480, 320 }, new[] { 480, 160 } },
                "ococococ" + "ococococ", 7, 15);
            FtOutline cubic = Poly(new[] { new[] { 0, 0 }, new[] { 0, 800 }, new[] { 640, -800 }, new[] { 640, 0 }, new[] { 320, 200 } }, "oddoc", 4);
            FtOutline bar = Poly(new[] { new[] { 0, 20 }, new[] { 0, 30 }, new[] { 640, 30 }, new[] { 640, 20 } }, "oooo", 3);
            FtOutline sliver = Poly(new[] { new[] { 0, 0 }, new[] { 640, 640 }, new[] { 650, 640 }, new[] { 10, 0 } }, "oooo", 3);
            FtOutline dot = Poly(new[] { new[] { 10, 10 }, new[] { 10, 40 }, new[] { 40, 40 }, new[] { 40, 10 } }, "oooo", 3);
            FtOutline overlap = Poly(new[] { new[] { 0, 0 }, new[] { 0, 400 }, new[] { 400, 400 }, new[] { 400, 0 }, new[] { 200, 200 }, new[] { 200, 600 }, new[] { 600, 600 }, new[] { 600, 200 } }, "oooooooo", 3, 7);
            FtOutline tri = Poly(new[] { new[] { 5, 3 }, new[] { 330, 700 }, new[] { 701, 51 } }, "ooo", 2);

            Action<string, FtOutline, int, FtRenderMode, int[]> dump = (n, o, f, m, org) =>
            {
                RasterCase c = Case("dump:" + n, o, f, m, org);
                c.Dump = true;
                cases.Add(c);
            };
            int[] org0 = { 0, 0 }, orgS = { 19, -37 };
            dump("ring-gray", ring, 0, FtRenderMode.Normal, orgS);
            dump("ring-mono", ring, 0, FtRenderMode.Mono, orgS);
            dump("ring-lcd", ring, 0, FtRenderMode.Lcd, org0);
            dump("ring-lcdv", ring, 0, FtRenderMode.LcdV, org0);
            dump("cubic-gray", cubic, 0, FtRenderMode.Normal, org0);
            dump("cubic-mono", cubic, 0, FtRenderMode.Mono, org0);
            dump("bar-mono-default", bar, 0, FtRenderMode.Mono, org0);
            dump("bar-mono-smart", bar, FtConst.OutlineSmartDropouts, FtRenderMode.Mono, org0);
            dump("bar-mono-stubs", bar, FtConst.OutlineIncludeStubs, FtRenderMode.Mono, org0);
            dump("bar-mono-smart-stubs", bar, FtConst.OutlineSmartDropouts | FtConst.OutlineIncludeStubs, FtRenderMode.Mono, org0);
            dump("bar-mono-ignore", bar, FtConst.OutlineIgnoreDropouts, FtRenderMode.Mono, org0);
            dump("bar-mono-single", bar, FtConst.OutlineSinglePass, FtRenderMode.Mono, org0);
            dump("bar-gray", bar, 0, FtRenderMode.Normal, org0);
            dump("sliver-mono-shifted", sliver, 0, FtRenderMode.Mono, new[] { 16, -5 });
            dump("sliver-mono-default", sliver, 0, FtRenderMode.Mono, org0);
            dump("sliver-mono-smart", sliver, FtConst.OutlineSmartDropouts, FtRenderMode.Mono, org0);
            dump("sliver-mono-stubs", sliver, FtConst.OutlineIncludeStubs, FtRenderMode.Mono, org0);
            dump("sliver-mono-ignore", sliver, FtConst.OutlineIgnoreDropouts, FtRenderMode.Mono, org0);
            dump("dot-mono-default", dot, 0, FtRenderMode.Mono, org0);
            dump("dot-mono-stubs", dot, FtConst.OutlineIncludeStubs, FtRenderMode.Mono, org0);
            dump("dot-mono-ignore", dot, FtConst.OutlineIgnoreDropouts, FtRenderMode.Mono, org0);
            dump("dot-mono-smart", dot, FtConst.OutlineSmartDropouts, FtRenderMode.Mono, new[] { 20, 20 });
            dump("overlap-gray-nonzero", overlap, 0, FtRenderMode.Normal, org0);
            dump("overlap-gray-evenodd", overlap, FtConst.OutlineEvenOddFill, FtRenderMode.Normal, org0);
            dump("overlap-mono", overlap, 0, FtRenderMode.Mono, org0);
            dump("tri-gray", tri, 0, FtRenderMode.Normal, orgS);
            dump("tri-mono", tri, 0, FtRenderMode.Mono, orgS);

            // 2. Corpus glyphs: sizes x origins x flag variants, gray and mono, LCD on a subset.
            int[] sizes = { 6, 8, 10, 12, 16, 24, 48, 100 };
            var rng = new Rng(20241);
            List<SourceGlyph> srcs = Sources();
            for (int gi = 0; gi < srcs.Count; gi++)
            {
                SourceGlyph g = srcs[gi];
                for (int si = 0; si < sizes.Length; si++)
                {
                    // The large sizes only for some glyphs (they exercise the cell pool overflow and band splitting).
                    if (sizes[si] >= 100 && gi % 4 != 0) continue;
                    FtOutline scaled = ScaleToPpem(g.Units, g.Upem, sizes[si]);
                    string tag = g.Name + "@" + sizes[si];
                    cases.Add(Case(tag + " gray", scaled, GrayFlags[rng.Range(GrayFlags.Length)], FtRenderMode.Normal, Origins[0]));
                    cases.Add(Case(tag + " gray", scaled, GrayFlags[rng.Range(GrayFlags.Length)], FtRenderMode.Normal, Origins[1 + rng.Range(Origins.Length - 1)]));
                    cases.Add(Case(tag + " mono", scaled, MonoFlags[rng.Range(MonoFlags.Length)], FtRenderMode.Mono, Origins[0]));
                    cases.Add(Case(tag + " mono", scaled, MonoFlags[rng.Range(MonoFlags.Length)], FtRenderMode.Mono, Origins[1 + rng.Range(Origins.Length - 1)]));
                    if ((gi + si) % 7 == 0)
                    {
                        cases.Add(Case(tag + " lcd", scaled, 0, FtRenderMode.Lcd, Origins[1 + rng.Range(Origins.Length - 1)]));
                        cases.Add(Case(tag + " lcdv", scaled, 0, FtRenderMode.LcdV, Origins[0]));
                    }
                }
            }

            // 3. Synthetic outlines (random lines, conics, cubics; from tiny to far larger than the cell pool).
            var srng = new Rng(777);
            for (int i = 0; i < 260; i++)
            {
                int extent = (i % 10 == 9) ? 64 * 400 : (i % 10 == 8) ? 64 * 150 : 64 * (4 + srng.Range(40));
                FtOutline o = Synthetic(srng, extent, true);
                int[] origin = Origins[srng.Range(Origins.Length)];
                cases.Add(Case("syn" + i + " gray", o, GrayFlags[srng.Range(GrayFlags.Length)], FtRenderMode.Normal, origin));
                cases.Add(Case("syn" + i + " mono", o, MonoFlags[srng.Range(MonoFlags.Length)], FtRenderMode.Mono, origin));
            }

            // Heavy ones: many contours and segments over hundreds of pixels (cell pool overflow, band splitting).
            for (int i = 0; i < 70; i++)
            {
                FtOutline o = Synthetic(srng, 64 * (100 + srng.Range(400)), true, 8, 24);
                int[] origin = Origins[srng.Range(Origins.Length)];
                cases.Add(Case("heavy" + i + " gray", o, GrayFlags[srng.Range(GrayFlags.Length)], FtRenderMode.Normal, origin));
                cases.Add(Case("heavy" + i + " mono", o, MonoFlags[srng.Range(MonoFlags.Length)], FtRenderMode.Mono, origin));
            }

            // 4. Invalid / degenerate outlines: the error codes and empty results must agree too.
            cases.Add(Case("empty gray", Poly(new int[0][], "", new int[0]), 0, FtRenderMode.Normal, null));
            cases.Add(Case("empty mono", Poly(new int[0][], "", new int[0]), 0, FtRenderMode.Mono, null));
            cases.Add(Case("cubic-start gray", Poly(new[] { new[] { 0, 0 }, new[] { 64, 64 }, new[] { 128, 0 } }, "doo", 2), 0, FtRenderMode.Normal, null));
            cases.Add(Case("cubic-start mono", Poly(new[] { new[] { 0, 0 }, new[] { 64, 64 }, new[] { 128, 0 } }, "doo", 2), 0, FtRenderMode.Mono, null));
            cases.Add(Case("lone-cubic gray", Poly(new[] { new[] { 0, 0 }, new[] { 64, 64 }, new[] { 128, 0 }, new[] { 128, 64 } }, "oodo", 3), 0, FtRenderMode.Normal, null));
            cases.Add(Case("lone-cubic mono", Poly(new[] { new[] { 0, 0 }, new[] { 64, 64 }, new[] { 128, 0 }, new[] { 128, 64 } }, "oodo", 3), 0, FtRenderMode.Mono, null));
            cases.Add(Case("point gray", Poly(new[] { new[] { 32, 32 } }, "o", 0), 0, FtRenderMode.Normal, null));
            cases.Add(Case("point mono", Poly(new[] { new[] { 32, 32 } }, "o", 0), 0, FtRenderMode.Mono, null));
            cases.Add(Case("two-points gray", Poly(new[] { new[] { 0, 0 }, new[] { 640, 640 } }, "oo", 1), 0, FtRenderMode.Normal, null));
            cases.Add(Case("two-points mono", Poly(new[] { new[] { 0, 0 }, new[] { 640, 640 } }, "oo", 1), 0, FtRenderMode.Mono, null));
            for (int i = 0; i < 20; i++)
            {
                FtOutline bad = Synthetic(srng, 64 * 20, false);
                cases.Add(Case("bad" + i + " gray", bad, 0, FtRenderMode.Normal, null));
                cases.Add(Case("bad" + i + " mono", bad, 0, FtRenderMode.Mono, null));
            }

            return cases;
        }

        // ---- binary format read by Reference/Raster/ref.c ----

        public static void Write(string path, List<RasterCase> cases)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(cases.Count);
                foreach (RasterCase c in cases)
                {
                    byte[] name = System.Text.Encoding.ASCII.GetBytes(c.Name);
                    w.Write(name.Length);
                    w.Write(name);
                    w.Write((int)c.Mode);
                    w.Write(c.HasOrigin ? 1 : 0);
                    w.Write(c.OriginX);
                    w.Write(c.OriginY);
                    w.Write(c.Dump ? 1 : 0);
                    w.Write(c.Outline.Flags);
                    w.Write(c.Outline.NPoints);
                    w.Write(c.Outline.NContours);
                    for (int i = 0; i < c.Outline.NPoints; i++) { w.Write(c.Outline.Points[i].X); w.Write(c.Outline.Points[i].Y); }
                    for (int i = 0; i < c.Outline.NPoints; i++) w.Write(c.Outline.Tags[i]);
                    for (int i = 0; i < c.Outline.NContours; i++) w.Write(c.Outline.Contours[i]);
                }
            }
        }

        // FNV-1a over the result, identical to the hash of ref.c.
        public static uint Hash(int error, FtRenderedGlyph g)
        {
            uint h = 2166136261u;
            Action<int> put = v => { for (int i = 0; i < 4; i++) { h ^= (uint)((v >> (8 * i)) & 0xFF); h = unchecked(h * 16777619u); } };
            put(error);
            if (error == 0)
            {
                put(g.Left);
                put(g.Top);
                put(g.Bitmap.Width);
                put(g.Bitmap.Rows);
                put(g.Bitmap.Pitch);
                put(g.Bitmap.PixelMode);
                int n = g.Bitmap.Rows * g.Bitmap.Pitch;
                for (int i = 0; i < n; i++) { h ^= g.Bitmap.Buffer[i]; h = unchecked(h * 16777619u); }
            }
            return h;
        }

        public static int Render(RasterCase c, out FtRenderedGlyph g)
        {
            FtVector? origin = c.HasOrigin ? new FtVector(c.OriginX, c.OriginY) : (FtVector?)null;
            return FtRenderer.Render(c.Outline, c.Mode, origin, out g);
        }
    }
}
