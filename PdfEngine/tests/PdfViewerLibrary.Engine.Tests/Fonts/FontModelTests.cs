// Ported from pdf.js test/unit/fonts_spec.js (Font: spaceWidth, charsToGlyphs, vertical glyphs in non-embedded fonts,
// encodeString, format 12 cmap parsing) and extended with checks of the glyph mapping decisions (project pdf.js,
// commit 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class FontModelTests
    {
        private static FontProperties SimpleProps(IToUnicodeMap toUnicode, Dictionary<int, double> widths, double defaultWidth = 1000)
        {
            return new FontProperties
            {
                Type = "Type1",
                Composite = false,
                ToUnicode = toUnicode,
                Differences = new Dictionary<int, string>(),
                DefaultEncoding = new string[0],
                Widths = widths,
                DefaultWidth = defaultWidth,
            };
        }

        #region spaceWidth

        private static Font SpaceFont(object space, Dictionary<int, double> widths, CMap cMap = null)
        {
            var toUnicode = new CharCodeMap();
            toUnicode.Set(6, space);
            FontProperties p = SimpleProps(new ToUnicodeMap(toUnicode), widths);
            p.Type = cMap != null ? "CIDFontType2" : "Type1";
            p.Composite = cMap != null;
            p.CMap = cMap;
            return new Font("Helvetica", null, p);
        }

        [Fact]
        public void SpaceWidth_UsesANumericSpaceEntryInToUnicode()
        {
            Assert.Equal(278, SpaceFont(0x20, new Dictionary<int, double> { { 6, 278 } }).SpaceWidth);
        }

        [Fact]
        public void SpaceWidth_UsesTheCidOfASpaceFoundInToUnicode()
        {
            var cMap = new CMap();
            cMap.MapOne(6, 106);
            Font font = SpaceFont(" ", new Dictionary<int, double> { { 6, 100 }, { 106, 278 } }, cMap);
            Assert.Equal(278, font.SpaceWidth);
        }

        [Fact]
        public void SpaceWidth_FallsBackToTheDefaultWidth()
        {
            Font font = SpaceFont("x", new Dictionary<int, double>());
            Assert.Equal(1000, font.SpaceWidth);
        }

        #endregion

        #region charsToGlyphs

        private static Font VerticalCidFont(bool vertical)
        {
            return new Font("TestFont", null, new FontProperties
            {
                Type = "CIDFontType2",
                Composite = true,
                Vertical = vertical,
                CMap = new IdentityCMap(vertical, 2),
                CidEncoding = vertical ? "Identity-V" : "Identity-H",
                ToUnicode = new IdentityToUnicodeMap(65, 68),
                Differences = new Dictionary<int, string>(),
                DefaultEncoding = new string[0],
                Widths = new Dictionary<int, double> { { 65, 600 }, { 66, 0 }, { 68, 800 } },
                DefaultWidth = 1000,
                Vmetrics = vertical ? new Dictionary<int, double[]> { { 68, new double[] { -800, 175, 700 } } } : new Dictionary<int, double[]>(),
                DefaultVMetrics = vertical ? new double[] { -1200, 500, 900 } : null,
            });
        }

        [Fact]
        public void CharsToGlyphs_UsesHalfTheGlyphWidthForTheDefaultVerticalOrigin()
        {
            Font font = VerticalCidFont(true);
            List<Glyph> glyphs = font.CharsToGlyphs("\0A\0B\0C\0D");

            // Per-glyph widths, zero width, DW fallback and explicit W2.
            Assert.Equal(new[] { new double[] { -1200, 300, 900 }, new double[] { -1200, 0, 900 }, new double[] { -1200, 500, 900 }, new double[] { -800, 175, 700 } },
                glyphs.Select(g => g.VMetric).ToArray());
            Assert.Equal(new double[] { -1200, 500, 900 }, font.DefaultVMetrics);
            Assert.Equal(new[] { 600.0, 0, 1000, 800 }, glyphs.Select(g => g.Width).ToArray());
        }

        [Fact]
        public void CharsToGlyphs_SetsNoVerticalMetricForHorizontalFonts()
        {
            foreach (Glyph glyph in VerticalCidFont(false).CharsToGlyphs("\0A\0B\0C\0D")) Assert.Null(glyph.VMetric);
        }

        [Fact]
        public void CharsToGlyphs_ReadsMultiByteCodesThroughTheCMapAndMarksOnlySingleByteSpaces()
        {
            Font font = VerticalCidFont(false);
            List<Glyph> glyphs = font.CharsToGlyphs("\0A\0 ");
            Assert.Equal(2, glyphs.Count);
            Assert.Equal(65, glyphs[0].OriginalCharCode);
            Assert.False(glyphs[0].IsSpace);
            // The code 0x0020 is two bytes long here: not a single byte space.
            Assert.False(glyphs[1].IsSpace);
            Assert.Equal(new[] { new[] { 0, 2 }, new[] { 2, 4 } }, font.GetCharPositions("\0A\0 "));
        }

        [Fact]
        public void CharsToGlyphs_ReturnsTheCachedListForTheSameString()
        {
            Font font = VerticalCidFont(false);
            Assert.Same(font.CharsToGlyphs("\0A"), font.CharsToGlyphs("\0A"));
        }

        [Fact]
        public void CharsToGlyphs_OfASimpleFontMarksSpacesAndUsesTheDefaultWidth()
        {
            var toUnicode = new CharCodeMap();
            toUnicode.Set(0x20, " ");
            toUnicode.Set(0x41, "A");
            Font font = new Font("Helvetica", null, SimpleProps(new ToUnicodeMap(toUnicode), new Dictionary<int, double> { { 0x41, 667 } }, 250));
            List<Glyph> glyphs = font.CharsToGlyphs("A B");
            Assert.Equal(new[] { "A", " ", "\u0042" }, glyphs.Select(g => g.Unicode).ToArray());
            Assert.Equal(new[] { 667.0, 250, 250 }, glyphs.Select(g => g.Width).ToArray());
            Assert.Equal(new[] { false, true, false }, glyphs.Select(g => g.IsSpace).ToArray());
        }

        #endregion

        #region Vertical glyphs in non-embedded fonts

        private static List<Glyph> GetGlyphs(string cMapName, int[] charCodes, int[] unicodes = null)
        {
            unicodes = unicodes ?? charCodes;
            CMap cMap = CMapFactory.Create(Name.Get(cMapName));
            var toUnicode = new CharCodeMap();
            for (int i = 0; i < charCodes.Length; i++) toUnicode.Set((uint)charCodes[i], ((char)unicodes[i]).ToString());
            FontProperties p = SimpleProps(new ToUnicodeMap(toUnicode), new Dictionary<int, double>());
            p.Type = "CIDFontType0";
            p.Composite = true;
            p.Vertical = cMap.Vertical;
            p.CMap = cMap;
            p.CidEncoding = cMapName;
            p.Vmetrics = new Dictionary<int, double[]>();
            p.DefaultVMetrics = new double[] { -1000, 500, 880 };
            var font = new Font("TestFont", null, p);
            Assert.True(font.MissingFile);
            string chars = string.Concat(charCodes.Select(c => new string(new[] { (char)(c >> 8), (char)(c & 0xff) })));
            return font.CharsToGlyphs(chars);
        }

        [Fact]
        public void VerticalGlyphs_OnlyUseTheVerticalVariantsDefinedByTheCMap()
        {
            List<Glyph> glyphs = GetGlyphs("UniJIS-UTF16-V", new[] { 0x3001, 0xff01, 0x301c, 0x3042 });
            Assert.Equal(new[] { "\ufe11", "\uff01", "\u301c", "\u3042" }, glyphs.Select(g => g.FontChar).ToArray());
            // U+FF01 maps to CID 642 in both UniJIS-UTF16-H and UniJIS-UTF16-V.
            Assert.Equal(new[] { false, false, true, false }, glyphs.Select(g => g.IsRotated).ToArray());
        }

        [Fact]
        public void VerticalGlyphs_HandleAHalfWidthVerticalCMap()
        {
            // UniJIS-UCS2-HW-V directly inherits UniJIS-UCS2-H.
            List<Glyph> glyphs = GetGlyphs("UniJIS-UCS2-HW-V", new[] { 0x301c, 0xff01 });
            Assert.Equal(new[] { "\u301c", "\uff01" }, glyphs.Select(g => g.FontChar).ToArray());
            Assert.Equal(new[] { true, false }, glyphs.Select(g => g.IsRotated).ToArray());
        }

        [Fact]
        public void VerticalGlyphs_UseAllTheVerticalVariantsWithAnIdentityVCMap()
        {
            // Identity-V has no base CMap to compare with.
            List<Glyph> glyphs = GetGlyphs("Identity-V", new[] { 7887, 642, 7894 }, new[] { 0x3001, 0xff01, 0x301c });
            Assert.Equal(new[] { "\ufe11", "\ufe15", "\u301c" }, glyphs.Select(g => g.FontChar).ToArray());
            Assert.Equal(new[] { false, false, true }, glyphs.Select(g => g.IsRotated).ToArray());
        }

        [Fact]
        public void VerticalGlyphs_NoVariantInAHorizontalFont()
        {
            List<Glyph> glyphs = GetGlyphs("UniJIS-UTF16-H", new[] { 0x3001, 0x301c });
            Assert.Equal(new[] { "\u3001", "\u301c" }, glyphs.Select(g => g.FontChar).ToArray());
            Assert.Equal(new[] { false, false }, glyphs.Select(g => g.IsRotated).ToArray());
        }

        [Fact]
        public void VerticalGlyphs_DoNotRotateTheFullwidthMacron()
        {
            List<Glyph> glyphs = GetGlyphs("Identity-V", new[] { 1, 2 }, new[] { 0x30fc, 0xffe3 });
            Assert.Equal(new[] { "\u30fc", "\uffe3" }, glyphs.Select(g => g.FontChar).ToArray());
            Assert.Equal(new[] { true, false }, glyphs.Select(g => g.IsRotated).ToArray());
        }

        #endregion

        #region encodeString

        [Fact]
        public void EncodeString_KeepsTheCharacterAfterUFFFEOrUFFFF()
        {
            IToUnicodeMap toUnicode = new IdentityToUnicodeMap(0, 0x10ffff);
            Assert.Equal(new List<string> { "\u00ffA" }, Font.EncodeString(toUnicode, null, "\uffffA"));
            Assert.Equal(new List<string> { "\u00feB" }, Font.EncodeString(toUnicode, null, "\ufffeB"));
        }

        [Fact]
        public void EncodeString_StillTreatsARealSurrogatePairAsOneCodePoint()
        {
            // U+1F602 is represented by a surrogate pair; the character after it must be kept and the pair not split.
            Assert.Equal(new List<string> { "\u0002C" }, Font.EncodeString(new IdentityToUnicodeMap(0, 0x10ffff), null, "\ud83d\ude02C"));
        }

        [Fact]
        public void EncodeString_AlternatesEncodedAndNonEncodedStrings()
        {
            var map = new CharCodeMap();
            map.Set(1, "A");
            map.Set(2, "B");
            var font = new Font("Helvetica", null, SimpleProps(new ToUnicodeMap(map), new Dictionary<int, double>()));
            Assert.Equal(new List<string> { "\u0001\u0002", "xy", "\u0001" }, font.EncodeString("ABxyA"));
            Assert.Equal(new List<string> { "", "xy" }, font.EncodeString("xy"));
        }

        [Fact]
        public void EncodeString_WritesMultiByteCodesThroughTheCMap()
        {
            var cMap = new CMap();
            cMap.AddCodespaceRange(2, 0, 0xffff);
            var map = new CharCodeMap();
            map.Set(0x0102, "A");
            IToUnicodeMap toUnicode = new ToUnicodeMap(map);
            Assert.Equal(new List<string> { "\u0001\u0002" }, Font.EncodeString(toUnicode, cMap, "A"));
        }

        #endregion

        #region TrueType glyph mapping

        private static Font LoadTrueType(int numGlyphs, byte[] cmapSubtable, int platform, int encoding, byte[][] glyphs = null, Action<FontProperties> configure = null)
        {
            byte[] file = TrueTypeBuilder.Build(numGlyphs, cmapSubtable, platform, encoding, glyphs);
            var p = new FontProperties
            {
                Type = "TrueType",
                Composite = false,
                LoadedName = "font",
                Differences = new Dictionary<int, string>(),
                DefaultEncoding = new string[0],
                HasEncoding = false,
                ItalicAngle = 0,
                FirstChar = 0,
                LastChar = 0xffff,
                CapHeight = 800,
                Ascent = 800,
                Descent = 0,
                ToUnicode = new IdentityToUnicodeMap(0, 0xffff),
                Widths = new Dictionary<int, double>(),
                DefaultWidth = 0,
            };
            if (configure != null) configure(p);
            return new Font("TestFont", new PdfViewerLibrary.Engine.Core.Stream(file), p);
        }

        private static readonly byte[] OnePointGlyph = { 0, 1, 0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0x37, 1, 1, 0 };

        [Fact]
        public void Format12Cmap_PreservesValidSupplementaryMappingsAndTheLastGlyph()
        {
            Font font = LoadTrueType(4,
                TrueTypeBuilder.Format12(new[] { new[] { 0x41L, 0x41, 1 }, new[] { 0x10000L, 0x10001, 2 }, new[] { 0x10ffffL, 0x10ffff, 3 } }),
                3, 1, new[] { new byte[0], OnePointGlyph, OnePointGlyph, OnePointGlyph });

            Assert.Equal(new[] { 0x41, 0x10000, 0x10001, 0x10ffff }, font.ToFontChar.Keys.ToArray());
            // Check glyph IDs after remapping char codes to the private-use area.
            foreach (int[] expected in new[] { new[] { 0x41, 1 }, new[] { 0x10000, 2 }, new[] { 0x10001, 3 }, new[] { 0x10ffff, 3 } })
            {
                int fontChar = (int)font.ToFontChar[expected[0]];
                Assert.Equal(expected[1], font.FontCharToGlyphId[fontChar]);
            }
            Assert.Equal(FontDataFormat.TrueType, font.DataFormat);
        }

        [Fact]
        public void Format12Cmap_DoesNotExpandAGroupSpanningTheWholeRange()
        {
            Font font = LoadTrueType(4, TrueTypeBuilder.Format12(new[] { new[] { 0L, 0xffffffffL, 0 } }), 3, 1,
                new[] { new byte[0], OnePointGlyph, OnePointGlyph, OnePointGlyph });
            // The original parser would expand this group to 2^32 mappings; glyph ids are limited to numGlyphs, and the
            // empty glyph 0 is not mapped.
            Assert.Equal(new[] { 1, 2, 3 }, font.ToFontChar.Keys.ToArray());
            Assert.False(font.MissingFile);
        }

        [Fact]
        public void Format12Cmap_DoesNotTrustAnInflatedLengthOrGroupCount()
        {
            Font font = LoadTrueType(4, TrueTypeBuilder.Format12(new[] { new[] { 0L, 0xffffffffL, 0 } }, 0xffffffffL, 0xffffffffL), 3, 1,
                new[] { new byte[0], OnePointGlyph, OnePointGlyph, OnePointGlyph });
            // The reader is bounded by the bytes that really exist: the real group maps 1..3, later groups are garbage
            // read from the following tables, and the whole thing stays far below the 2^32 declared groups.
            Assert.Equal(new[] { 1, 2, 3 }, font.ToFontChar.Keys.Take(3).ToArray());
            Assert.True(font.ToFontChar.Count < 0x10000);
            Assert.False(font.MissingFile);
        }

        [Fact]
        public void Format12Cmap_BoundsTheTotalMappingsAcrossManyGroups()
        {
            var groups = new List<long[]>();
            for (int i = 0; i < 1024; i++) groups.Add(new[] { 0L, 65534L, 0 });
            Font font = LoadTrueType(65535, TrueTypeBuilder.Format12(groups.ToArray()), 3, 1);
            // No glyph data: every glyph is missing, so nothing is mapped and the font still loads.
            Assert.Empty(font.ToFontChar);
            Assert.False(font.MissingFile);
        }

        [Fact]
        public void Format0Cmap_MapsSingleByteCodesAndGlyphsComeFromTheOriginalProgram()
        {
            // A (1, 0) table: the char code is a single byte and is used directly.
            var table = new byte[262];
            table[6 + 0x41] = 1;
            table[6 + 0x42] = 2;
            var ms = new MemoryStream();
            FontTestData.U16(ms, 0);
            FontTestData.U16(ms, 262);
            FontTestData.U16(ms, 0);
            ms.Write(table, 6, 256);
            Font font = LoadTrueType(3, ms.ToArray(), 1, 0, new[] { new byte[0], OnePointGlyph, OnePointGlyph });

            List<Glyph> glyphs = font.CharsToGlyphs("AB?");
            Assert.Equal(new[] { 1, 2, -1 }, glyphs.Select(g => g.GlyphId).ToArray());
            Assert.Equal(new[] { true, true, false }, glyphs.Select(g => g.IsInFont).ToArray());
            // The private-use font chars stand for the glyphs, the unicode stays the char code.
            Assert.Equal(0xe000, FontHelpersFontChar(glyphs[0]));
            Assert.Equal("A", glyphs[0].Unicode);
            Assert.NotNull(font.GetGlyphOutline(1));
            Assert.Null(font.GetGlyphOutline(99));
        }

        private static int FontHelpersFontChar(Glyph g)
        {
            return char.ConvertToUtf32(g.FontChar, 0);
        }

        [Fact]
        public void TrueType_UsesTheHheaMetricsOfTheFontProgram()
        {
            Font font = LoadTrueType(2, TrueTypeBuilder.Format12(new[] { new[] { 0x41L, 0x41, 1 } }), 3, 1, new[] { new byte[0], OnePointGlyph });
            // hhea ascent 800, descent 0 over unitsPerEm 1000 (the head table of the builder).
            Assert.Equal(0.8, font.Ascent, 10);
            Assert.Equal(0, font.Descent, 10);
        }

        [Fact]
        public void TrueType_WithNoUsableTablesFallsBackToAMissingFile()
        {
            var p = new FontProperties
            {
                Type = "TrueType",
                LoadedName = "font",
                Differences = new Dictionary<int, string>(),
                DefaultEncoding = Encodings.WinAnsiEncoding,
                ToUnicode = new IdentityToUnicodeMap(0, 255),
                Widths = new Dictionary<int, double>(),
            };
            var font = new Font("Garbage", new PdfViewerLibrary.Engine.Core.Stream(new byte[] { 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }), p);
            Assert.True(font.MissingFile);
            Assert.Equal(FontDataFormat.None, font.DataFormat);
            Assert.Null(font.Data);
        }

        #endregion
    }

    /// <summary>Builds minimal TrueType files (port of the loadFont helper of fonts_spec.js).</summary>
    internal static class TrueTypeBuilder
    {
        private static void U16(MemoryStream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }

        private static void U32(MemoryStream s, long v) { U16(s, (int)(v >> 16) & 0xffff); U16(s, (int)v & 0xffff); }

        /// <summary>Groups are [startCharCode, endCharCode, startGlyphId].</summary>
        public static byte[] Format12(long[][] groups, long? length = null, long? nGroups = null)
        {
            var ms = new MemoryStream();
            U16(ms, 12);
            U16(ms, 0);
            U32(ms, length ?? 16 + 12 * groups.Length);
            U32(ms, 0);
            U32(ms, nGroups ?? groups.Length);
            foreach (long[] g in groups)
            {
                U32(ms, g[0]);
                U32(ms, g[1]);
                U32(ms, g[2]);
            }
            return ms.ToArray();
        }

        private static byte[] Pad4(byte[] a)
        {
            int rem = a.Length % 4;
            if (rem == 0) return a;
            var r = new byte[a.Length + 4 - rem];
            Array.Copy(a, r, a.Length);
            return r;
        }

        private static byte[] Table(Action<MemoryStream> write)
        {
            var ms = new MemoryStream();
            write(ms);
            return ms.ToArray();
        }

        public static byte[] Build(int numGlyphs, byte[] cmapSubtable, int platform, int encoding, byte[][] glyphs)
        {
            byte[] head = Table(s =>
            {
                U32(s, 0x00010000); U32(s, 0x00010000); U32(s, 0); U32(s, 0x5f0f3cf5);
                U16(s, 0); U16(s, 1000);
                U32(s, 0); U32(s, 0); U32(s, 0); U32(s, 0);
                U16(s, 0); U16(s, 0); U16(s, 0); U16(s, 0); U16(s, 0); U16(s, 8); U16(s, 0); U16(s, 0); U16(s, 0);
            });
            byte[] maxp = Table(s =>
            {
                U32(s, 0x00010000);
                U16(s, numGlyphs);
                for (int i = 0; i < 13; i++) U16(s, 0);
            });
            byte[] hhea = Table(s =>
            {
                U32(s, 0x00010000);
                U16(s, 800); U16(s, 0); U16(s, 0); U16(s, 500); U16(s, 0); U16(s, 0); U16(s, 500); U16(s, 1);
                for (int i = 0; i < 7; i++) U16(s, 0);
                U16(s, 1);
            });
            byte[] hmtx = Table(s => { U16(s, 500); U16(s, 0); });
            // Without glyphs, repair rebuilds loca/glyf with a fallback glyph.
            byte[] loca = new byte[6];
            byte[] glyf = new byte[4];
            if (glyphs != null)
            {
                int glyphOffset = 0;
                loca = Table(s =>
                {
                    U16(s, 0);
                    foreach (byte[] g in glyphs)
                    {
                        glyphOffset += g.Length;
                        U16(s, glyphOffset / 2);
                    }
                });
                glyf = Table(s => { foreach (byte[] g in glyphs) s.Write(g, 0, g.Length); });
            }
            byte[] post = Table(s =>
            {
                U32(s, 0x00030000); U32(s, 0); U16(s, 0); U16(s, 0);
                for (int i = 0; i < 5; i++) U32(s, 0);
            });
            byte[] cmap = Table(s =>
            {
                U16(s, 0); U16(s, 1); U16(s, platform); U16(s, encoding); U32(s, 12);
                s.Write(cmapSubtable, 0, cmapSubtable.Length);
            });

            var tables = new List<KeyValuePair<string, byte[]>>
            {
                new KeyValuePair<string, byte[]>("cmap", cmap), new KeyValuePair<string, byte[]>("glyf", glyf),
                new KeyValuePair<string, byte[]>("head", head), new KeyValuePair<string, byte[]>("hhea", hhea),
                new KeyValuePair<string, byte[]>("hmtx", hmtx), new KeyValuePair<string, byte[]>("loca", loca),
                new KeyValuePair<string, byte[]>("maxp", maxp), new KeyValuePair<string, byte[]>("post", post),
            };
            int searchRange = 1, entrySelector = 0;
            while (searchRange * 2 <= tables.Count)
            {
                searchRange *= 2;
                entrySelector++;
            }
            searchRange *= 16;
            var file = new MemoryStream();
            U32(file, 0x00010000);
            U16(file, tables.Count);
            U16(file, searchRange);
            U16(file, entrySelector);
            U16(file, tables.Count * 16 - searchRange);
            int offset = 12 + tables.Count * 16;
            var bodies = new List<byte[]>();
            foreach (var t in tables)
            {
                foreach (char c in t.Key) file.WriteByte((byte)c);
                U32(file, 0);
                U32(file, offset);
                U32(file, t.Value.Length);
                byte[] padded = Pad4(t.Value);
                bodies.Add(padded);
                offset += padded.Length;
            }
            foreach (byte[] b in bodies) file.Write(b, 0, b.Length);
            return file.ToArray();
        }
    }
}
