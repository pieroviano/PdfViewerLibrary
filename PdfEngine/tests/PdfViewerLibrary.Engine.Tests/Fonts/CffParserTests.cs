// Ported from pdf.js test/unit/cff_parser_spec.js (CFFParser and CFFCompiler suites)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;
using CoreStream = PdfViewerLibrary.Engine.Core.Stream;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class CffParserTests
    {
        // This example font comes from the CFF spec: http://www.adobe.com/content/dam/Adobe/en/devnet/font/pdfs/5176.CFF.pdf
        internal const string ExampleFont =
            "0100040100010101134142434445462b" +
            "54696d65732d526f6d616e000101011f" +
            "f81b00f81c02f81d03f819041c6f000d" +
            "fb3cfb6efa7cfa1605e911b8f1120003" +
            "01010813183030312e30303754696d65" +
            "7320526f6d616e54696d657300000002" +
            "010102030e0e7d99f92a99fb7695f773" +
            "8b06f79a93fc7c8c077d99f85695f75e" +
            "9908fb6e8cf87393f7108b09a70adf0b" +
            "f78e14";

        internal static byte[] Hex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }

        private CFFParser _parser;
        private CFF _cff;

        public CffParserTests()
        {
            _parser = new CFFParser(new CoreStream(Hex(ExampleFont)), new FontProperties(), true);
            _cff = _parser.Parse();
        }

        private static CFFParser NewParser(byte[] bytes, FontProperties properties = null, bool seac = true)
        {
            return new CFFParser(new CoreStream(bytes), properties ?? new FontProperties(), seac);
        }

        private static byte[] Compile(CFF cff)
        {
            return new CFFCompiler(cff).Compile();
        }

        private static CFFIndex Index(params byte[][] objects)
        {
            var index = new CFFIndex();
            foreach (byte[] o in objects) index.Add(o);
            return index;
        }

        private static List<int> Fill(int count, int value)
        {
            var list = new List<int>();
            for (int i = 0; i < count; i++) list.Add(value);
            return list;
        }

        private static CFFPrivateDict EmptyPrivateDict()
        {
            return new CFFPrivateDict();
        }

        [Fact]
        public void ParsesHeader()
        {
            CFFHeader header = _cff.Header;
            Assert.Equal(1, header.Major);
            Assert.Equal(0, header.Minor);
            Assert.Equal(4, header.HdrSize);
            Assert.Equal(1, header.OffSize);
        }

        [Fact]
        public void ParsesNameIndex()
        {
            Assert.Equal(new[] { "ABCDEF+Times-Roman" }, _cff.Names.ToArray());
        }

        [Fact]
        public void ParsesStringIndex()
        {
            CFFStrings strings = _cff.Strings;
            Assert.Equal(3, strings.Count);
            Assert.Equal(".notdef", strings.Get(0));
            Assert.Equal("001.007", strings.Get(391));
        }

        [Fact]
        public void ParsesTopDict()
        {
            CFFTopDict topDict = _cff.TopDict;
            // 391 version 392 FullName 393 FamilyName 389 Weight 28416 UniqueID -168 -218 1000 898 FontBBox
            // 94 CharStrings 45 102 Private
            Assert.Equal(391, topDict.GetNumber("version"));
            Assert.Equal(392, topDict.GetNumber("FullName"));
            Assert.Equal(393, topDict.GetNumber("FamilyName"));
            Assert.Equal(389, topDict.GetNumber("Weight"));
            Assert.Equal(28416, topDict.GetNumber("UniqueID"));
            Assert.Equal(new double[] { -168, -218, 1000, 898 }, topDict.GetArray("FontBBox"));
            Assert.Equal(94, topDict.GetNumber("CharStrings"));
            Assert.Equal(new double[] { 45, 102 }, topDict.GetArray("Private"));
        }

        [Fact]
        public void ParsesTheExampleFontGlyphsAndWidths()
        {
            Assert.False(_cff.IsCIDFont);
            Assert.Equal(2, _cff.CharStrings.Count);
            Assert.True(_cff.Charset.Predefined);
            Assert.Equal(new[] { ".notdef", "space" }, _cff.Charset.GetGlyphNames().Take(2).ToArray());
            Assert.Equal(250.0, _cff.Widths[0]);
            Assert.Equal(new double[] { 0.001, 0, 0, 0.001, 0, 0 }, new FontProperties().FontMatrix);
        }

        [Fact]
        public void IgnoresAnEmptyFontBBoxWhenAdjustingAscentDescent()
        {
            _cff.TopDict.SetByName("FontBBox", new double[] { 0, 0, 0, 0 });
            byte[] fontDataWithEmptyBBox = Compile(_cff);

            var properties = new FontProperties { Ascent = 800, Descent = -200 };
            NewParser(fontDataWithEmptyBBox, properties).Parse();

            Assert.Equal(800, properties.Ascent);
            Assert.Equal(-200, properties.Descent);
            Assert.False(properties.AscentScaled);
        }

        [Fact]
        public void DoesNotValidateTheCharstringsWhenNotAsked()
        {
            byte[] compiled = Compile(_cff);
            CFF validated = NewParser(compiled).Parse(true);
            CFF notValidated = NewParser(compiled).Parse(false);
            Assert.NotNull(validated.Widths);
            Assert.Null(notValidated.Widths);
            Assert.Null(notValidated.Seacs);
            Assert.Equal(validated.CharStrings.Count, notValidated.CharStrings.Count);
            for (int i = 0; i < validated.CharStrings.Count; i++)
            {
                Assert.Equal(validated.CharStrings.Get(i), notValidated.CharStrings.Get(i));
            }
        }

        [Fact]
        public void RepairsAnEmptyFontBBoxFromFontDescriptorData()
        {
            _cff.TopDict.SetByName("FontBBox", new double[] { 0, 0, 0, 0 });
            byte[] data = Compile(_cff);

            var properties = new FontProperties { Bbox = new double[] { 2974, -300, 64236, 900 } };
            CFF reparsed = NewParser(data, properties).Parse();

            Assert.Equal(new double[] { -1300, -300, 2974, 900 }, reparsed.TopDict.GetArray("FontBBox"));
            Assert.Equal(900, properties.Ascent);
            Assert.Equal(-300, properties.Descent);
            Assert.True(properties.AscentScaled);
        }

        [Fact]
        public void RepairsAFontBBoxWithUnsignedEncodedNegativeCoordinates()
        {
            // [-456, -305, 2158, 989] encoded as unsigned 16-bit values; produced by some Ghostscript-generated CFF fonts.
            _cff.TopDict.SetByName("FontBBox", new double[] { 65080, 65231, 2158, 989 });
            byte[] data = Compile(_cff);

            var properties = new FontProperties { Bbox = new double[] { -456, -305, 2158, 989 } };
            CFF reparsed = NewParser(data, properties).Parse();

            Assert.Equal(new double[] { -456, -305, 2158, 989 }, reparsed.TopDict.GetArray("FontBBox"));
            Assert.Equal(989, properties.Ascent);
            Assert.Equal(-305, properties.Descent);
            Assert.True(properties.AscentScaled);
        }

        [Fact]
        public void DoesNotReplaceARepairableFontBBoxWithAnEmptyDescriptorBBox()
        {
            _cff.TopDict.SetByName("FontBBox", new double[] { 65080, 65231, 2158, 989 });
            byte[] data = Compile(_cff);

            var properties = new FontProperties { Bbox = new double[] { 0, 0, 0, 0 } };
            CFF reparsed = NewParser(data, properties).Parse();

            Assert.Equal(new double[] { -456, -305, 2158, 989 }, reparsed.TopDict.GetArray("FontBBox"));
            Assert.Equal(989, properties.Ascent);
            Assert.Equal(-305, properties.Descent);
            Assert.True(properties.AscentScaled);
        }

        [Fact]
        public void RepairsUnsignedEncodedNegativeFontBBoxWithoutDescriptorData()
        {
            _cff.TopDict.SetByName("FontBBox", new double[] { 65080, 65231, 2158, 989 });
            byte[] data = Compile(_cff);

            var properties = new FontProperties();
            CFF reparsed = NewParser(data, properties).Parse();

            Assert.Equal(new double[] { -456, -305, 2158, 989 }, reparsed.TopDict.GetArray("FontBBox"));
            Assert.Equal(989, properties.Ascent);
            Assert.Equal(-305, properties.Descent);
            Assert.True(properties.AscentScaled);
        }

        [Fact]
        public void PreservesLargePositiveUpperFontBBoxCoordinates()
        {
            _cff.TopDict.SetByName("FontBBox", new double[] { 0, -305, 40000, 989 });
            byte[] data = Compile(_cff);

            var properties = new FontProperties { Bbox = new double[] { 0, -305, 40000, 989 } };
            CFF reparsed = NewParser(data, properties).Parse();

            Assert.Equal(new double[] { 0, -305, 40000, 989 }, reparsed.TopDict.GetArray("FontBBox"));
            Assert.Equal(989, properties.Ascent);
            Assert.Equal(-305, properties.Descent);
            Assert.True(properties.AscentScaled);
        }

        private void MakeCid()
        {
            _cff.IsCIDFont = true;
            _cff.TopDict.SetByName("ROS", new double[] { 0, 0, 0 });
            _cff.TopDict.SetByName("FDSelect", 0);
            _cff.TopDict.SetByName("FDArray", 0);
        }

        [Fact]
        public void RepairsLikelyGhostscriptZeroedFdArrayPrivateDefaults()
        {
            MakeCid();

            var fdDict = new CFFTopDict(_cff.Strings);
            fdDict.SetByName("Private", new double[] { 0, 0 });
            fdDict.PrivateDict = new CFFPrivateDict(_cff.Strings);
            fdDict.PrivateDict.SetByName("BlueScale", 0);
            fdDict.PrivateDict.SetByName("BlueShift", 0);
            fdDict.PrivateDict.SetByName("BlueFuzz", 0);
            fdDict.PrivateDict.SetByName("ExpansionFactor", 0);

            _cff.FdArray = new List<CFFTopDict> { fdDict };
            _cff.FdSelect = new CFFFDSelect(0, Fill(_cff.CharStrings.Count, 0));
            byte[] data = Compile(_cff);

            CFF reparsed = NewParser(data).Parse();
            CFFPrivateDict privateDict = reparsed.FdArray[0].PrivateDict;

            Assert.Equal(0.039625, privateDict.GetNumber("BlueScale"));
            Assert.Equal(7, privateDict.GetNumber("BlueShift"));
            Assert.Equal(1, privateDict.GetNumber("BlueFuzz"));
            Assert.Equal(0.06, privateDict.GetNumber("ExpansionFactor"));
        }

        private double ReparsedBlueScale(double[] blueValues, double blueScale, double[] otherBlues = null)
        {
            _cff.TopDict.PrivateDict = new CFFPrivateDict(_cff.Strings);
            // Zones (deltas): heights are the odd-indexed entries.
            _cff.TopDict.PrivateDict.SetByName("BlueValues", blueValues);
            if (otherBlues != null) _cff.TopDict.PrivateDict.SetByName("OtherBlues", otherBlues);
            _cff.TopDict.PrivateDict.SetByName("BlueScale", blueScale);
            _cff.TopDict.SetByName("Private", new double[] { 0, 0 });
            CFF reparsed = NewParser(Compile(_cff)).Parse();
            return reparsed.TopDict.PrivateDict.GetNumber("BlueScale");
        }

        [Fact]
        public void ClampsATooSmallBlueScaleUpToHalfOverMaxZoneHeight()
        {
            // maxZoneHeight = 20 -> minBlueScale = 0.5 / 20 = 0.025.
            Assert.Equal(0.025, ReparsedBlueScale(new double[] { -20, 20, 530, 20, 220, 20, 30, 20 }, 0.016666999, new double[] { -270, 20 }));
        }

        [Fact]
        public void ClampsATooLargeBlueScaleDownToOneOverMaxZoneHeight()
        {
            // maxZoneHeight = 20 -> maxBlueScale = 1 / 20 = 0.05.
            Assert.Equal(0.05, ReparsedBlueScale(new double[] { -20, 20, 530, 20, 220, 20, 30, 20 }, 0.1));
        }

        [Fact]
        public void PreservesABlueScaleAlreadyInsideTheValidRange()
        {
            Assert.Equal(0.039625, ReparsedBlueScale(new double[] { -20, 20, 530, 20, 220, 20, 30, 20 }, 0.039625));
        }

        [Fact]
        public void PreservesTheDefaultBlueScaleEvenWhenZonesAreVerySmall()
        {
            // Foundry fonts (e.g. Eurostile LT Std Medium, maxZoneHeight 6) ship the default BlueScale of 0.039625 together
            // with small zones; that combination technically violates AFDKO's lower bound but is the rendered intent.
            Assert.Equal(0.039625, ReparsedBlueScale(new double[] { -12, 6, 530, 6 }, 0.039625));
        }

        [Fact]
        public void ClampsBlueScaleToAShortDecimalSoTheRecompiledOperandStaysCompact()
        {
            // maxZoneHeight = 13 gives lower bound (0.5 / 13 = 0.038461538461538464) which is too long (issue 21466).
            double blueScale = ReparsedBlueScale(new double[] { -13, 13, 530, 13, 220, 13, 30, 13 }, 0.01);
            Assert.Equal(0.03847, blueScale);
            Assert.True(new CFFCompiler(_cff).EncodeFloat(blueScale).Length < 6);
        }

        [Fact]
        public void PreservesTheBlueScaleOfAnEmbeddedCidFontWithSmallZones()
        {
            // The embedded CID-keyed CFF pairs a near-default BlueScale of 0.037 with 12-unit zones; clamping it up to the
            // lower bound breaks rendering on macOS only.
            PdfFile file = PdfFile.Open(Corpus.ReadPdf("cff_bluescale_small_zones.pdf"));
            // Object 8 is the `/FontFile3` (`/CIDFontType0C`) stream in the fixture.
            var stream = (BaseStream)file.Xref.Fetch(Ref.Get(8, 0));
            byte[] fontProgram = stream.GetBytes();
            CFF embedded = NewParser(fontProgram).Parse();

            Assert.True(embedded.IsCIDFont);
            Assert.Equal(0.037, embedded.FdArray[0].PrivateDict.GetNumber("BlueScale"));
        }

        [Fact]
        public void RefusesToAddTopDictKeyWithInvalidValueBug1068432()
        {
            CFFTopDict topDict = _cff.TopDict;
            double defaultValue = topDict.GetNumber("UnderlinePosition");

            topDict.SetByKey(/* [12, 3] = */ 3075, new double[] { double.NaN });
            Assert.Equal(defaultValue, topDict.GetNumber("UnderlinePosition"));
        }

        [Fact]
        public void IgnoresReservedCommandsInParseDictAndRefusesPrivateDictKeysWithInvalidValuesBug1308536()
        {
            byte[] bytes = { 64, 39, 31, 30, 252, 114, 137, 115, 79, 30, 197, 119, 2, 99, 127, 6 };
            CFFParser parser = NewParser(bytes);
            CFFTopDict topDict = _cff.TopDict;
            topDict.SetByName("Private", new double[] { bytes.Length, 0 });

            parser.ParsePrivateDict(topDict);

            Assert.Null(topDict.PrivateDict.GetByName("BlueValues"));
        }

        private CffCharStringsResult ParseCharStrings(CFFIndex charStrings, CFFIndex localSubrs = null, CFFIndex globalSubrs = null, CFFParser parser = null)
        {
            return (parser ?? _parser).ParseCharStrings(charStrings, EmptyPrivateDict(), localSubrs, globalSubrs);
        }

        [Fact]
        public void ParsesACharStringHavingCntrmask()
        {
            var bytes = new List<byte> { 0, 1, 1, 0, 38 };
            for (int i = 0; i < 16; i++) bytes.Add(149);
            bytes.Add(1); // hstem
            for (int i = 0; i < 16; i++) bytes.Add(149);
            bytes.Add(3); // vstem
            bytes.Add(20); // cntrmask
            bytes.Add(22); // fail if misparsed as hmoveto
            bytes.Add(22);
            bytes.Add(14); // endchar
            _parser.Bytes = bytes.ToArray();
            CFFIndex charStringsIndex = _parser.ParseIndex(0).Obj;
            CFFIndex charStrings = ParseCharStrings(charStringsIndex).CharStrings;
            Assert.Equal(1, charStrings.Count);
            // shouldn't be sanitized
            Assert.Equal(38, charStrings.Get(0).Length);
        }

        private static readonly byte[] SeacIndexBytes = { 0, 1, 1, 0, 237, 247, 22, 247, 72, 204, 247, 86, 14 };

        [Fact]
        public void ParsesACharStringEndcharWith4ArgsWithSeacEnabled()
        {
            CFFParser parser = NewParser(Hex(ExampleFont), null, true);
            parser.Parse();
            parser.Bytes = (byte[])SeacIndexBytes.Clone();
            CFFIndex charStringsIndex = parser.ParseIndex(0).Obj;
            CffCharStringsResult result = ParseCharStrings(charStringsIndex, null, null, parser);
            Assert.Equal(1, result.CharStrings.Count);
            Assert.Single(result.CharStrings.Get(0));
            Assert.Single(result.Seacs);
            Assert.Equal(new double[] { 130, 180, 65, 194 }, result.Seacs[0]);
        }

        [Fact]
        public void ParsesACharStringEndcharWith4ArgsWithSeacDisabled()
        {
            CFFParser parser = NewParser(Hex(ExampleFont), null, false);
            parser.Parse();
            parser.Bytes = (byte[])SeacIndexBytes.Clone();
            CFFIndex charStringsIndex = parser.ParseIndex(0).Obj;
            CffCharStringsResult result = ParseCharStrings(charStringsIndex, null, null, parser);
            Assert.Equal(1, result.CharStrings.Count);
            Assert.Equal(9, result.CharStrings.Get(0).Length);
            Assert.Empty(result.Seacs);
        }

        [Fact]
        public void ParsesACharStringEndcharNoArgs()
        {
            _parser.Bytes = new byte[] { 0, 1, 1, 1, 2, 14 };
            CFFIndex charStringsIndex = _parser.ParseIndex(0).Obj;
            CffCharStringsResult result = ParseCharStrings(charStringsIndex);
            Assert.Equal(1, result.CharStrings.Count);
            Assert.Equal(14, result.CharStrings.Get(0)[0]);
            Assert.Empty(result.Seacs);
        }

        [Fact]
        public void DuplicatesGlyph0WithItsWidthAndFdSelect()
        {
            CFFIndex charStrings = _cff.CharStrings;
            _cff.IsCIDFont = true;
            List<int> fdSelect = new List<int> { 1, 0 };
            _cff.FdSelect = new CFFFDSelect(0, fdSelect);
            Assert.Equal(250.0, _cff.Widths[0]);

            Assert.Equal(2, _cff.DuplicateFirstGlyph());
            Assert.Equal(3, charStrings.Count);
            Assert.Same(charStrings.Get(0), charStrings.Get(2));
            Assert.Equal(250.0, _cff.Widths[2]);
            Assert.Equal(1, _cff.FdSelect.GetFDIndex(2));
            Assert.Equal(new[] { 1, 0, 1 }, fdSelect.ToArray());
        }

        [Fact]
        public void DuplicatesGlyph0OverAnEmptyGlyphWithItsFdSelectWhenTheCidFontIsFull()
        {
            CFFIndex charStrings = _cff.CharStrings;
            // 500 0 0 rmoveto 100 hlineto endchar
            byte[] glyphZero = { 248, 136, 139, 139, 21, 239, 6, 14 };
            byte[] glyph = { 139, 139, 21, 239, 6, 14 };
            charStrings.Set(0, glyphZero);
            charStrings.Set(1, glyph);
            while (charStrings.Count < 65535) charStrings.Add(glyph);
            // Width 108, then endchar.
            byte[] emptyGlyph = { 247, 0, 14 };
            charStrings.Set(1000, emptyGlyph);
            _cff.Widths = ParseCharStrings(charStrings).Widths;
            _cff.IsCIDFont = true;
            List<int> fdSelect = Fill(charStrings.Count, 1);
            fdSelect[0] = 0;
            _cff.FdSelect = new CFFFDSelect(3, fdSelect);
            Assert.Equal(500.0, _cff.Widths[0]);

            Assert.Equal(0, _cff.DuplicateFirstGlyph());
            Assert.Same(emptyGlyph, charStrings.Get(1000));
            Assert.Equal(108.0, _cff.Widths[1000]);
            Assert.Equal(1, _cff.FdSelect.GetFDIndex(1000));

            Assert.Equal(1000, _cff.DuplicateFirstGlyph(true));
            Assert.Equal(65535, charStrings.Count);
            Assert.Same(glyphZero, charStrings.Get(1000));
            Assert.Equal(500.0, _cff.Widths[1000]);
            Assert.Equal(0, _cff.FdSelect.GetFDIndex(1000));
            Assert.Equal(1, _cff.FdSelect.GetFDIndex(999));
            Assert.Equal(1, _cff.FdSelect.GetFDIndex(1001));
            Assert.Equal(65535, fdSelect.Count);
        }

        [Fact]
        public void PreservesSeacGlyphsWhenReplacingAnEmptyGlyphInAFullFont()
        {
            CFFIndex charStrings = _cff.CharStrings;
            // 0 0 rmoveto 100 hlineto endchar
            byte[] glyphZero = { 139, 139, 21, 239, 6, 14 };
            byte[] glyph = { 139, 139, 21, 239, 6, 14 };
            charStrings.Set(0, glyphZero);
            charStrings.Set(1, glyph);
            while (charStrings.Count < 65535) charStrings.Add(glyph);
            charStrings.Set(65533, new byte[] { 14 });
            // SEAC: 0 0 65 194 endchar; parsing leaves only endchar.
            charStrings.Set(65534, new byte[] { 139, 139, 204, 247, 86, 14 });
            CffCharStringsResult result = ParseCharStrings(charStrings);
            _cff.Seacs = result.Seacs;
            _cff.Widths = result.Widths;
            byte[] seacGlyph = charStrings.Get(65534);
            Assert.Equal(new byte[] { 14 }, seacGlyph);
            Assert.Equal(new double[] { 0, 0, 65, 194 }, result.Seacs[65534]);

            Assert.Equal(65533, _cff.DuplicateFirstGlyph(true));
            Assert.Equal(65535, charStrings.Count);
            Assert.Same(glyphZero, charStrings.Get(65533));
            Assert.Same(seacGlyph, charStrings.Get(65534));
            Assert.Equal(new double[] { 0, 0, 65, 194 }, result.Seacs[65534]);
        }

        [Fact]
        public void RemovesInvalidOperatorsWithoutRepeatedlyCopyingTheSuffix()
        {
            var bytes = new byte[4096];
            byte[] ops = { 9, 19, 20 };
            for (int i = 0; i < bytes.Length - 1; i++) bytes[i] = ops[i % 3];
            bytes[bytes.Length - 1] = 14;
            CFFIndex charStrings = Index(bytes);

            ParseCharStrings(charStrings);

            var expected = new byte[bytes.Length];
            for (int i = 0; i < expected.Length; i++) expected[i] = 14;
            Assert.Equal(expected, bytes);
        }

        [Fact]
        public void PreservesOperandBytesWhileRemovingInvalidOperators()
        {
            // Byte 9 can be part of a number.
            byte[] expected = { 28, 0, 9, 22, 255, 0, 9, 0, 0, 22, 247, 9, 22, 14, 14, 14, 14, 14 };
            byte[] bytes = { 9, 28, 0, 9, 22, 9, 255, 0, 9, 0, 0, 22, 9, 247, 9, 22, 9, 14 };
            ParseCharStrings(Index(bytes));
            Assert.Equal(expected, bytes);
        }

        [Fact]
        public void PreservesHintMaskBytesWhileRemovingInvalidOperators()
        {
            byte[] bytes = { 19, 20, 139, 139, 1, 19, 9, 9, 20, 9, 139, 22, 12, 0, 14 };
            ParseCharStrings(Index(bytes));
            Assert.Equal(new byte[] { 139, 139, 1, 19, 9, 20, 9, 139, 22, 139, 22, 14, 14, 14, 14 }, bytes);
        }

        [Fact]
        public void CompactsInvalidOperatorsBeforeReturningFromAReusedSubroutine()
        {
            CFFIndex subrs = Index(new byte[] { 9, 139, 22, 9, 11 });
            byte[] bytes = { 32, 10, 32, 10, 14 };
            CFFIndex charStrings = Index(bytes);

            ParseCharStrings(charStrings, subrs);

            Assert.Equal(new byte[] { 32, 10, 32, 10, 14 }, charStrings.Get(0));
            Assert.Equal(new byte[] { 139, 22, 11, 14, 14 }, subrs.Get(0));
        }

        [Fact]
        public void CompactsInvalidOperatorsInNestedLocalAndGlobalSubroutines()
        {
            CFFIndex globalSubrs = Index(new byte[] { 9, 139, 22, 9, 11 });
            CFFIndex localSubrs = Index(new byte[] { 9, 139, 22, 9, 32, /* callgsubr */ 29, 9, 139, 22, 9, 11 });
            CFFIndex charStrings = Index(new byte[] { 9, 139, 22, 9, 32, /* callsubr */ 10, 9, 139, 22, 9, 14 });

            ParseCharStrings(charStrings, localSubrs, globalSubrs);

            Assert.Equal(new byte[] { 139, 22, 11, 14, 14 }, globalSubrs.Get(0));
            Assert.Equal(new byte[] { 139, 22, 32, 29, 139, 22, 11, 14, 14, 14, 14 }, localSubrs.Get(0));
            Assert.Equal(new byte[] { 139, 22, 32, 10, 139, 22, 14, 14, 14, 14, 14 }, charStrings.Get(0));
        }

        [Fact]
        public void RemovesTheExtraArgumentsOfStackClearingOperatorsIssue10175()
        {
            CFFIndex subrs = Index(new byte[] { /* rmoveto */ 21, /* return */ 11 });
            // Repeat the width (130) before each moveto.
            CFFIndex charStrings = Index(
                new byte[]
                {
                    247, 22, 159, 169, /* rmoveto */ 21,
                    149, /* hlineto */ 6,
                    247, 22, 179, 189, /* rmoveto */ 21,
                    247, 22, 199, /* hmoveto */ 22,
                    14,
                },
                // One excess operand before the initial width and rmoveto coordinates.
                new byte[] { 140, 141, 142, 143, /* rmoveto */ 21, 14 },
                // The caller supplies the subroutine's operands.
                new byte[] { 139, 139, /* hstem */ 1, 149, 159, 169, 32, 10, 14 });

            List<double> widths = ParseCharStrings(charStrings, subrs).Widths;

            Assert.Equal(
                new byte[]
                {
                    247, 22, 159, 169, 21,
                    149, 6,
                    179, 189, 21,
                    199, 22,
                    14, 14, 14, 14, 14,
                },
                charStrings.Get(0));
            Assert.Equal(new byte[] { 141, 142, 143, 21, 14, 14 }, charStrings.Get(1));
            Assert.Equal(new byte[] { 139, 139, 1, 149, 159, 169, 32, 10, 14 }, charStrings.Get(2));
            Assert.Equal(new byte[] { 21, 11 }, subrs.Get(0));
            Assert.Equal(130.0, widths[0]);
            Assert.Equal(2.0, widths[1]);
        }

        [Fact]
        public void PreservesReorderedExtraArgumentsOfStackClearingOperators()
        {
            // exch moves the repeated width below the moveto coordinates.
            byte[] bytes =
            {
                247, 22, 139, 139, /* rmoveto */ 21,
                159, 247, 22, /* exch */ 12, 28, 169, /* rmoveto */ 21,
                14,
            };
            CFFIndex charStrings = Index((byte[])bytes.Clone());

            List<double> widths = ParseCharStrings(charStrings).Widths;

            Assert.Equal(bytes, charStrings.Get(0));
            Assert.Equal(new[] { 130.0 }, widths.ToArray());
        }

        [Fact]
        public void RemovesARepeatedWidthBeforeHintmaskWhilePreservingItsStemsAndMask()
        {
            CFFIndex charStrings = Index(new byte[]
            {
                247, 22, 139, 149, /* hstem */ 1,
                247, 22, 159, 169, /* hintmask */ 19, 0xc0,
                139, 139, /* rmoveto */ 21,
                14,
            });

            List<double> widths = ParseCharStrings(charStrings).Widths;

            Assert.Equal(
                new byte[]
                {
                    247, 22, 139, 149, 1,
                    159, 169, 19, 0xc0,
                    139, 139, 21,
                    14, 14, 14,
                },
                charStrings.Get(0));
            Assert.Equal(new[] { 130.0 }, widths.ToArray());
        }

        [Fact]
        public void DoesNotRemoveTheExtraArgumentsOfASharedSubroutine()
        {
            // The call follows the first moveto.
            byte[] notFirst = { 139, 139, /* rmoveto */ 21, 32, /* callsubr */ 10, 14 };
            // The call supplies the first moveto and its width (130).
            byte[] first = { 32, /* callsubr */ 10, 14 };

            for (int variant = 0; variant < 2; variant++)
            {
                byte[] subrBytes = { 247, 22, 179, 189, /* rmoveto */ 21, /* return */ 11 };
                CFFIndex subrs = Index((byte[])subrBytes.Clone());
                CFFIndex charStrings = variant == 0
                    ? Index((byte[])notFirst.Clone(), (byte[])first.Clone())
                    : Index((byte[])first.Clone(), (byte[])notFirst.Clone());
                double[] expectedWidths = variant == 0 ? new[] { 0.0, 130.0 } : new[] { 130.0, 0.0 };

                List<double> widths = ParseCharStrings(charStrings, subrs).Widths;

                Assert.Equal(subrBytes, subrs.Get(0));
                Assert.Equal(expectedWidths, widths.ToArray());
            }
        }

        private static byte[] Repeat(byte[] ops, int count, byte last)
        {
            var data = new byte[ops.Length * count + 1];
            for (int i = 0; i < count; i++) Buffer.BlockCopy(ops, 0, data, i * ops.Length, ops.Length);
            data[data.Length - 1] = last;
            return data;
        }

        [Fact]
        public void RejectsACharStringExecutingTooManyOperatorsAndOperands()
        {
            CFFIndex subrs = Index(Repeat(new byte[] { /* 1 - bias */ 33, /* callsubr */ 10 }, 256, 11),
                Repeat(new byte[] { /* 0 */ 139, /* hmoveto */ 22 }, 1024, 11));
            CFFIndex charStrings = Index(Repeat(new byte[] { /* 0 - bias */ 32, /* callsubr */ 10 }, 512, 14), new byte[] { 32, 10, 14 });

            CffCharStringsResult result = ParseCharStrings(charStrings, subrs);

            Assert.Equal(new byte[] { 14 }, result.CharStrings.Get(0));
            Assert.Equal(new byte[] { 32, 10, 14 }, result.CharStrings.Get(1));
        }

        [Fact]
        public void RejectsACharStringOverflowingTheOperandStack()
        {
            var overflow = new List<byte>();
            for (int i = 0; i < 49; i++) overflow.Add(139);
            overflow.Add(22);
            overflow.Add(14);
            var full = new List<byte>();
            for (int i = 0; i < 48; i++) full.Add(139);
            full.Add(22);
            full.Add(14);
            CFFIndex charStrings = Index(overflow.ToArray(), full.ToArray());

            CffCharStringsResult result = ParseCharStrings(charStrings);

            Assert.Equal(new byte[] { 14 }, result.CharStrings.Get(0));
            Assert.Equal(50, result.CharStrings.Get(1).Length);
        }

        [Fact]
        public void ParsesPredefinedCharsets()
        {
            CFFCharset charset = _parser.ParseCharsets(0, 0, null, true);
            Assert.True(charset.Predefined);
            Assert.Equal(CFFCharsetPredefinedTypes.ISO_ADOBE, charset.Format);
            Assert.Equal(229, charset.Charset.Count);
            Assert.Equal(".notdef", charset.Charset[0]);
            Assert.Equal("space", charset.Charset[1]);
            Assert.Equal(CFFCharsetPredefinedTypes.EXPERT, _parser.ParseCharsets(1, 0, null, false).Format);
            Assert.Equal(CFFCharsetPredefinedTypes.EXPERT_SUBSET, _parser.ParseCharsets(2, 0, null, false).Format);
        }

        [Fact]
        public void ParsesCharsetFormat0()
        {
            // The first three bytes make the offset large enough to skip predefined.
            _parser.Bytes = new byte[] { 0x00, 0x00, 0x00, /* format */ 0x00, /* sid/cid */ 0x00, 0x02 };
            CFFCharset charset = _parser.ParseCharsets(3, 2, new CFFStrings(), false);
            Assert.Equal("exclam", charset.Charset[1]);

            // CID font
            charset = _parser.ParseCharsets(3, 2, new CFFStrings(), true);
            Assert.Equal(2, charset.Charset[1]);
        }

        [Fact]
        public void ParsesCharsetFormat1()
        {
            _parser.Bytes = new byte[] { 0x00, 0x00, 0x00, /* format */ 0x01, /* start */ 0x00, 0x08, /* left */ 0x01 };
            CFFCharset charset = _parser.ParseCharsets(3, 2, new CFFStrings(), false);
            Assert.Equal(new object[] { ".notdef", "quoteright", "parenleft" }, charset.Charset.ToArray());

            // CID font
            charset = _parser.ParseCharsets(3, 2, new CFFStrings(), true);
            Assert.Equal(new object[] { 0, 8, 9 }, charset.Charset.ToArray());
        }

        [Fact]
        public void ParsesTruncatedCharsetFormat1()
        {
            _parser.Bytes = new byte[] { 0x00, 0x00, 0x00, /* format */ 0x01, /* start */ 0x00, 0x08, /* left (too small) */ 0x00 };
            CFFCharset charset = _parser.ParseCharsets(3, 3, new CFFStrings(), false);
            Assert.Equal(new object[] { ".notdef", "quoteright" }, charset.Charset.ToArray());

            // CID font
            charset = _parser.ParseCharsets(3, 3, new CFFStrings(), true);
            Assert.Equal(new object[] { 0, 8 }, charset.Charset.ToArray());
        }

        [Fact]
        public void ParsesCharsetFormat2()
        {
            // format 2 is the same as format 1 but the left is card16
            _parser.Bytes = new byte[] { 0x00, 0x00, 0x00, /* format */ 0x02, /* start */ 0x00, 0x08, /* left */ 0x00, 0x01 };
            CFFCharset charset = _parser.ParseCharsets(3, 2, new CFFStrings(), false);
            Assert.Equal(new object[] { ".notdef", "quoteright", "parenleft" }, charset.Charset.ToArray());

            // CID font
            charset = _parser.ParseCharsets(3, 2, new CFFStrings(), true);
            Assert.Equal(new object[] { 0, 8, 9 }, charset.Charset.ToArray());
        }

        [Fact]
        public void RejectsAnUnknownCharsetFormat()
        {
            _parser.Bytes = new byte[] { 0, 0, 0, 7 };
            Assert.Throws<FormatError>(() => _parser.ParseCharsets(3, 2, new CFFStrings(), false));
        }

        [Fact]
        public void ParsesEncodingFormat0()
        {
            // The first two bytes make the offset large enough to skip predefined.
            _parser.Bytes = new byte[] { 0x00, 0x00, /* format */ 0x00, /* count */ 0x01, /* code */ 0x08 };
            CFFEncoding encoding = _parser.ParseEncoding(2, new FontProperties(), new CFFStrings(), null);
            Assert.Single(encoding.Encoding);
            Assert.Equal(1, encoding.Encoding[0x8]);
            Assert.False(encoding.Predefined);
            Assert.Equal(new byte[] { 0x00, 0x01, 0x08 }, encoding.Raw);
        }

        [Fact]
        public void ParsesEncodingFormat1()
        {
            _parser.Bytes = new byte[] { 0x00, 0x00, /* format */ 0x01, /* num ranges */ 0x01, /* range1 start */ 0x07, /* left */ 0x01 };
            CFFEncoding encoding = _parser.ParseEncoding(2, new FontProperties(), new CFFStrings(), null);
            Assert.Equal(2, encoding.Encoding.Count);
            Assert.Equal(1, encoding.Encoding[0x7]);
            Assert.Equal(2, encoding.Encoding[0x8]);
        }

        [Fact]
        public void ParsesAnEncodingSupplementAndClearsItsFlag()
        {
            // format 0 with supplement: code 65 -> glyph 1, supplement: code 0x41? use code 66 -> SID 2 ("exclam").
            _parser.Bytes = new byte[] { 0x00, 0x00, 0x80, 0x01, 65, 0x01, 66, 0x00, 0x02 };
            var charset = new List<string> { ".notdef", "A", "exclam" };
            CFFEncoding encoding = _parser.ParseEncoding(2, new FontProperties(), new CFFStrings(), charset);
            Assert.Equal(1, encoding.Encoding[65]);
            Assert.Equal(2, encoding.Encoding[66]);
            // The supplement flag is cleared in the data and the raw data stops before the supplement.
            Assert.Equal(0, encoding.Format);
            Assert.Equal(new byte[] { 0x00, 0x01, 65 }, encoding.Raw);
        }

        [Fact]
        public void ParsesPredefinedStandardEncodingAgainstTheCharset()
        {
            CFFEncoding encoding = _parser.ParseEncoding(0, new FontProperties(), new CFFStrings(), new List<string> { ".notdef", "A", "space" });
            Assert.True(encoding.Predefined);
            Assert.Equal(1, encoding.Encoding[65]);
            Assert.Equal(2, encoding.Encoding[32]);
            Assert.Null(encoding.Raw);
        }

        [Fact]
        public void ParsesFdSelectFormat0()
        {
            _parser.Bytes = new byte[] { 0x00, /* gid 0 fd 0 */ 0x00, /* gid 1 fd 1 */ 0x01 };
            CFFFDSelect fdSelect = _parser.ParseFDSelect(0, 2);

            Assert.Equal(new[] { 0, 1 }, fdSelect.FdSelect.ToArray());
            Assert.Equal(0, fdSelect.Format);
        }

        [Fact]
        public void ParsesFdSelectFormat3()
        {
            _parser.Bytes = new byte[]
            {
                0x03, /* range count */ 0x00, 0x02, /* first gid */ 0x00, 0x00, /* font dict 1 id */ 0x09,
                /* next gid */ 0x00, 0x02, /* font dict 2 id */ 0x0a, /* sentinel (last gid) */ 0x00, 0x04,
            };
            CFFFDSelect fdSelect = _parser.ParseFDSelect(0, 4);

            Assert.Equal(new[] { 9, 9, 0xa, 0xa }, fdSelect.FdSelect.ToArray());
            Assert.Equal(3, fdSelect.Format);
        }

        [Fact]
        public void ParsesInvalidFdSelectFormat3Bug1146106()
        {
            _parser.Bytes = new byte[]
            {
                0x03, 0x00, 0x02, /* first gid (invalid) */ 0x00, 0x01, 0x09, 0x00, 0x02, 0x0a, 0x00, 0x04,
            };
            CFFFDSelect fdSelect = _parser.ParseFDSelect(0, 4);

            Assert.Equal(new[] { 9, 9, 0xa, 0xa }, fdSelect.FdSelect.ToArray());
            Assert.Equal(3, fdSelect.Format);
        }

        [Fact]
        public void RejectsFdSelectFormat3RangesExceedingTheGlyphCount()
        {
            _parser.Bytes = new byte[]
            {
                0x03, 0x00, 0x03,
                0x00, 0x00, 0x00, /* next gid (too large) */ 0xff, 0xff,
                0x01, /* next gid (decreasing) */ 0x00, 0x00,
                0x02, 0xff, 0xff,
            };

            FormatError ex = Assert.Throws<FormatError>(() => _parser.ParseFDSelect(0, 4));
            Assert.Equal("parseFDSelect: Invalid font data.", ex.Message);
        }

        [Fact]
        public void RejectsAnUnknownFdSelectFormat()
        {
            _parser.Bytes = new byte[] { 0x09, 0, 0 };
            Assert.Throws<FormatError>(() => _parser.ParseFDSelect(0, 2));
        }

        [Fact]
        public void ParsesAnIndexWithInvalidOffsets()
        {
            byte[] bytes =
            {
                0x00, 0x04, /* offsetSize */ 0x01, /* offset[0] */ 0x01, /* offset[1] */ 0x03,
                /* offset[2] (decreasing) */ 0x01, /* offset[3] (out of bounds) */ 0xc8, /* offset[4] (decreasing) */ 0x02,
                0x0a, 0x0b, 0x0c, 0x0d,
            };
            _parser.Bytes = bytes;
            CFFParser.CffParsedIndex parsed = _parser.ParseIndex(0);

            Assert.Equal(4, parsed.Obj.Count);
            Assert.Equal(new byte[] { 0x0a, 0x0b }, parsed.Obj.Get(0));
            Assert.Equal(new byte[0], parsed.Obj.Get(1));
            Assert.Equal(new byte[] { 0x0c, 0x0d }, parsed.Obj.Get(2));
            Assert.Equal(new byte[0], parsed.Obj.Get(3));
            Assert.Equal(bytes.Length, parsed.EndPos);
        }

        [Fact]
        public void ThrowsOnAnIndexWithAnInvalidOffsetSize()
        {
            _parser.Bytes = new byte[] { 0x00, 0x01, /* offsetSize (invalid) */ 0x05, 0, 0, 0, 0, 1, 0, 0, 0, 0, 2, 0x0a };
            FormatError ex = Assert.Throws<FormatError>(() => _parser.ParseIndex(0));
            Assert.Equal("Invalid CFF INDEX offset size: 5", ex.Message);
        }

        [Fact]
        public void ParsesAnEmptyIndex()
        {
            _parser.Bytes = new byte[] { 0x00, 0x00, 0x77 };
            CFFParser.CffParsedIndex parsed = _parser.ParseIndex(0);
            Assert.Equal(0, parsed.Obj.Count);
            Assert.Equal(2, parsed.EndPos);
        }

        [Fact]
        public void IgnoresUnreachableFdArrayEntries()
        {
            MakeCid();

            _cff.FdArray = new List<CFFTopDict>();
            for (int i = 0; i < 300; i++)
            {
                var fdDict = new CFFTopDict(_cff.Strings);
                fdDict.SetByName("Private", new double[] { 0, 0 });
                fdDict.PrivateDict = new CFFPrivateDict(_cff.Strings);
                _cff.FdArray.Add(fdDict);
            }
            _cff.FdSelect = new CFFFDSelect(0, Fill(_cff.CharStrings.Count, 0));
            byte[] data = Compile(_cff);

            CFF reparsed = NewParser(data).Parse();

            Assert.Equal(256, reparsed.FdArray.Count);
        }

        [Fact]
        public void CompilesSharedPrivateDictsAndSubrsOnlyOnce()
        {
            MakeCid();

            var subr = new byte[1000];
            for (int i = 0; i < subr.Length; i++) subr[i] = 0x0b;
            CFFIndex subrsIndex = Index(subr);
            var privateDicts = new List<CFFPrivateDict>();
            foreach (int stdHW in new[] { 50, 60 })
            {
                var privateDict = new CFFPrivateDict(_cff.Strings);
                privateDict.SetByName("StdHW", stdHW);
                privateDict.SetByName("Subrs", 0);
                privateDict.SubrsIndex = subrsIndex;
                privateDicts.Add(privateDict);
            }
            _cff.FdArray = new List<CFFTopDict>();
            foreach (int i in new[] { 0, 0, 1 })
            {
                var fdDict = new CFFTopDict(_cff.Strings);
                fdDict.SetByName("Private", new double[] { 0, 0 });
                fdDict.PrivateDict = privateDicts[i];
                _cff.FdArray.Add(fdDict);
            }
            _cff.FdSelect = new CFFFDSelect(0, Fill(_cff.CharStrings.Count, 0));

            List<CFFTopDict> fdArray = NewParser(Compile(_cff)).Parse().FdArray;
            Func<CFFTopDict, double> getSubrsOffset = fdDict => fdDict.GetArray("Private")[1] + fdDict.PrivateDict.GetNumber("Subrs");

            Assert.Equal(fdArray[0].GetArray("Private"), fdArray[1].GetArray("Private"));
            Assert.Same(fdArray[0].PrivateDict, fdArray[1].PrivateDict);
            Assert.Equal(60, fdArray[2].PrivateDict.GetNumber("StdHW"));
            Assert.Equal(getSubrsOffset(fdArray[0]), getSubrsOffset(fdArray[2]));
            Assert.Same(fdArray[0].PrivateDict.SubrsIndex, fdArray[2].PrivateDict.SubrsIndex);
            Assert.Equal(subr, fdArray[0].PrivateDict.SubrsIndex.Get(0));
        }

        [Fact]
        public void ThrowsOnOverlappingPrivateDictData()
        {
            byte[] bytes = { 0x8b, 0x8b, 0x8b, 0x8b, 0x06 /* BlueValues */, 0x8b, 0x0a /* StdHW */ };
            CFFParser parser = NewParser(bytes);

            Func<int, int, CFFPrivateDict> parsePrivateDict = (size, offset) =>
            {
                var fdDict = new CFFTopDict(_cff.Strings);
                fdDict.SetByName("Private", new double[] { size, offset });
                parser.ParsePrivateDict(fdDict);
                return fdDict.PrivateDict;
            };
            // Negative sizes must not reduce the parsed length.
            Assert.Null(parsePrivateDict(-bytes.Length, 0).GetByName("StdHW"));
            Assert.Equal(4, parsePrivateDict(5, 0).GetArray("BlueValues").Length);
            Assert.Equal(0, parsePrivateDict(2, 5).GetNumber("StdHW"));
            FormatError ex = Assert.Throws<FormatError>(() => parsePrivateDict(4, 1));
            Assert.Equal("CFF Private DICT data exceeds the font length", ex.Message);
        }

        [Fact]
        public void RejectsAPrivateDictExtendingPastTheEndOfTheFont()
        {
            CFFParser parser = NewParser(new byte[] { 1, 2, 3, 4 });
            var dict = new CFFTopDict(_cff.Strings);
            dict.SetByName("Private", new double[] { 10, 2 });
            Assert.Throws<FormatError>(() => parser.ParsePrivateDict(dict));
        }

        [Fact]
        public void ParsesDictOperandsOfEveryEncoding()
        {
            // 1 (version) : -107 .. 107, 2-byte positive/negative, 16-bit, 32-bit, real numbers.
            byte[] dict =
            {
                32, 246, 0x00, // version <- operands -107, 107
                247, 0, 251, 0, /* 108, -108 */ 0x01, // Notice
                28, 0x12, 0x34, 29, 0x00, 0x01, 0x86, 0xa0, 0x02, // FullName: 4660, 100000
                30, 0xe2, 0xa2, 0x5f, 0x03, // FamilyName: -2.25
            };
            List<CffDictParsedEntry> entries = _parser.ParseDict(dict);
            Assert.Equal(4, entries.Count);
            Assert.Equal(0, entries[0].Key);
            Assert.Equal(new double[] { -107, 107 }, entries[0].Operands);
            Assert.Equal(new double[] { 108, -108 }, entries[1].Operands);
            Assert.Equal(new double[] { 4660, 100000 }, entries[2].Operands);
            Assert.Equal(new double[] { -2.25 }, entries[3].Operands);
        }
    }

    public class CffCompilerTests
    {
        private static CFFParser TestParser(byte[] bytes)
        {
            return new CFFParser(bytes, new FontProperties(), true);
        }

        [Fact]
        public void EncodesIntegers()
        {
            var c = new CFFCompiler();
            // all the examples from the spec
            Assert.Equal(new byte[] { 0x8b }, c.EncodeInteger(0));
            Assert.Equal(new byte[] { 0xef }, c.EncodeInteger(100));
            Assert.Equal(new byte[] { 0x27 }, c.EncodeInteger(-100));
            Assert.Equal(new byte[] { 0xfa, 0x7c }, c.EncodeInteger(1000));
            Assert.Equal(new byte[] { 0xfe, 0x7c }, c.EncodeInteger(-1000));
            Assert.Equal(new byte[] { 0x1c, 0x27, 0x10 }, c.EncodeInteger(10000));
            Assert.Equal(new byte[] { 0x1c, 0xd8, 0xf0 }, c.EncodeInteger(-10000));
            Assert.Equal(new byte[] { 0x1d, 0x00, 0x01, 0x86, 0xa0 }, c.EncodeInteger(100000));
            Assert.Equal(new byte[] { 0x1d, 0xff, 0xfe, 0x79, 0x60 }, c.EncodeInteger(-100000));
        }

        [Fact]
        public void EncodesFloats()
        {
            var c = new CFFCompiler();
            Assert.Equal(new byte[] { 0x1e, 0xe2, 0xa2, 0x5f }, c.EncodeFloat(-2.25));
            Assert.Equal(new byte[] { 0x1e, 0x5c, 0x11, 0xff }, c.EncodeFloat(5e-11));
        }

        [Fact]
        public void RoundsInaccurateDoublesWhenEncodingFloats()
        {
            var c = new CFFCompiler();
            // 0.1 + 0.2 = 0.30000000000000004 is written as "0.3".
            Assert.Equal(new byte[] { 0x1e, 0x0a, 0x3f }, c.EncodeFloat(0.1 + 0.2));
            // The number encoder picks integers and floats.
            Assert.Equal(new byte[] { 0x8b }, c.EncodeNumber(0));
            Assert.Equal(new byte[] { 0x1e, 0x0a, 0x5f }, c.EncodeNumber(0.5));
        }

        [Fact]
        public void SanitizesNameIndex()
        {
            var c = new CFFCompiler();
            byte[] nameIndexCompiled = c.CompileNameIndex(new[] { "[a" });
            CFFParser parser = TestParser(nameIndexCompiled);
            CFFParser.CffParsedIndex nameIndex = parser.ParseIndex(0);
            Assert.Equal(new[] { "_a" }, parser.ParseNameIndex(nameIndex.Obj).ToArray());

            nameIndexCompiled = c.CompileNameIndex(new[] { new string('_', 129) });
            parser = TestParser(nameIndexCompiled);
            nameIndex = parser.ParseIndex(0);
            Assert.Equal(127, parser.ParseNameIndex(nameIndex.Obj)[0].Length);

            nameIndexCompiled = c.CompileNameIndex(new[] { "" });
            parser = TestParser(nameIndexCompiled);
            Assert.Equal("Bad_Font_Name", parser.ParseNameIndex(parser.ParseIndex(0).Obj)[0]);
        }

        [Fact]
        public void CompilesFdSelectFormat0()
        {
            var fdSelect = new CFFFDSelect(0, new List<int> { 3, 2, 1 });
            Assert.Equal(new byte[] { 0, 3, 2, 1 }, new CFFCompiler().CompileFDSelect(fdSelect));
        }

        [Fact]
        public void CompilesFdSelectFormat3()
        {
            var fdSelect = new CFFFDSelect(3, new List<int> { 0, 0, 1, 1 });
            Assert.Equal(
                new byte[]
                {
                    3, // format
                    0, 2, // nRanges
                    0, 0, 0, // range struct 0: first, fd
                    0, 2, 1, // range struct 1: first, fd
                    0, 4, // sentinel
                },
                new CFFCompiler().CompileFDSelect(fdSelect));
        }

        [Fact]
        public void CompilesFdSelectFormat3SingleRange()
        {
            var fdSelect = new CFFFDSelect(3, new List<int> { 0, 0 });
            Assert.Equal(new byte[] { 3, 0, 1, 0, 0, 0, 0, 2 }, new CFFCompiler().CompileFDSelect(fdSelect));
        }

        [Fact]
        public void CompilesCharsetOfCidFont()
        {
            var charset = new CFFCharset();
            const int numGlyphs = 7;
            byte[] output = new CFFCompiler().CompileCharset(charset, numGlyphs, new CFFStrings(), true);
            // All CID charsets get turned into a simple format 2.
            Assert.Equal(new byte[] { 2, 0, 1, 0, numGlyphs - 2 }, output);
        }

        [Fact]
        public void CompilesCharsetOfNonCidFont()
        {
            var charset = new CFFCharset(false, 0, new object[] { "space", "exclam" });
            byte[] output = new CFFCompiler().CompileCharset(charset, 3, new CFFStrings(), false);
            // All non-CID fonts use a format 0 charset.
            Assert.Equal(new byte[] { 0, 0, 1, 0, 2 }, output);
        }

        [Fact]
        public void CompilesIndexesWithTheSmallestOffsetSize()
        {
            var c = new CFFCompiler();
            Assert.Equal(new byte[] { 0, 0 }, c.CompileIndex(new CFFIndex()));
            var small = new CFFIndex();
            small.Add(new byte[] { 7, 8 });
            small.Add(new byte[] { 9 });
            Assert.Equal(new byte[] { 0, 2, 1, 1, 3, 4, 7, 8, 9 }, c.CompileIndex(small));

            var big = new CFFIndex();
            big.Add(new byte[300]);
            byte[] compiled = c.CompileIndex(big);
            Assert.Equal(2, compiled[2]); // 2-byte offsets
            CFFIndex parsed = TestParser(compiled).ParseIndex(0).Obj;
            Assert.Equal(1, parsed.Count);
            Assert.Equal(300, parsed.Get(0).Length);
        }

        [Fact]
        public void RoundTripsTheExampleFontThroughTheCompiler()
        {
            CFF cff = new CFFParser(CffParserTests.Hex(CffParserTests.ExampleFont), new FontProperties(), true).Parse();
            byte[] compiled = new CFFCompiler(cff).Compile();
            CFF reparsed = new CFFParser(compiled, new FontProperties(), true).Parse();

            Assert.Equal(cff.CharStrings.Count, reparsed.CharStrings.Count);
            for (int i = 0; i < cff.CharStrings.Count; i++) Assert.Equal(cff.CharStrings.Get(i), reparsed.CharStrings.Get(i));
            Assert.Equal(cff.Names, reparsed.Names);
            Assert.Equal(cff.Widths, reparsed.Widths);
            Assert.Equal(cff.TopDict.GetArray("FontBBox"), reparsed.TopDict.GetArray("FontBBox"));
        }
    }
}
