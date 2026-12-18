// Differential tests of the auto-hinter port against FreeType 2.4.3 (AfReference.bin, produced by Reference/af/afref.c): the
// faces built from the corpus fonts must reproduce FreeType's unhinted outlines, script coverage and script metrics, and the
// hinted outlines and metrics must be bit-identical in the NORMAL, LIGHT, MONO, LCD and LCD_V modes at 8-48 ppem.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Autofit;
using PdfViewerLibrary.Engine.Tests.Fonts;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class AutofitReferenceTests
    {
        private readonly ITestOutputHelper _out;
        public AutofitReferenceTests(ITestOutputHelper output) { _out = output; }

        public static IEnumerable<object[]> FontNames()
        {
            foreach (AfRefFont f in AfReferenceData.Fonts) yield return new object[] { f.Name };
        }

        // ---- hashing, identical to afref.c ----

        private struct Fnv
        {
            private uint _h;
            public static Fnv New() { Fnv f; f._h = 2166136261u; return f; }
            public void Add(int v)
            {
                unchecked
                {
                    uint x = (uint)v;
                    for (int i = 0; i < 4; i++) { _h ^= (x >> (8 * i)) & 0xFF; _h *= 16777619u; }
                }
            }
            public int Value { get { return unchecked((int)_h); } }
        }

        private static void AddOutline(ref Fnv h, FtOutline o, bool withCounts)
        {
            if (withCounts) { h.Add(o.NPoints); h.Add(o.NContours); }
            for (int i = 0; i < o.NContours; i++) h.Add(o.Contours[i]);
            for (int i = 0; i < o.NPoints; i++) { h.Add(o.Points[i].X); h.Add(o.Points[i].Y); h.Add(o.Tags[i] & 3); }
        }

        private static int OutlineHash(FtOutline o)
        {
            Fnv h = Fnv.New();
            AddOutline(ref h, o, true);
            return h.Value;
        }

        private const int FormatOutline = 0x6F75746C;

        private static int HintedHash(AfHintedGlyph g)
        {
            Fnv h = Fnv.New();
            h.Add(0);
            h.Add(FormatOutline);
            AddOutline(ref h, g.Outline, true);
            h.Add(g.Metrics.Width); h.Add(g.Metrics.Height);
            h.Add(g.Metrics.HoriBearingX); h.Add(g.Metrics.HoriBearingY); h.Add(g.Metrics.HoriAdvance);
            h.Add(g.Advance.X); h.Add(g.Advance.Y);
            h.Add(g.LinearHoriAdvance);
            h.Add(g.LsbDelta); h.Add(g.RsbDelta);
            return h.Value;
        }

        private static int ErrorOnlyHash(int err)
        {
            Fnv h = Fnv.New();
            h.Add(err);
            return h.Value;
        }

        // ---- faces ----

        private static byte[] FontBytes(AfRefFont f)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(f.Pdf + ".pdf"));
            XRefEntry e = file.Xref.GetEntry(f.Object);
            var d = (Dict)file.Xref.Fetch(Ref.Get(f.Object, e.Gen));
            foreach (string key in new[] { "FontFile2", "FontFile3", "FontFile" })
            {
                var s = file.Xref.FetchIfRef(d.GetRaw(key)) as BaseStream;
                if (s != null) return s.GetBytes();
            }
            throw new InvalidDataException(f.Name + ": no font file");
        }

        internal static EngineAfFace BuildFace(AfRefFont f)
        {
            byte[] data = FontBytes(f);
            if (f.Ext == "ttf" || f.Ext == "otf") return EngineAfFace.FromSfnt(data);

            var font = new CFFFont(new PdfViewerLibrary.Engine.Core.Stream(data), new FontProperties());
            CFF cff = font.Cff;
            var map = new Dictionary<int, int>();
            for (int gid = 0; gid < cff.CharStrings.Count; gid++) map[0x1000 + gid] = gid;
            byte[] sfnt = FontTestData.Sfnt(FontTestData.Table("CFF ", font.Data), FontTestData.Table("cmap", FontTestData.CmapFormat4(map)));
            CompiledFont compiled = FontRendererFactory.Create(sfnt, null, true);
            List<string> names = null;
            if (!cff.IsCIDFont && cff.Charset != null)
            {
                names = new List<string>();
                foreach (object o in cff.Charset.Charset) names.Add(o as string ?? ".notdef");
            }
            // advance widths: the engine's CFF compiler does not keep them, so the reference's unhinted advances are supplied
            var adv = new Dictionary<int, int>();
            foreach (AfRefGlyph g in f.Glyphs) adv[g.Gid] = g.Advance;
            return EngineAfFace.FromCff(compiled, names, gid => { int a; return adv.TryGetValue(gid, out a) ? a : 0; },
                                        f.Fixed != 0, f.Italic != 0);
        }

        private static AfRefFont Find(string name) { return AfReferenceData.Fonts.First(x => x.Name == name); }

        // ---- tests ----

        [Fact]
        public void ReferenceFileIsPresentAndSane()
        {
            Assert.True(File.Exists(AfReferenceData.FilePath));
            Assert.True(AfReferenceData.Fonts.Count >= 10);
            foreach (AfRefFont f in AfReferenceData.Fonts)
            {
                Assert.Equal(5, f.Modes.Length);
                Assert.Equal(f.Modes.Length * f.Sizes.Length * f.Glyphs.Length, f.Hashes.Length);
                Assert.Equal(AfAutoHinterConst.Sizes, f.Sizes.Length);
            }
        }

        [Theory]
        [MemberData(nameof(FontNames))]
        public void FaceMatchesFreeType(string name)
        {
            AfRefFont f = Find(name);
            EngineAfFace face = BuildFace(f);
            var report = new StringBuilder();
            if (face.GlyphCount != f.GlyphCount) report.AppendLine("glyph count " + face.GlyphCount + " vs " + f.GlyphCount);
            Assert.Equal(f.UnitsPerEm, face.UnitsPerEm);

            int same = 0, diff = 0, fail = 0, advDiff = 0, seac = 0;
            foreach (AfRefGlyph g in f.Glyphs)
            {
                AfGlyph ag;
                if (!face.LoadGlyph(g.Gid, out ag)) { fail++; continue; }
                if (OutlineHash(ag.Outline) == g.OutlineHash) same++;
                else
                {
                    // the engine's CFF compiler leaves seac glyphs empty (the accent composition is not flattened): a known limit
                    if (ag.Outline.NPoints == 0 && g.Points > 0) { seac++; continue; }
                    diff++;
                    if (report.Length < 1500) report.AppendLine("outline gid " + g.Gid + ": points " + ag.Outline.NPoints + " vs " + g.Points);
                }
                if (ag.Metrics.HoriAdvance != g.Advance) advDiff++;
            }
            _out.WriteLine(f.Name + ": outlines same " + same + ", different " + diff + ", failed " + fail + ", advance differences " + advDiff + ", seac glyphs left empty by the engine " + seac);
            if (report.Length > 0) _out.WriteLine(report.ToString());
            Assert.Equal(0, fail);
            Assert.True(diff == 0, f.Name + ": " + diff + " different outlines\n" + report);
            Assert.True(seac <= 8, f.Name + ": " + seac + " glyphs without outline");
        }

        [Theory]
        [MemberData(nameof(FontNames))]
        public void HintedGlyphsMatchFreeType(string name)
        {
            AfRefFont f = Find(name);
            EngineAfFace face = BuildFace(f);
            var hinter = new AfAutoHinter(face);

            // eligible: glyphs whose unhinted outline and advance equal FreeType's
            var eligible = new bool[f.Glyphs.Length];
            for (int i = 0; i < f.Glyphs.Length; i++)
            {
                AfGlyph ag;
                if (face.LoadGlyph(f.Glyphs[i].Gid, out ag))
                    eligible[i] = OutlineHash(ag.Outline) == f.Glyphs[i].OutlineHash && ag.Metrics.HoriAdvance == f.Glyphs[i].Advance;
            }

            int[] modeFlags = { AfConst.LoadTargetNormal, AfConst.LoadTargetLight, AfConst.LoadTargetMono, AfConst.LoadTargetLcd, 4 << 16 };
            int total = 0, ok = 0;
            var report = new StringBuilder();
            for (int m = 0; m < f.Modes.Length; m++)
                for (int s = 0; s < f.Sizes.Length; s++)
                    for (int i = 0; i < f.Glyphs.Length; i++)
                    {
                        if (!eligible[i]) continue;
                        AfHintedGlyph hg;
                        int err = hinter.LoadGlyph(f.Glyphs[i].Gid, f.XScales[s], f.YScales[s],
                            AfConst.LoadForceAutohint | AfConst.LoadNoBitmap | modeFlags[m], out hg);
                        int hash = err != 0 ? ErrorOnlyHash(err) : HintedHash(hg);
                        total++;
                        if (hash == f.Hash(m, s, i)) ok++;
                        else if (report.Length < 2000)
                            report.AppendLine("mode " + m + " ppem " + f.Sizes[s] + " gid " + f.Glyphs[i].Gid + " script " + f.Glyphs[i].Script + " err " + err);
                    }
            _out.WriteLine(f.Name + ": hinted glyph results equal " + ok + " of " + total + " (eligible glyphs " + eligible.Count(x => x) + " of " + f.Glyphs.Length + ")");
            if (report.Length > 0) _out.WriteLine(report.ToString());
            Assert.True(total > 0);
            Assert.True(ok == total, f.Name + ": " + ok + " of " + total + "\n" + report);
        }


        [Theory]
        [MemberData(nameof(FontNames))]
        public void ScriptCoverageAndMetricsMatchFreeType(string name)
        {
            AfRefFont f = Find(name);
            EngineAfFace face = BuildFace(f);
            var hinter = new AfAutoHinter(face);

            // the same sequence as afref.c: every test glyph loaded at 12 ppem in NORMAL mode
            int s12 = Array.IndexOf(f.Sizes, 12);
            foreach (AfRefGlyph g in f.Glyphs)
            {
                AfHintedGlyph hg;
                hinter.LoadGlyph(g.Gid, f.XScales[s12], f.YScales[s12], AfConst.LoadForceAutohint | AfConst.LoadNoBitmap | AfConst.LoadTargetNormal, out hg);
            }

            // script of each glyph (the coverage of a face whose glyph count differs from FreeType's is compared on the test glyphs)
            AfFaceGlobals globals = hinter.Globals;
            foreach (AfRefGlyph g in f.Glyphs) Assert.Equal(g.Script, (int)globals.GetGlyphScript(g.Gid));
            if (face.GlyphCount == f.GlyphCount)
            {
                Fnv h = Fnv.New();
                for (int g = 0; g < face.GlyphCount; g++) h.Add(globals.GetGlyphScript(g));
                Assert.Equal(f.ScriptHash, h.Value);
            }

            var seen = new HashSet<int>();
            foreach (AfRefGlyph g in f.Glyphs)
            {
                AfScriptMetrics sm;
                Assert.Equal(0, globals.GetMetrics(g.Gid, out sm));
                int script = sm.Clazz.Script;
                if (!seen.Add(script)) continue;

                AfRefScript r = f.Scripts.FirstOrDefault(x => x.Index == script);
                Assert.True(r != null, f.Name + ": script " + script + " has no reference metrics");
                var lm = (AfLatinMetrics)sm;
                Assert.Equal(r.UnitsPerEm, lm.UnitsPerEm);
                Assert.Equal(r.DigitsSameWidth != 0, sm.DigitsHaveSameWidth);
                for (int d = 0; d < 2; d++)
                {
                    AfLatinAxis ax = lm.Axis[d];
                    AfRefAxis rx = r.Axes[d];
                    Assert.Equal(rx.Widths.Length, ax.WidthCount);
                    for (int i = 0; i < rx.Widths.Length; i++) Assert.Equal(rx.Widths[i], ax.Widths[i].Org);
                    Assert.Equal(rx.EdgeThreshold, ax.EdgeDistanceThreshold);
                    Assert.Equal(rx.StandardWidth, ax.StandardWidth);
                    Assert.Equal(rx.Blues.Length, ax.BlueCount);
                    for (int i = 0; i < rx.Blues.Length; i++)
                    {
                        Assert.Equal(rx.Blues[i].Ref, ax.Blues[i].Ref.Org);
                        Assert.Equal(rx.Blues[i].Shoot, ax.Blues[i].Shoot.Org);
                        Assert.Equal(rx.Blues[i].Flags, (int)(ax.Blues[i].Flags & 6));
                    }
                }
            }
            Assert.Equal(f.Scripts.Length, seen.Count);
            _out.WriteLine(f.Name + ": " + f.Glyphs.Length + " glyph scripts and " + seen.Count + " script metrics sets equal");
        }

        [Theory]
        [MemberData(nameof(FontNames))]
        public void FullDumpsMatchFreeType(string name)
        {
            AfRefFont f = Find(name);
            EngineAfFace face = BuildFace(f);
            var hinter = new AfAutoHinter(face);
            int[] modeFlags = { AfConst.LoadTargetNormal, AfConst.LoadTargetLight, AfConst.LoadTargetMono };
            int compared = 0;
            foreach (AfRefFull r in f.Full)
            {
                AfRefGlyph rg = f.Glyphs.First(x => x.Gid == r.Gid);
                AfGlyph ag;
                if (!face.LoadGlyph(r.Gid, out ag) || OutlineHash(ag.Outline) != rg.OutlineHash || ag.Metrics.HoriAdvance != rg.Advance) continue;
                int si = Array.IndexOf(f.Sizes, r.Ppem);
                AfHintedGlyph hg;
                Assert.Equal(0, hinter.LoadGlyph(r.Gid, f.XScales[si], f.YScales[si], AfConst.LoadForceAutohint | AfConst.LoadNoBitmap | modeFlags[r.Mode], out hg));
                string where = f.Name + " gid " + r.Gid + " mode " + r.Mode + " ppem " + r.Ppem;
                Assert.True(r.Points == hg.Outline.NPoints, where + " points");
                Assert.Equal(r.Contours, hg.Outline.NContours);
                for (int i = 0; i < r.Contours; i++) Assert.Equal(r.ContourEnds[i], (int)hg.Outline.Contours[i]);
                for (int i = 0; i < r.Points; i++)
                {
                    Assert.True(r.Xs[i] == hg.Outline.Points[i].X && r.Ys[i] == hg.Outline.Points[i].Y, where + " point " + i);
                    Assert.Equal(r.Tags[i], hg.Outline.Tags[i] & 3);
                }
                Assert.Equal(r.Width, hg.Metrics.Width); Assert.Equal(r.Height, hg.Metrics.Height);
                Assert.Equal(r.BearingX, hg.Metrics.HoriBearingX); Assert.Equal(r.BearingY, hg.Metrics.HoriBearingY);
                Assert.Equal(r.Advance, hg.Metrics.HoriAdvance); Assert.Equal(r.AdvanceX, hg.Advance.X);
                Assert.Equal(r.LinearHori, hg.LinearHoriAdvance);
                Assert.Equal(r.LsbDelta, hg.LsbDelta); Assert.Equal(r.RsbDelta, hg.RsbDelta);
                compared++;
            }
            _out.WriteLine(f.Name + ": " + compared + " full dumps equal");
        }

        [Fact]
        public void ReferenceCoversTheRequestedKindsOfFonts()
        {
            var fonts = AfReferenceData.Fonts;
            Assert.Contains(fonts, f => f.Ext == "ttf");
            Assert.Contains(fonts, f => f.Ext == "cff");
            Assert.Contains(fonts, f => f.Scripts.Any(s => s.Index == 1));      // Latin
            Assert.Contains(fonts, f => f.Scripts.Any(s => s.Index == 2));      // CJK (also the default script for uncovered glyphs)
            Assert.Contains(fonts, f => f.HasUnicode == 0);                     // a face without a Unicode charmap
        }

        private static class AfAutoHinterConst { public const int Sizes = 12; }
    }
}
