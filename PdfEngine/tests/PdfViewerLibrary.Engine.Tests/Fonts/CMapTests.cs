// Ported from pdf.js test/unit/cmap_spec.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// plus additional tests.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class CMapTests
    {
        private static CMap FromText(string str, string useCMap = null)
        {
            return CMapFactory.Create(new StringStream(str), null, useCMap);
        }

        private static string S(params int[] chars)
        {
            return new string(chars.Select(c => (char)c).ToArray());
        }

        [Fact]
        public void ParsesBeginBfChar()
        {
            var cmap = FromText("2 beginbfchar\n<03> <00>\n<04> <01>\nendbfchar\n");
            Assert.Equal(S(0), cmap.Lookup(0x03));
            Assert.Equal(S(1), cmap.Lookup(0x04));
            Assert.Null(cmap.Lookup(0x05));
        }

        [Fact]
        public void ParsesBeginBfRangeWithRange()
        {
            var cmap = FromText("1 beginbfrange\n<06> <0B> 0\nendbfrange\n");
            Assert.Null(cmap.Lookup(0x05));
            Assert.Equal(S(0), cmap.Lookup(0x06));
            Assert.Equal(S(5), cmap.Lookup(0x0b));
            Assert.Null(cmap.Lookup(0x0c));
        }

        [Fact]
        public void ParsesBeginBfRangeWithArray()
        {
            var cmap = FromText("1 beginbfrange\n<0D> <12> [ 0 1 2 3 4 5 ]\nendbfrange\n");
            Assert.Null(cmap.Lookup(0x0c));
            Assert.Equal(0x00, cmap.Lookup(0x0d));
            Assert.Equal(0x05, cmap.Lookup(0x12));
            Assert.Null(cmap.Lookup(0x13));
        }

        [Fact]
        public void ParsesBeginCidChar()
        {
            var cmap = FromText("1 begincidchar\n<14> 0\nendcidchar\n");
            Assert.Equal(0x00, cmap.Lookup(0x14));
            Assert.Null(cmap.Lookup(0x15));
        }

        [Fact]
        public void ParsesBeginCidRange()
        {
            var cmap = FromText("1 begincidrange\n<0016> <001B>   0\nendcidrange\n");
            Assert.Null(cmap.Lookup(0x15));
            Assert.Equal(0x00, cmap.Lookup(0x16));
            Assert.Equal(0x05, cmap.Lookup(0x1b));
            Assert.Null(cmap.Lookup(0x1c));
        }

        [Fact]
        public void IgnoresRangesOnceTooManyEntriesHaveBeenMapped()
        {
            // 16 overlapping (2^20 - 1)-entry ranges leave 15 entries.
            var sb = new StringBuilder("16 begincidrange\n");
            for (int i = 0; i < 16; i++) sb.Append("<00000000> <000FFFFE> " + i + "\n");
            sb.Append("endcidrange\n" +
                      "1 begincidrange\n<00000000> <0000000F> 100\nendcidrange\n" + // One over budget.
                      "1 begincidrange\n<00000000> <0000000E> 200\nendcidrange\n" + // Fill the budget.
                      "1 begincidrange\n<00000000> <00000000> 300\nendcidrange\n" + // Budget exhausted.
                      "1 begincidchar\n<00100000> 400\nendcidchar\n"); // Not charged to the range budget.
            var cmap = FromText(sb.ToString());
            Assert.Equal(200, cmap.Lookup(0x00000));
            Assert.Equal(214, cmap.Lookup(0x0000e));
            Assert.Equal(15 + 0xf, cmap.Lookup(0x0000f));
            Assert.Equal(15 + 0xffffe, cmap.Lookup(0xffffe));
            Assert.Null(cmap.Lookup(0xfffff));
            Assert.Equal(400, cmap.Lookup(0x100000));
        }

        [Fact]
        public void IgnoresOversizedRangeWithoutAffectingLaterRanges()
        {
            var cmap = FromText("1 begincidrange\n<00000000> <FFFFFFFF> 0\nendcidrange\n" +
                                "1 begincidrange\n<0000> <0001> 5\nendcidrange\n");
            Assert.Equal(5, cmap.Lookup(0x0000));
            Assert.Equal(6, cmap.Lookup(0x0001));
            Assert.Null(cmap.Lookup(0x0002));
        }

        [Fact]
        public void DecodesCodespaceRanges()
        {
            var cmap = FromText("1 begincodespacerange\n<01> <02>\n<00000003> <00000004>\nendcodespacerange\n");
            uint code; int length;
            cmap.ReadCharCode(S(1), 0, out code, out length);
            Assert.Equal(1u, code);
            Assert.Equal(1, length);
            cmap.ReadCharCode(S(0, 0, 0, 3), 0, out code, out length);
            Assert.Equal(3u, code);
            Assert.Equal(4, length);
        }

        [Fact]
        public void Decodes4ByteCodespaceRanges()
        {
            var cmap = FromText("1 begincodespacerange\n<8EA1A1A1> <8EA1FEFE>\nendcodespacerange\n");
            uint code; int length;
            cmap.ReadCharCode(S(0x8e, 0xa1, 0xa1, 0xa1), 0, out code, out length);
            Assert.Equal(0x8ea1a1a1u, code);
            Assert.Equal(4, length);
        }

        [Fact]
        public void ReadCharCodeFallsBackToOneByteZeroAndHonoursOffset()
        {
            var cmap = FromText("1 begincodespacerange\n<0000> <00FF>\nendcodespacerange\n");
            uint code; int length;
            cmap.ReadCharCode(S(9, 0, 0x41), 1, out code, out length);
            Assert.Equal(0x41u, code);
            Assert.Equal(2, length);
            cmap.ReadCharCode(S(0x41), 0, out code, out length); // truncated input reads as 0
            Assert.Equal(0u, code);
            Assert.Equal(1, length);
            cmap.ReadCharCode(S(1, 1), 0, out code, out length); // outside every range
            Assert.Equal(0u, code);
            Assert.Equal(1, length);
            Assert.Equal(2, cmap.GetCharCodeLength(0x41));
            Assert.Equal(1, cmap.GetCharCodeLength(0x1234));
        }

        [Fact]
        public void ReadUseCMap()
        {
            var cmap = FromText("/Adobe-Japan1-1 usecmap\n");
            Assert.NotNull(cmap.UseCMap);
            Assert.False(cmap.BuiltInCMap);
            Assert.Equal(0x20a7, cmap.Size);
            Assert.False(cmap.IsIdentityCMap);
        }

        [Fact]
        public void PrefersOwnMappingsOverInheritedOnes()
        {
            var cmap = CMapFactory.Create(Name.Get("ETenms-B5-H"));
            Assert.Equal(34, cmap.Lookup(0x41));
            Assert.Equal(99, cmap.Lookup(0xa140));
        }

        [Fact]
        public void PrefersEmbeddedMappingsOverInheritedOnes()
        {
            var cmap = FromText("/ETen-B5-H usecmap\n1 begincidchar\n<41> 34\nendcidchar\n");
            Assert.Equal(34, cmap.Lookup(0x41));
            Assert.Equal(99, cmap.Lookup(0xa140));
        }

        [Fact]
        public void UseCMapParameterOverridesEmbeddedOne()
        {
            var cmap = FromText("/ETen-B5-H usecmap\n", "Adobe-Japan1-1");
            Assert.Equal(0x20a7, cmap.Size);
        }

        [Fact]
        public void ParsesCMapName()
        {
            Assert.Equal("Identity-H", FromText("/CMapName /Identity-H def\n").Name);
        }

        [Fact]
        public void ParsesWMode()
        {
            Assert.True(FromText("/WMode 1 def\n").Vertical);
            Assert.False(FromText("/WMode 0 def\n").Vertical);
        }

        [Fact]
        public void LoadsBuiltInCMap()
        {
            var cmap = CMapFactory.Create(Name.Get("Adobe-Japan1-1"));
            Assert.IsType<CMap>(cmap);
            Assert.Null(cmap.UseCMap);
            Assert.True(cmap.BuiltInCMap);
            Assert.Equal(0x20a7, cmap.Size);
            Assert.False(cmap.IsIdentityCMap);
        }

        [Fact]
        public void LoadsBuiltInIdentityCMap()
        {
            var cmap = CMapFactory.Create(Name.Get("Identity-H"));
            Assert.IsType<IdentityCMap>(cmap);
            Assert.False(cmap.Vertical);
            Assert.Equal(0x10000, cmap.Size);
            var ex = Assert.Throws<InvalidOperationException>(() => cmap.IsIdentityCMap);
            Assert.Equal("should not access .isIdentityCMap", ex.Message);
        }

        [Fact]
        public void NonExistentBuiltInCMapThrows()
        {
            var ex = Assert.Throws<PdfException>(() => CMapFactory.Create(Name.Get("null")));
            Assert.Equal("Unknown CMap name: null", ex.Message);
        }

        [Fact]
        public void FetchFailuresPropagate()
        {
            var ex = Assert.Throws<PdfException>(() => CMapFactory.Create(Name.Get("Adobe-Japan1-1"),
                n => { throw new PdfException("Ensure that the `cMapUrl` API parameter is provided."); }));
            Assert.Equal("Ensure that the `cMapUrl` API parameter is provided.", ex.Message);
        }

        [Fact]
        public void UnpackedFetchedDataIsParsedAsText()
        {
            var data = Encoding.ASCII.GetBytes("1 begincidchar\n<41> 7\nendcidchar\n");
            var cmap = CMapFactory.Create(Name.Get("H"), n => new CMapData(data, false));
            Assert.Equal(7, cmap.Lookup(0x41));
            Assert.True(cmap.BuiltInCMap);
        }

        [Fact]
        public void EncodingRequired()
        {
            Assert.Throws<PdfException>(() => CMapFactory.Create(null));
        }

        [Fact]
        public void IdentityStreamIsReplacedByBuiltIn()
        {
            var sb = new StringBuilder("/CMapName /Identity-H def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n1 begincidrange\n<0000> <FFFF> 0\nendcidrange\n");
            var cmap = FromText(sb.ToString());
            Assert.IsType<IdentityCMap>(cmap);
        }

        [Fact]
        public void BfRangeIncrementsAndCarries()
        {
            var cmap = FromText("1 beginbfrange\n<00> <03> <00FE>\nendbfrange\n");
            Assert.Equal(S(0, 0xfe), cmap.Lookup(0));
            Assert.Equal(S(0, 0xff), cmap.Lookup(1));
            Assert.Equal(S(1, 0), cmap.Lookup(2));
            Assert.Equal(S(1, 1), cmap.Lookup(3));
        }

        [Fact]
        public void MalformedEntriesAreSkipped()
        {
            var cmap = FromText("1 begincidchar\n<41> /x\nendcidchar\n1 begincidchar\n<42> 5\nendcidchar\n");
            Assert.Null(cmap.Lookup(0x41));
            Assert.Equal(5, cmap.Lookup(0x42));
        }

        [Fact]
        public void CharCodeOfFindsFirstInsertedCode()
        {
            var cmap = FromText("3 begincidchar\n<41> 7\n<42> 8\n<43> 7\nendcidchar\n");
            Assert.Equal(0x41, cmap.CharCodeOf(7));
            Assert.Equal(0x42, cmap.CharCodeOf(8));
            Assert.Equal(-1, cmap.CharCodeOf(9));
            for (int i = 0; i < 200; i++) Assert.Equal(0x41, cmap.CharCodeOf(7)); // exercises the reverse map
            Assert.Equal(-1, cmap.CharCodeOf(9));
            Assert.Equal(3, cmap.GetMap().Size);
        }

        [Fact]
        public void IdentityCMapBehaviour()
        {
            var cmap = new IdentityCMap(true, 2);
            Assert.True(cmap.Vertical);
            Assert.Equal(0xffff, cmap.Lookup(0xffff));
            Assert.Null(cmap.Lookup(0x10000));
            Assert.True(cmap.Contains(5));
            Assert.False(cmap.Contains(0x10000));
            Assert.Equal(5, cmap.CharCodeOf(5));
            Assert.Equal(-1, cmap.CharCodeOf(0x10000));
            int n = 0;
            cmap.ForEach((k, v) => { Assert.Equal((int)k, v); n++; });
            Assert.Equal(0x10000, n);
            Assert.Throws<InvalidOperationException>(() => cmap.MapOne(1, 1));
            Assert.Throws<InvalidOperationException>(() => cmap.MapCidRange(1, 2, 1));
            Assert.Throws<InvalidOperationException>(() => cmap.GetMap());
        }

        // ---- bundled binary CMaps ----

        private static readonly string[] AllNames = BuiltInCMaps.Names.ToArray();

        [Fact]
        public void EveryBundledResourceIsListedAndViceVersa()
        {
            const string prefix = "PdfViewerLibrary.Engine.Fonts.BCMaps.";
            var res = typeof(CMap).Assembly.GetManifestResourceNames()
                .Where(n => n.StartsWith(prefix) && n.EndsWith(".bcmap"))
                .Select(n => n.Substring(prefix.Length, n.Length - prefix.Length - ".bcmap".Length))
                .OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(168, res.Length);
            Assert.Equal(AllNames.OrderBy(n => n, StringComparer.Ordinal).ToArray(), res);
            Assert.Contains(typeof(CMap).Assembly.GetManifestResourceNames(), n => n == prefix + "LICENSE");
        }

        [Fact]
        public void EveryBundledCMapLoads()
        {
            foreach (var name in AllNames)
            {
                var cmap = CMapFactory.Create(Name.Get(name));
                Assert.True(cmap.BuiltInCMap, name);
                Assert.True(cmap.Size > 0, name);
                Assert.True(cmap.NumCodespaceRanges > 0 || cmap.UseCMap != null, name);
            }
        }

        [Fact]
        public void VerticalFlagFollowsHeader()
        {
            Assert.False(CMapFactory.Create(Name.Get("UniJIS-UCS2-H")).Vertical);
            Assert.True(CMapFactory.Create(Name.Get("UniJIS-UCS2-V")).Vertical);
            Assert.True(CMapFactory.Create(Name.Get("GBK-EUC-V")).Vertical);
        }

        [Fact]
        public void IdentityVIsVertical()
        {
            var cmap = CMapFactory.Create(Name.Get("Identity-V"));
            Assert.True(cmap.Vertical);
            Assert.Equal(0x1234, cmap.Lookup(0x1234));
            uint code; int length;
            cmap.ReadCharCode(S(0x12, 0x34), 0, out code, out length);
            Assert.Equal(0x1234u, code);
            Assert.Equal(2, length);
        }

        [Fact]
        public void UniJisUcs2HKnownMappings()
        {
            var cmap = CMapFactory.Create(Name.Get("UniJIS-UCS2-H"));
            Assert.Equal(34, cmap.Lookup(0x41));     // 'A' (proportional)
            Assert.Equal(843, cmap.Lookup(0x3042));  // HIRAGANA LETTER A
            Assert.Equal(2, cmap.GetCharCodeLength(0x3042));
            uint code; int length;
            cmap.ReadCharCode(S(0x30, 0x42), 0, out code, out length);
            Assert.Equal(0x3042u, code);
            Assert.Equal(2, length);
        }

        [Fact]
        public void AdobeJapan1Ucs2MapsCidToUnicode()
        {
            var cmap = CMapFactory.Create(Name.Get("Adobe-Japan1-UCS2"));
            Assert.Equal(S(0x30, 0x42), cmap.Lookup(843));
            Assert.Equal(S(0x00, 0x41), cmap.Lookup(34));
        }

        [Fact]
        public void GbkEucHKnownMappings()
        {
            var cmap = CMapFactory.Create(Name.Get("GBK-EUC-H"));
            Assert.Equal(7716, cmap.Lookup(0x20));  // half-width space
            Assert.Equal(846, cmap.Lookup(0x41));
            Assert.Equal(847, cmap.Lookup(0x42));
            Assert.Equal(1, cmap.GetCharCodeLength(0x41));
            Assert.Equal(2, cmap.GetCharCodeLength(0xb0a1));
            Assert.True(cmap.Contains(0xa1a1));
        }

        [Fact]
        public void TruncatedBinaryDataThrows()
        {
            var packed = BuiltInCMaps.Fetch("UniJIS-UCS2-H").Data;
            var cut = packed.Take(packed.Length / 2 - 1).ToArray();
            Assert.ThrowsAny<Exception>(() => new BinaryCMapReader().Process(cut, new CMap(true), n => null));
            Assert.Throws<FormatError>(() => new BinaryCMapReader().Process(new byte[] { 0, 0x60 }, new CMap(true), n => null));
        }

        [Fact]
        public void UnknownBinaryTypeThrows()
        {
            Assert.Throws<PdfException>(() => new BinaryCMapReader().Process(new byte[] { 0, 0xC1, 0 }, new CMap(true), n => null));
        }
    }
}
