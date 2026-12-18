// Tests for the GlyphOutline -> FtOutline adapter: synthetic command lists with hand-derived 26.6 values, and real
// glyphs of corpus TrueType (checked against the raw glyf data) and CFF fonts.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.Tests.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class OutlineConversionTests
    {
        private static GlyphCommand Cmd(GlyphCommandType t, params double[] a) { return new GlyphCommand(t, a); }

        private static GlyphOutline Glyph(double upem, params GlyphCommand[] cmds)
        {
            var fm = new[] { 1 / upem, 0, 0, 1 / upem, 0, 0 };
            var list = new List<GlyphCommand> { new GlyphCommand(GlyphCommandType.Transform, (double[])fm.Clone()) };
            list.AddRange(cmds);
            return new GlyphOutline(fm, list);
        }

        private static int[] Flat(FtOutline o)
        {
            var r = new int[o.NPoints * 2];
            for (int i = 0; i < o.NPoints; i++) { r[2 * i] = o.Points[i].X; r[2 * i + 1] = o.Points[i].Y; }
            return r;
        }

        // 12 ppem on a 1000 unit face: x_scale = 50332 (see FtSizeTests); MulFix(1000)=768, MulFix(500)=384, MulFix(200)=154.
        private static FtSizeMetrics Ppem12(int upem)
        {
            var face = new FtFaceInfo { UnitsPerEM = upem };
            FtSizeMetrics m;
            FtSize.FT_Set_Char_Size(ref face, 12 * 64, 12 * 64, 72, 72, out m);
            return m;
        }

        [Fact]
        public void LinesAndACubicBecomeOnAndCubicPoints()
        {
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 0, 0), Cmd(GlyphCommandType.LineTo, 500, 0),
                Cmd(GlyphCommandType.CurveTo, 500, 200, 700, 300, 800, 500),
                Cmd(GlyphCommandType.LineTo, 0, 500), Cmd(GlyphCommandType.ClosePath));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            Assert.Equal(6, u.NPoints);
            Assert.Equal(1, u.NContours);
            Assert.Equal(5, u.Contours[0]);
            Assert.Equal(new[] { 0, 0, 500, 0, 500, 200, 700, 300, 800, 500, 0, 500 }, Flat(u));
            Assert.Equal(new byte[] { 1, 1, 2, 2, 1, 1 }, u.Tags.Take(6).ToArray());
            Assert.Equal(FtConst.OutlineOwner | FtConst.OutlineReverseFill, u.Flags); // counter-clockwise: PostScript orientation

            FtOutline s = OutlineConversion.ToFtOutline(g, Ppem12(1000));
            Assert.Equal(new[] { 0, 0, 384, 0, 384, 154, FtCalc.FT_MulFix(700, 50332), FtCalc.FT_MulFix(300, 50332), FtCalc.FT_MulFix(800, 50332), 384, 0, 384 }, Flat(s));
            Assert.Equal(FtCalc.FT_MulFix(300, 50332), s.Points[3].Y);
            Assert.Equal(u.Tags.Take(6).ToArray(), s.Tags.Take(6).ToArray());
            Assert.Equal(u.Flags, s.Flags);
            Assert.Equal(0, FtOutlineOps.FT_Outline_Decompose(s, new NullFuncs()));
        }

        private sealed class NullFuncs : IFtOutlineFuncs
        {
            public int Shift { get { return 0; } }
            public int Delta { get { return 0; } }
            public int MoveTo(ref FtVector to) { return 0; }
            public int LineTo(ref FtVector to) { return 0; }
            public int ConicTo(ref FtVector c, ref FtVector to) { return 0; }
            public int CubicTo(ref FtVector c1, ref FtVector c2, ref FtVector to) { return 0; }
        }

        [Fact]
        public void QuadraticSegmentsKeepTheirConicControl()
        {
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 0, 0), Cmd(GlyphCommandType.QuadraticCurveTo, 500, 1000, 1000, 0), Cmd(GlyphCommandType.ClosePath));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            Assert.Equal(new[] { 0, 0, 500, 1000, 1000, 0 }, Flat(u));
            Assert.Equal(new byte[] { 1, 0, 1 }, u.Tags.Take(3).ToArray());
            FtOutline s = OutlineConversion.ToFtOutline(g, Ppem12(1000));
            Assert.Equal(new[] { 0, 0, 384, 768, 768, 0 }, Flat(s));
        }

        [Fact]
        public void ImplicitMidpointsWithFractionalCoordinatesAreDroppedAndTheClosingDuplicateToo()
        {
            // pdf.js form of a TrueType contour with consecutive off-curve points (explicit midpoints at 600 and 400).
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 0, 0),
                Cmd(GlyphCommandType.QuadraticCurveTo, 0, 400, 100.5, 500),   // on (100.5,500) = midpoint of controls (0,400),(201,600)
                Cmd(GlyphCommandType.QuadraticCurveTo, 201, 600, 300.5, 500),
                Cmd(GlyphCommandType.QuadraticCurveTo, 400, 400, 400, 200),
                Cmd(GlyphCommandType.LineTo, 0, 0), Cmd(GlyphCommandType.ClosePath));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            // (0,0) on, (0,400) conic, [(100.5,500) dropped], (201,600) conic, [(300.5,500) dropped], (400,400) conic, (400,200) on; closing (0,0) dropped.
            Assert.Equal(new[] { 0, 0, 0, 400, 201, 600, 400, 400, 400, 200 }, Flat(u));
            Assert.Equal(new byte[] { 1, 0, 0, 0, 1 }, u.Tags.Take(5).ToArray());
            Assert.Equal(0, FtOutlineOps.FT_Outline_Decompose(u, new NullFuncs()));
        }

        [Fact]
        public void ContourStartingAtAnImplicitMidpointStartsAtAConicControl()
        {
            // All-off-curve square: pdf.js starts at the midpoint of the last and first control.
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 500.5, 0),
                Cmd(GlyphCommandType.QuadraticCurveTo, 1001, 0, 1001, 500.5),
                Cmd(GlyphCommandType.QuadraticCurveTo, 1001, 1001, 500.5, 1001),
                Cmd(GlyphCommandType.QuadraticCurveTo, 0, 1001, 0, 500.5),
                Cmd(GlyphCommandType.QuadraticCurveTo, 0, 0, 500.5, 0),
                Cmd(GlyphCommandType.ClosePath));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            Assert.Equal(4, u.NPoints);
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, u.Tags.Take(4).ToArray());
            Assert.Equal(new[] { 1001, 0, 1001, 1001, 0, 1001, 0, 0 }, Flat(u));
        }

        [Fact]
        public void MoveToWithoutClosePathEndsTheContourAndEmptyContoursVanish()
        {
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 0, 0), Cmd(GlyphCommandType.LineTo, 100, 0), Cmd(GlyphCommandType.LineTo, 100, 100),
                Cmd(GlyphCommandType.MoveTo, 300, 300), Cmd(GlyphCommandType.ClosePath),
                Cmd(GlyphCommandType.MoveTo, 500, 500), Cmd(GlyphCommandType.LineTo, 600, 500), Cmd(GlyphCommandType.LineTo, 600, 600));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            Assert.Equal(2, u.NContours);
            Assert.Equal(new short[] { 2, 5 }, u.Contours.Take(2).ToArray());
            Assert.Equal(6, u.NPoints);
        }

        [Fact]
        public void NestedTransformsApplyInFontUnitsAndTheFontMatrixIsDropped()
        {
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.Save), Cmd(GlyphCommandType.Transform, 1, 0, 0, 1, 100, 50),
                Cmd(GlyphCommandType.MoveTo, 0, 0), Cmd(GlyphCommandType.LineTo, 10, 0), Cmd(GlyphCommandType.LineTo, 10, 10), Cmd(GlyphCommandType.ClosePath),
                Cmd(GlyphCommandType.Restore),
                Cmd(GlyphCommandType.MoveTo, 0, 0), Cmd(GlyphCommandType.LineTo, 0, 10), Cmd(GlyphCommandType.LineTo, 10, 10), Cmd(GlyphCommandType.ClosePath));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            Assert.Equal(new[] { 100, 50, 110, 50, 110, 60, 0, 0, 0, 10, 10, 10 }, Flat(u));
        }

        [Fact]
        public void FractionalCoordinatesFloorLikeThe16Dot16Builder()
        {
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 0.5, -0.5), Cmd(GlyphCommandType.LineTo, 100.75, 0), Cmd(GlyphCommandType.LineTo, 100.75, 100.25));
            FtOutline u = OutlineConversion.ToFontUnits(g);
            Assert.Equal(new[] { 0, -1, 100, 0, 100, 100 }, Flat(u));
        }

        [Fact]
        public void EmptyGlyphGivesAnEmptyOutlineAndTheFontMatrixGivesUnitsPerEm()
        {
            FtOutline u = OutlineConversion.ToFontUnits(GlyphOutline.Empty);
            Assert.Equal(0, u.NPoints);
            Assert.Equal(0, u.NContours);
            Assert.Equal(1000, OutlineConversion.UnitsPerEmFromFontMatrix(new[] { 0.001, 0, 0, 0.001, 0, 0 }));
            Assert.Equal(2048, OutlineConversion.UnitsPerEmFromFontMatrix(new[] { 1.0 / 2048, 0, 0, 1.0 / 2048, 0, 0 }));
            Assert.Equal(1000, OutlineConversion.UnitsPerEmFromFontMatrix(null));
        }

        [Fact]
        public void CharSizeOverloadMatchesTheMetricsOverload()
        {
            GlyphOutline g = Glyph(1000,
                Cmd(GlyphCommandType.MoveTo, 0, 0), Cmd(GlyphCommandType.LineTo, 1000, 0), Cmd(GlyphCommandType.LineTo, 1000, 700), Cmd(GlyphCommandType.ClosePath));
            Assert.Equal(Flat(OutlineConversion.ToFtOutline(g, Ppem12(1000))), Flat(OutlineConversion.ToFtOutline(g, 1000, 12 * 64, 72)));
            Assert.Equal(new[] { 0, 0, 768, 0, 768, FtCalc.FT_MulFix(700, 50332) }, Flat(OutlineConversion.ToFtOutline(g, 1000, 12 * 64, 72)));
        }

        // ---- corpus TrueType: compare against the raw glyf points ----

        private sealed class RawGlyph
        {
            public int Contours, XMin, YMin, XMax, YMax;
            public int[] End;
            public int[] X, Y;
            public bool[] On;
        }

        private static int U16(byte[] d, int o) { return (d[o] << 8) | d[o + 1]; }
        private static int I16(byte[] d, int o) { return (short)U16(d, o); }

        private static RawGlyph ParseSimple(byte[] g)
        {
            if (g.Length < 10) return null;
            var r = new RawGlyph { Contours = I16(g, 0), XMin = I16(g, 2), YMin = I16(g, 4), XMax = I16(g, 6), YMax = I16(g, 8) };
            if (r.Contours <= 0) return null;
            r.End = new int[r.Contours];
            int p = 10;
            for (int i = 0; i < r.Contours; i++, p += 2) r.End[i] = U16(g, p);
            int n = r.End[r.Contours - 1] + 1;
            p += 2 + U16(g, p);
            var flags = new byte[n];
            for (int i = 0; i < n;)
            {
                byte f = g[p++];
                flags[i++] = f;
                if ((f & 8) != 0)
                {
                    int rep = g[p++];
                    while (rep-- > 0 && i < n) flags[i++] = f;
                }
            }
            r.X = new int[n]; r.Y = new int[n]; r.On = new bool[n];
            int v = 0;
            for (int i = 0; i < n; i++)
            {
                byte f = flags[i];
                if ((f & 2) != 0) { int d = g[p++]; v += (f & 16) != 0 ? d : -d; }
                else if ((f & 16) == 0) { v += I16(g, p); p += 2; }
                r.X[i] = v; r.On[i] = (f & 1) != 0;
            }
            v = 0;
            for (int i = 0; i < n; i++)
            {
                byte f = flags[i];
                if ((f & 4) != 0) { int d = g[p++]; v += (f & 32) != 0 ? d : -d; }
                else if ((f & 32) == 0) { v += I16(g, p); p += 2; }
                r.Y[i] = v;
            }
            return r;
        }

        // Removes on-curve points that sit exactly at the midpoint of their two conic neighbours (implied points).
        private static List<int[]> WithoutMidpoints(List<int[]> pts)
        {
            var r = new List<int[]>();
            for (int i = 0; i < pts.Count; i++)
            {
                int[] p = pts[(i + pts.Count - 1) % pts.Count], q = pts[(i + 1) % pts.Count], c = pts[i];
                if (c[2] == 1 && p[2] == 0 && q[2] == 0 && 2 * c[0] == p[0] + q[0] && 2 * c[1] == p[1] + q[1]) continue;
                r.Add(c);
            }
            return r;
        }

        private static bool SameCycle(List<int[]> a, List<int[]> b)
        {
            a = WithoutMidpoints(a);
            b = WithoutMidpoints(b);
            if (a.Count != b.Count) return false;
            for (int s = 0; s < a.Count; s++)
            {
                bool ok = true;
                for (int i = 0; i < a.Count && ok; i++)
                {
                    int[] p = a[i], q = b[(i + s) % b.Count];
                    ok = p[0] == q[0] && p[1] == q[1] && p[2] == q[2];
                }
                if (ok) return true;
            }
            return false;
        }

        [Theory]
        [InlineData("S2.pdf")]
        [InlineData("Test-plusminus.pdf")]
        [InlineData("basicapi.pdf")]
        public void TrueTypeGlyphsKeepTheirRawPointsAndScaleLikeFreeType(string pdf)
        {
            int glyphs = 0, exact = 0, withConics = 0;
            foreach (byte[] data in TrueTypeCorpusTests.FontFile2(pdf))
            {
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
                FtSizeMetrics m = Ppem12(upem);
                Assert.Equal(12, m.XPpem);
                Assert.Equal(FtCalc.FT_DivFix(768, upem), m.XScale);

                for (int g = 0; g < codes.Count && g < 300; g++)
                {
                    RawGlyph raw = ParseSimple(codes[g]);
                    if (raw == null) continue;
                    bool degenerate = false;
                    for (int c = 0, st = 0; c < raw.Contours; st = raw.End[c] + 1, c++) degenerate |= raw.End[c] - st < 2;
                    if (degenerate) continue; // contours of fewer than 3 points are dropped by the adapter
                    GlyphOutline go = font.CompileGlyph(codes[g], g);
                    FtOutline u = OutlineConversion.ToFontUnits(go);
                    glyphs++;

                    Assert.Equal(raw.Contours, u.NContours);
                    Assert.Equal(u.NPoints - 1, u.Contours[u.NContours - 1]);
                    FtBBox cbox;
                    FtOutlineOps.FT_Outline_Get_CBox(u, out cbox);
                    // The glyf header box covers all points; a conic control may sit on its edge, never outside.
                    Assert.True(cbox.XMin >= raw.XMin && cbox.XMax <= raw.XMax && cbox.YMin >= raw.YMin && cbox.YMax <= raw.YMax, pdf + " glyph " + g);
                    foreach (byte t in u.Tags.Take(u.NPoints)) Assert.True(t == FtConst.CurveTagOn || t == FtConst.CurveTagConic);

                    // Per contour, the cyclic point/tag sequence equals the raw one (up to on-points at exact midpoints, which are
                    // ambiguous in pdf.js' output and kept only when integral).
                    bool same = true;
                    int start = 0, ustart = 0;
                    for (int c = 0; c < raw.Contours && same; c++)
                    {
                        var a = new List<int[]>();
                        for (int i = start; i <= raw.End[c]; i++) a.Add(new[] { raw.X[i], raw.Y[i], raw.On[i] ? 1 : 0 });
                        var b = new List<int[]>();
                        for (int i = ustart; i <= u.Contours[c]; i++) b.Add(new[] { u.Points[i].X, u.Points[i].Y, u.Tags[i] });
                        same = SameCycle(a, b);
                        start = raw.End[c] + 1;
                        ustart = u.Contours[c] + 1;
                    }
                    if (same) exact++;
                    if (u.Tags.Take(u.NPoints).Any(t => t == FtConst.CurveTagConic)) withConics++;

                    // Scaling is FT_MulFix of every coordinate; decomposition of the scaled outline succeeds.
                    FtOutline s = OutlineConversion.ToFtOutline(go, m);
                    for (int i = 0; i < u.NPoints; i++)
                    {
                        Assert.Equal(FtCalc.FT_MulFix(u.Points[i].X, m.XScale), s.Points[i].X);
                        Assert.Equal(FtCalc.FT_MulFix(u.Points[i].Y, m.YScale), s.Points[i].Y);
                    }
                    Assert.Equal(0, FtOutlineOps.FT_Outline_Decompose(s, new NullFuncs()));
                    FtBBox bb;
                    Assert.Equal(0, FtOutlineOps.FT_Outline_Get_BBox(s, out bb));
                    FtBBox sc;
                    FtOutlineOps.FT_Outline_Get_CBox(s, out sc);
                    Assert.True(bb.XMin >= sc.XMin - 1 && bb.XMax <= sc.XMax + 1 && bb.YMin >= sc.YMin - 1 && bb.YMax <= sc.YMax + 1);
                    Assert.Equal(0, s.Flags & FtConst.OutlineReverseFill); // TrueType orientation
                }
            }
            Assert.True(glyphs > 5, pdf + ": glyphs " + glyphs);
            Assert.True(withConics > 0);
            Assert.True(exact >= glyphs * 0.9, pdf + ": exact " + exact + " of " + glyphs);
        }

        // ---- corpus CFF ----

        private static CompiledFont CffCompiled(string file, string resource, out CFF cff)
        {
            CorpusFont f = CorpusFonts.Find(file).First(x => x.ResourceName == resource);
            var font = new CFFFont(f.NewStream(), f.NewProperties());
            cff = font.Cff;
            var map = new Dictionary<int, int>();
            for (int gid = 0; gid < cff.CharStrings.Count; gid++) map[0x1000 + gid] = gid;
            byte[] sfnt = FontTestData.Sfnt(FontTestData.Table("CFF ", font.Data), FontTestData.Table("cmap", FontTestData.CmapFormat4(map)));
            return FontRendererFactory.Create(sfnt, null, true);
        }

        [Fact]
        public void CffGlyphsConvertWithCubicsReverseFillAndExactCounts()
        {
            CFF cff;
            CompiledFont font = CffCompiled("issue5070.pdf", "F1", out cff);
            int upem = OutlineConversion.UnitsPerEmFromFontMatrix(font.FontMatrix);
            Assert.Equal(1000, upem);
            FtSizeMetrics m = Ppem12(upem);
            Assert.Equal(50332, m.XScale);

            int glyphs = 0, cubics = 0, reverse = 0;
            for (int gid = 0; gid < cff.CharStrings.Count && gid < 150; gid++)
            {
                GlyphOutline go = font.GetPath(0x1000 + gid);
                if (go == null || go.IsEmpty) continue;
                int moves = go.Commands.Count(c => c.Type == GlyphCommandType.MoveTo);
                if (moves == 0) continue;
                FtOutline u = OutlineConversion.ToFontUnits(go);
                glyphs++;
                Assert.Equal(moves, u.NContours);

                // Expected point count from the commands: per contour the points of its segments, without trailing
                // on-curve points equal to the start point.
                int expected = 0;
                var contour = new List<double[]>(); // x, y, isOn
                Action flush = () =>
                {
                    int n = contour.Count;
                    while (n >= 2 && contour[n - 1][2] == 1 && contour[n - 1][0] == contour[0][0] && contour[n - 1][1] == contour[0][1]) n--;
                    if (n >= 2) expected += n;
                    contour.Clear();
                };
                foreach (GlyphCommand c in go.Commands)
                {
                    double[] a = c.Args;
                    if (c.Type == GlyphCommandType.MoveTo) { flush(); contour.Add(new[] { a[0], a[1], 1 }); }
                    else if (c.Type == GlyphCommandType.LineTo) contour.Add(new[] { a[0], a[1], 1 });
                    else if (c.Type == GlyphCommandType.CurveTo)
                    {
                        contour.Add(new[] { a[0], a[1], 0 }); contour.Add(new[] { a[2], a[3], 0 }); contour.Add(new[] { a[4], a[5], 1 });
                    }
                    else if (c.Type == GlyphCommandType.ClosePath) flush();
                }
                flush();
                Assert.Equal(expected, u.NPoints);

                // Tags: a cubic control is always followed by a second one and then an on-curve point.
                for (int i = 0; i < u.NPoints; i++)
                {
                    int t = u.Tags[i];
                    Assert.True(t == FtConst.CurveTagOn || t == FtConst.CurveTagCubic);
                    if (t == FtConst.CurveTagCubic && (i == 0 || u.Tags[i - 1] != FtConst.CurveTagCubic))
                    {
                        Assert.Equal(FtConst.CurveTagCubic, u.Tags[i + 1]);
                        // The on-curve point closing a contour back to its start was dropped.
                        if (!u.Contours.Take(u.NContours).Contains((short)(i + 1))) Assert.Equal(FtConst.CurveTagOn, u.Tags[i + 2]);
                        cubics++;
                    }
                }
                if ((u.Flags & FtConst.OutlineReverseFill) != 0) reverse++;

                FtOutline s = OutlineConversion.ToFtOutline(go, m);
                for (int i = 0; i < u.NPoints; i++)
                {
                    Assert.Equal(FtCalc.FT_MulFix(u.Points[i].X, m.XScale), s.Points[i].X);
                    Assert.Equal(FtCalc.FT_MulFix(u.Points[i].Y, m.YScale), s.Points[i].Y);
                }
                FtBBox bb;
                Assert.Equal(0, FtOutlineOps.FT_Outline_Get_BBox(s, out bb));
                Assert.True(bb.XMax >= bb.XMin && bb.YMax >= bb.YMin);
            }
            Assert.True(glyphs > 10, "glyphs " + glyphs);
            Assert.True(cubics > 10, "cubics " + cubics);
            Assert.True(reverse >= glyphs * 0.9, "reverse-fill " + reverse + " of " + glyphs);
        }
    }
}
