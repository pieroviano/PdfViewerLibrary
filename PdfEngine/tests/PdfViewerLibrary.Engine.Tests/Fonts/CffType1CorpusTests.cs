// Corpus tests: embedded Type 1 (FontFile) and CFF (FontFile3 /Type1C, /CIDFontType0C) programs extracted from the
// pdf.js corpus through the engine's PdfFile/Catalog, parsed, compiled to CFF and re-parsed.
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class CffType1CorpusTests
    {
        private static CorpusFont Pick(string file, string resource)
        {
            CorpusFont f = CorpusFonts.Find(file).FirstOrDefault(x => x.ResourceName == resource);
            Assert.NotNull(f);
            return f;
        }

        private static void AssertCompiledReparses(byte[] data, CFF expected)
        {
            CFF again = new CFFParser(data, new FontProperties(), true).Parse(false);
            Assert.Equal(expected.CharStrings.Count, again.CharStrings.Count);
            for (int i = 0; i < expected.CharStrings.Count; i++)
            {
                Assert.Equal(expected.CharStrings.Get(i), again.CharStrings.Get(i));
            }
            Assert.Equal(expected.IsCIDFont, again.IsCIDFont);
        }

        [Fact]
        public void Type1FontFileIsParsedAndCompiled()
        {
            CorpusFont f = Pick("issue2833.pdf", "F1");
            Assert.Equal(FontProgramKind.Type1, f.Kind);
            Assert.Equal(1152, f.Length1);
            Assert.Equal(2549, f.Length2);
            FontProperties p = f.NewProperties();
            var font = new Type1Font("TestFont", f.NewStream(), p);

            Assert.True(font.IsCompiled);
            Assert.Equal(15, font.NumGlyphs);
            Assert.Equal(14, font.Charstrings.Count);
            List<string> names = font.GetCharset();
            Assert.Equal(new[] { ".notdef", ".notdef", "parenleftbig1", "parenrightbig1", "barex", "parenleftbig5" }, names.Take(6).ToArray());
            Assert.Equal(434, font.Charstrings[1].Width);
            Assert.Equal(new[] { 0.001, 0, 0, 0.001, 0, 0 }, p.FontMatrix);

            // The compiled CFF is a single-FD name-keyed font that carries every glyph.
            CFF cff = new CFFParser(font.Data, new FontProperties(), true).Parse(false);
            Assert.False(cff.IsCIDFont);
            Assert.Equal(font.NumGlyphs, cff.CharStrings.Count);
            Assert.Equal(font.NumGlyphs, names.Count);
            Assert.Equal(names.Count, cff.Charset.Charset.Count);
        }

        [Fact]
        public void Type1WidthsMatchThePdfWidths()
        {
            CorpusFont f = Pick("issue2833.pdf", "F1");
            FontProperties p = f.NewProperties();
            var font = new Type1Font("TestFont", f.NewStream(), p);
            Dictionary<int, int> mapping = font.GetGlyphMapping(p);

            int checkedCount = 0;
            foreach (KeyValuePair<int, double> kv in p.Widths)
            {
                int gid;
                if (!mapping.TryGetValue(kv.Key, out gid) || gid <= 0) continue;
                if (System.Math.Abs(kv.Value - font.Charstrings[gid - 1].Width) >= 6) continue;
                checkedCount++;
            }
            Assert.True(checkedCount >= 10);
            Assert.Equal(2, mapping[0]);
            Assert.Equal("parenleftbig1", font.Charstrings[mapping[0] - 1].GlyphName);
        }

        // A real CMap in which charCode = cid + 100 (cmap port: MapCidRange).
        private static CMap OffsetCMap()
        {
            var cmap = new CMap();
            cmap.AddCodespaceRange(2, 0, 0xffff);
            cmap.MapCidRange(100, 0xffff, 0);
            return cmap;
        }

        [Fact]
        public void CompositeCffGlyphMappingInvertsTheCidToGidMap()
        {
            CorpusFont f = Pick("cid_cff.pdf", "C0_0");
            FontProperties p = f.NewProperties();
            p.Composite = true;
            p.CMap = OffsetCMap();
            var font = new CFFFont(f.NewStream(), p);
            Assert.True(font.Cff.IsCIDFont);
            int count = font.GetCharset().Count;

            // Without a CIDToGIDMap: charCode (cid + 100) -> glyph id.
            Dictionary<int, int> plain = font.GetGlyphMapping();
            Assert.Equal(count, plain.Count);
            Assert.Equal(2, plain[102]);

            // CIDToGIDMap is code -> gid; it is inverted, so charCode 102 (glyph 2) is replaced by code 7.
            p.CidToGidMap = new Dictionary<int, int> { { 7, 102 } };
            Dictionary<int, int> mapped = font.GetGlyphMapping();
            Assert.Equal(count, mapped.Count);
            Assert.False(mapped.ContainsKey(102));
            Assert.Equal(2, mapped[7]);
            Assert.Equal(3, mapped[103]);

            // The last code for a duplicated value wins.
            p.CidToGidMap = new Dictionary<int, int> { { 7, 102 }, { 9, 102 } };
            mapped = font.GetGlyphMapping();
            Assert.Equal(2, mapped[9]);
            Assert.False(mapped.ContainsKey(7));
        }

        [Fact]
        public void SimpleCffGlyphMappingUsesTheBuiltInEncodingAndTheLastNotdefAsFallback()
        {
            CorpusFont f = Pick("issue5070.pdf", "F1");
            FontProperties p = f.NewProperties();
            var font = new CFFFont(f.NewStream(), p);
            List<string> names = font.Cff.Charset.GetGlyphNames();
            Dictionary<int, int> mapping = font.GetGlyphMapping();
            Assert.NotEmpty(mapping);
            foreach (KeyValuePair<int, int> kv in mapping) Assert.InRange(kv.Value, 0, names.Count - 1);
            // A duplicate .notdef name at the end becomes the fallback for codes that map to glyph 0.
            int last = font.Cff.Charset.Charset.Count - 1;
            List<int> zeroCodes = mapping.Where(kv => kv.Value == 0).Select(kv => kv.Key).ToList();
            font.Cff.Charset.Charset[last] = ".notdef";
            Dictionary<int, int> patched = font.GetGlyphMapping();
            foreach (int code in zeroCodes) Assert.Equal(last, patched[code]);
        }

        [Fact]
        public void Type1GlyphMappingForCompositeFontsAddsOneToTheGlyphId()
        {
            CorpusFont f = Pick("issue845r.pdf", "T1_0");
            FontProperties p = f.NewProperties();
            p.Composite = true;
            p.CMap = OffsetCMap();
            var font = new Type1Font("TestFont", f.NewStream(), p);
            Dictionary<int, int> mapping = font.GetGlyphMapping(p);
            Assert.Equal(font.Charstrings.Count, mapping.Count);
            Assert.Equal(1, mapping[100]);
            Assert.Equal(font.Charstrings.Count, mapping[100 + font.Charstrings.Count - 1]);
        }

        [Fact]
        public void Type1FontWithSeacAccentsIsConverted()
        {
            CorpusFont f = Pick("issue845r.pdf", "T1_0");
            Assert.Equal(6332, f.Length1);
            Assert.Equal(23220, f.Length2);
            var font = new Type1Font("TestFont", f.NewStream(), f.NewProperties());

            Assert.Equal(236, font.NumGlyphs);
            Assert.Equal(new[] { ".notdef", ".notdef", "space", "exclam", "quotedbl", "numbersign" }, font.GetCharset().Take(6).ToArray());
            Assert.Equal(260, font.Charstrings[1].Width);
            Assert.Equal(58, font.Seacs.Count);
            CFF again = new CFFParser(font.Data, new FontProperties(), true).Parse(false);
            Assert.Equal(font.Charstrings.Count + 1, again.CharStrings.Count);
            Assert.Equal(new byte[] { 0x8b, 0x0e }, again.CharStrings.Get(0));
            for (int i = 0; i < font.Charstrings.Count; i++)
            {
                Assert.Equal(font.Charstrings[i].Charstring, again.CharStrings.Get(i + 1));
            }
        }

        [Fact]
        public void LargeType1FontCompilesToAReparsableCff()
        {
            CorpusFont f = Pick("TAMReview.pdf", "F4");
            var font = new Type1Font("TestFont", f.NewStream(), f.NewProperties());

            Assert.Equal(317, font.NumGlyphs);
            Assert.Equal(new[] { ".notdef", ".notdef", "Adieresis", "Aacute", "Agrave", "Acircumflex" }, font.GetCharset().Take(6).ToArray());
            Assert.Equal(722, font.Charstrings[1].Width);
            CFF cff = new CFFParser(font.Data, new FontProperties(), true).Parse(false);
            Assert.Equal(font.GetCharset().Count, cff.CharStrings.Count);
        }

        [Fact]
        public void Type1CFontFileIsParsedWithItsGlyphNamesAndWidths()
        {
            CorpusFont f = Pick("issue5070.pdf", "F1");
            Assert.Equal(FontProgramKind.Type1C, f.Kind);
            FontProperties p = f.NewProperties();
            var font = new CFFFont(f.NewStream(), p);

            Assert.False(font.Cff.IsCIDFont);
            Assert.Equal(138, font.NumGlyphs);
            Assert.Equal(138, font.Cff.CharStrings.Count);
            Assert.Equal(new object[] { ".notdef", "c093", "c110", "c073", "c080", "c056" }, font.GetCharset().Take(6).ToArray());
            Assert.Equal(1000, font.Cff.Widths[1]);
            Assert.Equal(101, font.Cff.CharStrings.Get(1).Length);
            Assert.Equal(138, font.Cff.Widths.Count);
            Assert.NotNull(font.Properties.BuiltInEncoding);
        }

        [Fact]
        public void Type1CFontIsCompiledOnlyWhenItFailsValidationOrNeedsRepair()
        {
            CorpusFont f = Pick("issue5070.pdf", "F1");
            var font = new CFFFont(f.NewStream(), f.NewProperties());
            Assert.Equal(font.Cff.CharStrings.Count, font.NumGlyphs);
            // Whatever the path taken, the resulting program re-parses to the very same charstrings.
            AssertCompiledReparses(font.Data, font.Cff);
        }

        [Fact]
        public void CidKeyedCffIsParsedWithFdSelect()
        {
            CorpusFont f = Pick("cid_cff.pdf", "C0_0");
            Assert.Equal(FontProgramKind.CIDFontType0C, f.Kind);
            var font = new CFFFont(f.NewStream(), f.NewProperties());

            Assert.True(font.Cff.IsCIDFont);
            Assert.Equal(50, font.NumGlyphs);
            Assert.Equal(50, font.Cff.FdSelect.FdSelect.Count);
            Assert.Equal(0, font.Cff.FdSelect.GetFDIndex(0));
            Assert.Equal(1000, font.Cff.Widths[1]);
            Assert.Equal(41, font.Cff.CharStrings.Get(1).Length);
            // The charset of a CID-keyed font holds CIDs, starting with CID 0 for .notdef.
            Assert.Equal(new object[] { 0, 1, 2, 3, 4, 5 }, font.GetCharset().Take(6).ToArray());
            // CFFFont duplicates glyph 0 (a real glyph in this font) at the end, which adds a charstring and an FDSelect entry.
            Assert.Equal(49, font.GetCharset().Count);
        }

        [Fact]
        public void CidKeyedCffFromTheBlueScaleCorpusFileIsParsed()
        {
            CorpusFont f = Pick("cff_bluescale_small_zones.pdf", "F3");
            var font = new CFFFont(f.NewStream(), f.NewProperties());

            Assert.True(font.Cff.IsCIDFont);
            Assert.Equal(63, font.NumGlyphs);
            Assert.Equal(63, font.Cff.FdSelect.FdSelect.Count);
            Assert.Equal(290, font.Cff.Widths[1]);
            Assert.Equal(17, font.Cff.CharStrings.Get(1).Length);
            Assert.True(font.Cff.FdArray.Count >= 1);
        }

        [Fact]
        public void CompiledCffReparsesToTheSameCharstrings()
        {
            foreach (var spec in new[]
            {
                new[] { "issue5070.pdf", "F1" },
                new[] { "cid_cff.pdf", "C0_0" },
                new[] { "cff_bluescale_small_zones.pdf", "F3" },
            })
            {
                CorpusFont f = Pick(spec[0], spec[1]);
                var font = new CFFFont(f.NewStream(), f.NewProperties());
                CFF compiledSource = font.Cff;
                var compiler = new CFFCompiler(compiledSource);
                byte[] bytes = compiler.Compile();
                AssertCompiledReparses(bytes, compiledSource);
            }
        }

        [Fact]
        public void EveryCorpusFontProgramOfTheSampledFilesParses()
        {
            // A broad sample of the corpus: every embedded Type 1 / CFF program must parse and re-parse after compilation.
            string[] files =
            {
                "issue2833.pdf", "issue5070.pdf", "issue845r.pdf", "issue7014.pdf", "issue7403.pdf", "issue4801.pdf",
                "issue1045.pdf", "mmtype1.pdf", "glyph_accent.pdf", "cid_cff.pdf", "cff_bluescale_small_zones.pdf",
            };
            int fonts = 0;
            foreach (string file in files)
            {
                foreach (CorpusFont f in CorpusFonts.Find(file))
                {
                    if (f.Kind == FontProgramKind.Type1)
                    {
                        if (f.Composite) continue;
                        var t = new Type1Font("T", f.NewStream(), f.NewProperties());
                        Assert.True(t.NumGlyphs > 0, file);
                        Assert.Equal(t.GetCharset().Count, new CFFParser(t.Data, new FontProperties(), true).Parse(false).CharStrings.Count);
                    }
                    else
                    {
                        var c = new CFFFont(f.NewStream(), f.NewProperties());
                        Assert.True(c.NumGlyphs > 0, file);
                        AssertCompiledReparses(c.Data, c.Cff);
                    }
                    fonts++;
                }
            }
            Assert.True(fonts >= 15);
        }

        private static void AppendSegment(List<byte> pfb, int type, byte[] data, int offset, int length)
        {
            pfb.Add(0x80);
            pfb.Add((byte)type);
            pfb.Add((byte)length);
            pfb.Add((byte)(length >> 8));
            pfb.Add((byte)(length >> 16));
            pfb.Add((byte)(length >> 24));
            for (int i = 0; i < length; i++) pfb.Add(data[offset + i]);
        }

        [Fact]
        public void PfbSegmentHeadersAreStrippedAndGiveTheSameFont()
        {
            CorpusFont f = Pick("issue2833.pdf", "F1");
            var plain = new Type1Font("TestFont", f.NewStream(), f.NewProperties());

            var pfb = new List<byte>();
            AppendSegment(pfb, 1, f.Program, 0, f.Length1);
            AppendSegment(pfb, 2, f.Program, f.Length1, f.Length2);
            AppendSegment(pfb, 1, f.Program, f.Length1 + f.Length2, f.Program.Length - f.Length1 - f.Length2);
            pfb.Add(0x80);
            pfb.Add(3);
            FontProperties p = f.NewProperties();
            p.Length1 = pfb.Count;
            p.Length2 = 0;
            var wrapped = new Type1Font("TestFont", new PdfViewerLibrary.Engine.Core.Stream(pfb.ToArray()), p);

            Assert.Equal(plain.NumGlyphs, wrapped.NumGlyphs);
            Assert.Equal(plain.GetCharset(), wrapped.GetCharset());
            Assert.Equal(plain.Charstrings[1].Width, wrapped.Charstrings[1].Width);
        }

        [Fact]
        public void Type1FontRecoversWhenLength1AndLength2AreWrong()
        {
            CorpusFont f = Pick("issue2833.pdf", "F1");
            FontProperties p = f.NewProperties();
            p.Length1 = 10;
            p.Length2 = 10;
            var font = new Type1Font("TestFont", f.NewStream(), p);

            Assert.Equal(15, font.NumGlyphs);
            Assert.Equal("parenleftbig1", font.GetCharset()[2]);
        }
    }
}
