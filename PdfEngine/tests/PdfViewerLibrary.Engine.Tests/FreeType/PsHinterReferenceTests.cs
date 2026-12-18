// Differential tests of the PsHinter port against FreeType 2.4.3 (see Reference/pshinter): hinted and unhinted outlines of
// the embedded Type 1 and CFF fonts of the pdf.js corpus, compared bit for bit through hashes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.PsHinter;
using Xunit;
using Xunit.Abstractions;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class PsHinterReferenceTests
    {
        private static readonly int[] Ppems = { 8, 11, 16, 24, 40, 72 };
        private static readonly string[] Modes = { "normal", "light", "mono", "nohint", "noscale" };
        private const int MaxGlyphs = 100;

        private readonly ITestOutputHelper _output;

        public PsHinterReferenceTests(ITestOutputHelper output)
        {
            _output = output;
        }

        public static IEnumerable<object[]> FontNames()
        {
            foreach (string line in PsHinterReference.Faces) yield return new object[] { line.Split('|')[0] };
        }

        private static readonly Dictionary<string, byte[]> FontCache = new Dictionary<string, byte[]>();

        /// <summary>Extracts a font program named "&lt;pdf name&gt;_&lt;object number&gt;.&lt;ext&gt;" from the corpus.</summary>
        internal static byte[] LoadFont(string name)
        {
            lock (FontCache)
            {
                byte[] cached;
                if (FontCache.TryGetValue(name, out cached)) return cached;

                string stem = Path.GetFileNameWithoutExtension(name);
                int us = stem.LastIndexOf('_');
                int obj = int.Parse(stem.Substring(us + 1), CultureInfo.InvariantCulture);
                var file = PdfFile.Open(Corpus.ReadPdf(stem.Substring(0, us) + ".pdf"));
                XRefEntry e = file.Xref.GetEntry(obj);
                var d = (Dict)file.Xref.Fetch(Ref.Get(obj, e.Gen));
                string key = name.EndsWith(".pfa", StringComparison.Ordinal) ? "FontFile" : "FontFile3";
                var s = (BaseStream)file.Xref.FetchIfRef(d.GetRaw(key));
                byte[] bytes = s.GetBytes();
                FontCache[name] = bytes;
                return bytes;
            }
        }

        internal static PsFace Open(string name, PsHinterModule module, out int error)
        {
            byte[] data = LoadFont(name);
            bool type1 = data.Length > 1 && (data[0] == 0x80 || data[0] == (byte)'%');
            return type1 ? PsFace.OpenType1(data, module, out error) : PsFace.OpenCff(data, module, out error);
        }

        private sealed class Fnv
        {
            public ulong H = 1469598103934665603UL;

            public void Int(int v)
            {
                uint x = unchecked((uint)v);
                for (int i = 0; i < 4; i++)
                {
                    H ^= (x >> (8 * i)) & 0xFF;
                    H = unchecked(H * 1099511628211UL);
                }
            }
        }

        private static ulong GlyphHash(PsGlyph g, int err)
        {
            var f = new Fnv();
            f.Int(err);
            if (err == 0)
            {
                FtOutline o = g.Outline;
                f.Int(o.Flags);
                f.Int(o.NPoints);
                f.Int(o.NContours);
                for (int i = 0; i < o.NPoints; i++) { f.Int(o.Points[i].X); f.Int(o.Points[i].Y); }
                for (int i = 0; i < o.NPoints; i++) f.Int(o.Tags[i]);
                for (int i = 0; i < o.NContours; i++) f.Int(o.Contours[i]);
                FtGlyphMetrics m = g.Metrics;
                f.Int(m.Width); f.Int(m.Height); f.Int(m.HoriBearingX); f.Int(m.HoriBearingY);
                f.Int(m.HoriAdvance); f.Int(m.VertBearingX); f.Int(m.VertBearingY); f.Int(m.VertAdvance);
                f.Int(g.Advance.X); f.Int(g.Advance.Y); f.Int(g.LinearHoriAdvance); f.Int(g.LinearVertAdvance);
            }
            return f.H;
        }

        private static int FlagsFor(int mode)
        {
            switch (mode)
            {
                case 0: return PsLoadFlags.NoAutohint | PsLoadFlags.TargetNormal;
                case 1: return PsLoadFlags.NoAutohint | PsLoadFlags.TargetLight;
                case 2: return PsLoadFlags.NoAutohint | PsLoadFlags.TargetMono;
                case 3: return PsLoadFlags.NoAutohint | PsLoadFlags.NoHinting;
                default: return PsLoadFlags.NoAutohint | PsLoadFlags.NoScale;
            }
        }

        /// <summary>Runs one font exactly like psh.c: same sizes, modes and glyph order on one module.</summary>
        private static Dictionary<string, string> RunFont(string name, out int tried, out int ok)
        {
            var result = new Dictionary<string, string>();
            tried = 0;
            ok = 0;
            int error;
            PsFace face = Open(name, new PsHinterModule(), out error);
            Assert.Equal(0, error);
            int ng = Math.Min(face.NumGlyphs, MaxGlyphs);

            foreach (int ppem in Ppems)
            {
                Assert.Equal(0, face.SetPixelSizes(ppem, ppem));
                for (int m = 0; m < Modes.Length; m++)
                {
                    if (m == 4 && ppem != Ppems[0]) continue;
                    ulong agg = 1469598103934665603UL;
                    int okCount = 0;
                    for (int g = 0; g < ng; g++)
                    {
                        PsGlyph glyph;
                        int e = face.LoadGlyph(g, FlagsFor(m), out glyph);
                        ulong gh = GlyphHash(glyph, e);
                        if (e == 0) okCount++;
                        agg ^= gh;
                        agg = unchecked(agg * 1099511628211UL);
                        agg ^= (uint)g;
                        agg = unchecked(agg * 1099511628211UL);
                    }
                    tried += ng;
                    ok += okCount;
                    result[ppem + "|" + Modes[m]] = ng + "|" + okCount + "|" + agg.ToString("x16", CultureInfo.InvariantCulture);
                }
            }
            return result;
        }

        [Theory]
        [MemberData(nameof(FontNames))]
        public void FaceInfoMatchesFreeType(string name)
        {
            string expected = null;
            foreach (string line in PsHinterReference.Faces)
                if (line.StartsWith(name + "|", StringComparison.Ordinal)) expected = line.Split('|')[2];

            int error;
            PsFace face = Open(name, new PsHinterModule(), out error);
            if (expected.StartsWith("err ", StringComparison.Ordinal))
            {
                Assert.Null(face);
                Assert.Equal(expected, "err " + error);
                return;
            }
            Assert.Equal(0, error);
            FtFaceInfo i = face.Info;
            string actual = string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4} {5} {6} {7} {8} {9}",
                face.NumGlyphs, i.UnitsPerEM, i.BBox.XMin, i.BBox.YMin, i.BBox.XMax, i.BBox.YMax, i.Ascender, i.Descender,
                i.Height, i.MaxAdvanceWidth);
            Assert.Equal(expected, actual);
        }

        [Theory]
        [MemberData(nameof(FontNames))]
        public void OutlinesMatchFreeTypeBitForBit(string name)
        {
            foreach (string face in PsHinterReference.Faces)
                if (face.StartsWith(name + "|", StringComparison.Ordinal) && face.Contains("|err ")) return;

            int tried, ok;
            Dictionary<string, string> actual = RunFont(name, out tried, out ok);

            int expectedCount = 0;
            var mismatches = new List<string>();
            foreach (string line in PsHinterReference.Aggregates)
            {
                string[] p = line.Split('|');
                if (p[0] != name) continue;
                expectedCount++;
                string key = p[1] + "|" + p[2];
                string value = p[3] + "|" + p[4] + "|" + p[5];
                string got;
                if (!actual.TryGetValue(key, out got) || got != value) mismatches.Add(key + " expected " + value + " got " + got);
            }

            Assert.True(expectedCount > 0);
            Assert.Equal(expectedCount, actual.Count);
            Assert.True(mismatches.Count == 0, name + ": " + mismatches.Count + " of " + expectedCount + " configurations differ: " +
                string.Join("; ", mismatches.GetRange(0, Math.Min(5, mismatches.Count))));
            Assert.True(ok > 0);
        }

        [Fact]
        public void FullDumpsMatchFreeType()
        {
            int compared = 0;
            foreach (string line in PsHinterReference.Dumps)
            {
                string[] halves = line.Split(new[] { " / " }, StringSplitOptions.None);
                string[] tokens = halves[0].Split(' ');
                string[] hd = tokens[0].Split('|');
                string name = hd[0];
                int mode = hd[2] == "normal" ? 0 : 2;
                int gid = int.Parse(hd[3], CultureInfo.InvariantCulture);
                int np = int.Parse(hd[4], CultureInfo.InvariantCulture);
                int nc = int.Parse(hd[5], CultureInfo.InvariantCulture);

                // The recorded glyphs were loaded in the middle of the psh.c sequence: replay it to get the same module state.
                PsFace face = ReplayTo(name, 16, mode, gid);
                PsGlyph glyph;
                Assert.Equal(0, face.LoadGlyph(gid, FlagsFor(mode), out glyph));

                Assert.Equal(np, glyph.Outline.NPoints);
                Assert.Equal(nc, glyph.Outline.NContours);
                Assert.Equal(int.Parse(hd[6], CultureInfo.InvariantCulture), glyph.Metrics.HoriAdvance);
                Assert.Equal(int.Parse(hd[7], CultureInfo.InvariantCulture), glyph.Metrics.Width);
                Assert.Equal(int.Parse(hd[8], CultureInfo.InvariantCulture), glyph.Metrics.HoriBearingX);
                for (int i = 0; i < np; i++)
                {
                    string[] xyt = tokens[i + 1].Split(',');
                    Assert.Equal(int.Parse(xyt[0], CultureInfo.InvariantCulture), glyph.Outline.Points[i].X);
                    Assert.Equal(int.Parse(xyt[1], CultureInfo.InvariantCulture), glyph.Outline.Points[i].Y);
                    Assert.Equal(int.Parse(xyt[2], CultureInfo.InvariantCulture), glyph.Outline.Tags[i]);
                }
                string[] ends = halves.Length > 1 ? halves[1].Trim().Split(' ') : new string[0];
                for (int i = 0; i < nc; i++)
                    Assert.Equal(int.Parse(ends[i], CultureInfo.InvariantCulture), glyph.Outline.Contours[i]);
                compared++;
            }
            Assert.True(compared > 100);
        }

        /// <summary>Replays the psh.c sequence up to (excluding) the dumped glyph so that module state matches.</summary>
        private static PsFace ReplayTo(string name, int ppem, int mode, int gid)
        {
            int error;
            PsFace face = Open(name, new PsHinterModule(), out error);
            Assert.Equal(0, error);
            int ng = Math.Min(face.NumGlyphs, MaxGlyphs);
            foreach (int p in Ppems)
            {
                Assert.Equal(0, face.SetPixelSizes(p, p));
                for (int m = 0; m < Modes.Length; m++)
                {
                    if (m == 4 && p != Ppems[0]) continue;
                    for (int g = 0; g < ng; g++)
                    {
                        if (p == ppem && m == mode && g == gid) return face;
                        PsGlyph glyph;
                        face.LoadGlyph(g, FlagsFor(m), out glyph);
                    }
                }
            }
            return face;
        }

        [Fact]
        public void ReportMatchCounts()
        {
            int fonts = 0, configs = 0, glyphs = 0, loaded = 0;
            foreach (string line in PsHinterReference.Faces)
            {
                string name = line.Split('|')[0];
                if (line.Contains("|err ")) continue;
                int tried, ok;
                RunFont(name, out tried, out ok);
                fonts++;
                glyphs += tried;
                loaded += ok;
            }
            foreach (string line in PsHinterReference.Aggregates) configs++;
            _output.WriteLine("fonts " + fonts + ", configurations " + configs + ", glyph loads " + glyphs + ", successful " + loaded);
            Assert.True(loaded > 10000);
        }
    }
}
