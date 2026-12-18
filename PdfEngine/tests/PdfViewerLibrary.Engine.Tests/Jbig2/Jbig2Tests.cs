// Tests of the JBIG2 filter (port of pdf.js src/core/jbig2.js and jbig2_stream.js, v3.11.174, Apache-2.0).
// The decoding tests run the images of the pdf.js corpus (test/pdfs) through the registered JBIG2Decode filter.
// Everything touching the static MMR hook lives in this one (sequential) class.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;
using EngineStream = PdfViewerLibrary.Engine.Core.Stream;

namespace PdfViewerLibrary.Engine.Tests.Jbig2
{
    public class Jbig2Tests
    {
        private static int PackedSize(Jbig2Sample s)
        {
            return s.Height * ((s.Width + 7) / 8);
        }

        private static byte[] DecodeCorpus(string name, out Jbig2Sample sample)
        {
            sample = Jbig2TestHelpers.Load(name);
            return Jbig2TestHelpers.Decode(sample.Data, sample.Globals);
        }

        // Runs with the given MMR hook (null = CCITT decoder absent) and restores the previous one.
        private static void WithMmrHook(Func<ICcittSource, int, int, bool, Func<int>> hook, Action action)
        {
            Func<ICcittSource, int, int, bool, Func<int>> saved = Jbig2Mmr.CreateReader;
            Jbig2Mmr.CreateReader = hook;
            try
            {
                action();
            }
            finally
            {
                Jbig2Mmr.CreateReader = saved;
            }
        }

        [Fact]
        public void FilterIsRegisteredUnderItsPdfName()
        {
            Assert.True(FilterFactory.IsRegistered("JBIG2Decode"));
        }

        [Theory]
        [MemberData(nameof(Jbig2CorpusData.Reference), MemberType = typeof(Jbig2CorpusData))]
        public void CorpusImagesDecodeToTheReferencePicture(string name)
        {
            Jbig2Sample sample;
            byte[] decoded = DecodeCorpus(name, out sample);
            Assert.Equal(399, sample.Width);
            Assert.Equal(400, sample.Height);
            Assert.Equal(PackedSize(sample), decoded.Length);
            Assert.Equal(Jbig2CorpusData.ReferenceChecksum, Jbig2TestHelpers.Fnv1a(decoded));
        }

        [Fact]
        public void ReferencePictureIsInvertedBlackOnWhite()
        {
            Jbig2Sample sample;
            byte[] decoded = DecodeCorpus("bitmap-template1.pdf", out sample);
            int rowSize = (sample.Width + 7) / 8;
            // Output is PDF polarity (0 = black): there are both black and white pixels, and mostly not all one color.
            int white = 0, black = 0;
            for (int y = 0; y < sample.Height; y++)
            {
                for (int x = 0; x < sample.Width; x++)
                {
                    if ((decoded[y * rowSize + (x >> 3)] & (0x80 >> (x & 7))) != 0) white++;
                    else black++;
                }
            }
            Assert.True(white > 1000, "white pixels: " + white);
            Assert.True(black > 1000, "black pixels: " + black);
        }

        // Recorded checksums of the decoder output. The text-region reference-corner variants differ from the
        // reference picture because pdf.js 3.11.174 mishandles right and top corners (fixed in later pdf.js); the
        // files are kept so that any change of behavior is noticed.
        [Theory]
        [InlineData("bitmap-symbol-textbottomlefttranspose.pdf", 399, 400, 0xf98d2732)]
        [InlineData("bitmap-symbol-textbottomright.pdf", 399, 400, 0x59bb68f1)]
        [InlineData("bitmap-symbol-textbottomrighttranspose.pdf", 399, 400, 0xda5dd058)]
        [InlineData("bitmap-symbol-texttopright.pdf", 399, 400, 0x59bb68f1)]
        [InlineData("bitmap-symbol-texttoprighttranspose.pdf", 399, 400, 0x5ea32563)]
        [InlineData("issue17871_bottom_right.pdf", 399, 400, 0xc2944efe)]
        [InlineData("issue17871_top_right.pdf", 399, 400, 0xc2944efe)]
        [InlineData("jbig2_symbol_offset.pdf", 132, 14, 0xc2ce1fb4)]
        [InlineData("issue12963.pdf", 2480, 3506, 0x2400e29f)]
        [InlineData("perf_codecs_jbig2.pdf", 2550, 3300, 0x94ea7e77)]
        public void CorpusImagesHaveStableChecksums(string name, int width, int height, uint checksum)
        {
            Jbig2Sample sample;
            byte[] decoded = DecodeCorpus(name, out sample);
            Assert.Equal(width, sample.Width);
            Assert.Equal(height, sample.Height);
            Assert.Equal(PackedSize(sample), decoded.Length);
            Assert.Equal(checksum, Jbig2TestHelpers.Fnv1a(decoded));
        }

        [Theory]
        [InlineData("issue12963.pdf")]
        [InlineData("perf_codecs_jbig2.pdf")]
        public void ScannedPagesAreMostlyWhite(string name)
        {
            Jbig2Sample sample;
            byte[] decoded = DecodeCorpus(name, out sample);
            int white = 0;
            foreach (byte b in decoded) if (b == 0xff) white++;
            Assert.True(white > decoded.Length / 2, "white bytes: " + white + " of " + decoded.Length);
        }

        [Fact]
        public void CorpusGlobalsStreamIsAcceptedAlongsideTheImage()
        {
            // The globals of this file hold an extension (comment) segment, which is skipped.
            Jbig2Sample sample = Jbig2TestHelpers.Load("bitmap-p32-eof.pdf");
            Assert.NotNull(sample.Globals);
            Assert.True(sample.Globals.Length > 0);
            byte[] withGlobals = Jbig2TestHelpers.Decode(sample.Data, sample.Globals);
            Assert.Equal(Jbig2CorpusData.ReferenceChecksum, Jbig2TestHelpers.Fnv1a(withGlobals));
        }

        [Fact]
        public void NonStreamGlobalsAreIgnored()
        {
            Jbig2Sample sample = Jbig2TestHelpers.Load("bitmap-p32-eof.pdf");
            var parms = new Dict();
            parms.Set("JBIG2Globals", Name.Get("NotAStream"));
            BaseStream filter = FilterFactory.Create(new EngineStream(sample.Data), "JBIG2Decode", sample.Data.Length, parms);
            Assert.Equal(Jbig2CorpusData.ReferenceChecksum, Jbig2TestHelpers.Fnv1a(filter.GetBytes()));
        }

        [Fact]
        public void GlobalsSegmentsAreProcessedBeforeTheImageSegments()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                // The page information is in the globals, the region in the image stream.
                var globals = new List<byte>();
                AddSegment(globals, 0, 48, PageInfo(8, 1, 0));
                var image = new List<byte>();
                AddSegment(image, 1, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0x81 }));

                var parms = new Dict();
                parms.Set("JBIG2Globals", new EngineStream(globals.ToArray()));
                BaseStream filter = FilterFactory.Create(new EngineStream(image.ToArray()), "JBIG2Decode",
                    image.Count, parms);
                Assert.Equal(new byte[] { 0x7e }, filter.GetBytes());

                // Without the globals the image stream has no page.
                Assert.Throws<Jbig2Error>(() => Jbig2TestHelpers.Decode(image.ToArray(), null));
            });
        }

        private static bool[] Pixels(byte[] packed, int width, int height)
        {
            int rowBytes = (width + 7) / 8;
            var bits = new bool[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    bits[y * width + x] = ((packed[y * rowBytes + (x >> 3)] >> (7 - (x & 7))) & 1) != 0;
            return bits;
        }

        [Theory]
        [MemberData(nameof(Jbig2CorpusData.Extensions), MemberType = typeof(Jbig2CorpusData))]
        public void PdfiumCompositionAndHalftoneExtensionsDecodeToTheReferencePicture(string name)
        {
            Jbig2Sample sample;
            byte[] decoded = DecodeCorpus(name, out sample);
            Jbig2Sample plain;
            byte[] expected = DecodeCorpus("bitmap-halftone.pdf", out plain);
            Assert.Equal(Jbig2CorpusData.ReferenceChecksum, Jbig2TestHelpers.Fnv1a(expected));
            Assert.Equal(PackedSize(sample), decoded.Length);
            Assert.Equal(Pixels(expected, 399, 400), Pixels(decoded, 399, 400));
        }

        // Page with default pixel 0 (white) and the per-region operator override; the decoded output is inverted
        // (a black pixel is a 0 bit). The first region ORs 0xF0, the second one applies the operator under test with 0x3C.
        [Theory]
        [InlineData(0, 0xFC)] // OR
        [InlineData(1, 0x30)] // AND
        [InlineData(2, 0xCC)] // XOR
        [InlineData(3, 0x33)] // XNOR
        [InlineData(4, 0x3C)] // REPLACE
        public void RegionCombinationOperatorsComposeOntoThePage(int op, int expectedPixels)
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(8, 1, 64));
                AddSegment(s, 1, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0xF0 }));
                AddSegment(s, 2, 38, MmrRegion(8, 1, 0, 0, op, new byte[] { 0x3C }));
                Assert.Equal(new byte[] { unchecked((byte)~expectedPixels) }, DecodeBytes(s));
            });
        }

        [Fact]
        public void RegionsOnAPageWithDefaultPixelOneStartFromBlack()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                // Default pixel 1 (bit 2) and operator override (bit 6): AND keeps only the pixels of the region; XNOR
                // of 0x3C with the black page is 0x3C.
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(16, 1, 4 | 64));
                AddSegment(s, 1, 38, MmrRegion(8, 1, 0, 0, 1, new byte[] { 0xA5 }));
                AddSegment(s, 2, 38, MmrRegion(8, 1, 8, 0, 3, new byte[] { 0x3C }));
                Assert.Equal(new byte[] { unchecked((byte)~0xA5), unchecked((byte)~0x3C) }, DecodeBytes(s));
            });
        }

        [Fact]
        public void RegionPixelsPastThePageWidthAreClipped()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                // An 8 wide region at x = 4 on a 10 wide page: only 6 of its pixels land on the page.
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(10, 2, 0));
                AddSegment(s, 1, 38, MmrRegion(8, 1, 4, 0, 0, new byte[] { 0xFF }));
                Assert.Equal(new byte[] { 0xF0, 0x3F, 0xFF, 0xFF }, DecodeBytes(s));
            });
        }

        [Theory]
        [MemberData(nameof(Jbig2CorpusData.Unsupported), MemberType = typeof(Jbig2CorpusData))]
        public void FeaturesMissingInPdfJs311AreReportedAsJbig2Errors(string name)
        {
            Jbig2Sample sample = Jbig2TestHelpers.Load(name);
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => Jbig2TestHelpers.Decode(sample.Data, sample.Globals));
            Assert.StartsWith("JBIG2 error: ", error.Message);
        }

        [Theory]
        [InlineData("bitmap-initially-unknown-size.pdf", "segment end was not found")]
        [InlineData("bitmap-symbol-context-reuse.pdf", "too many symbols")]
        [InlineData("issue3371.pdf", "no page information")]
        [InlineData("jbig2_file_header.pdf", "invalid segment type: 13")]
        [InlineData("bomb_giant.pdf", "invalid page size")]
        public void DamagedOrUnsupportedDataFailsCleanly(string name, string message)
        {
            Jbig2Sample sample = Jbig2TestHelpers.Load(name);
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => Jbig2TestHelpers.Decode(sample.Data, sample.Globals));
            Assert.Contains(message, error.Message);
        }

        [Theory]
        [MemberData(nameof(Jbig2CorpusData.Mmr), MemberType = typeof(Jbig2CorpusData))]
        public void MmrImagesDecodeThroughTheCcittDecoder(string name)
        {
            Jbig2Sample sample;
            byte[] decoded = DecodeCorpus(name, out sample);
            Assert.Equal(399, sample.Width);
            Assert.Equal(400, sample.Height);
            Assert.Equal(PackedSize(sample), decoded.Length);
            Assert.Equal(Jbig2CorpusData.ReferenceChecksum, Jbig2TestHelpers.Fnv1a(decoded));
        }

        [Theory]
        [MemberData(nameof(Jbig2CorpusData.HuffmanRefinement), MemberType = typeof(Jbig2CorpusData))]
        public void HuffmanRefinementIsRejectedLikePdfJs(string name)
        {
            Jbig2Sample sample = Jbig2TestHelpers.Load(name);
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => Jbig2TestHelpers.Decode(sample.Data, sample.Globals));
            Assert.Contains("with Huffman is not supported", error.Message);
        }

        [Fact]
        public void FailedDecodingIsAnExceptionFromTheStreamNotFromCreation()
        {
            Jbig2Sample sample = Jbig2TestHelpers.Load("issue3371.pdf");
            BaseStream filter = FilterFactory.Create(new EngineStream(sample.Data), "JBIG2Decode", sample.Data.Length, null);
            Assert.IsType<Jbig2Stream>(filter);
            Assert.Throws<Jbig2Error>(() => filter.GetBytes());
        }

        // ---- Hand-built streams (segments without arithmetic coding) ----

        private static void Put32(List<byte> list, long v)
        {
            list.Add((byte)(v >> 24));
            list.Add((byte)(v >> 16));
            list.Add((byte)(v >> 8));
            list.Add((byte)v);
        }

        // Segment with the short header form: no referred-to segments, one-byte page association.
        private static void AddSegment(List<byte> stream, int number, int type, byte[] data)
        {
            Put32(stream, number);
            stream.Add((byte)type);
            stream.Add(0); // referred-to count and retain bits
            stream.Add(1); // page association
            Put32(stream, data.Length);
            stream.AddRange(data);
        }

        private static byte[] PageInfo(long width, long height, int flags)
        {
            var d = new List<byte>();
            Put32(d, width);
            Put32(d, height);
            Put32(d, 0);
            Put32(d, 0);
            d.Add((byte)flags);
            d.Add(0);
            d.Add(0);
            return d.ToArray();
        }

        // Immediate generic region with MMR coding: the "MMR data" is just the bytes that the faked decoder returns.
        private static byte[] MmrRegion(long width, long height, long x, long y, int combinationOperator, byte[] mmrData)
        {
            var d = new List<byte>();
            Put32(d, width);
            Put32(d, height);
            Put32(d, x);
            Put32(d, y);
            d.Add((byte)combinationOperator);
            d.Add(1); // MMR
            d.AddRange(mmrData);
            return d.ToArray();
        }

        private static byte[] DecodeBytes(List<byte> stream)
        {
            return Jbig2TestHelpers.Decode(stream.ToArray(), null);
        }

        private static readonly Func<ICcittSource, int, int, bool, Func<int>> RawBytesHook =
            (source, width, height, endOfBlock) => source.Next;

        [Fact]
        public void PageWithoutRegionsIsWhiteOrBlackAccordingToTheDefaultPixel()
        {
            var white = new List<byte>();
            AddSegment(white, 0, 48, PageInfo(10, 3, 0));
            byte[] w = DecodeBytes(white);
            Assert.Equal(new byte[] { 0xff, 0xff, 0xff, 0xff, 0xff, 0xff }, w);

            var black = new List<byte>();
            AddSegment(black, 0, 48, PageInfo(10, 3, 4)); // default pixel value 1
            byte[] b = DecodeBytes(black);
            Assert.Equal(new byte[6], b);
        }

        [Fact]
        public void PageSizeIsHeightTimesPaddedRowBytes()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(17, 5, 0));
            Assert.Equal(3 * 5, DecodeBytes(s).Length);
        }

        [Fact]
        public void EndOfFileSegmentStopsParsing()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(8, 1, 0));
            AddSegment(s, 1, 51, new byte[0]);
            s.AddRange(new byte[] { 0xde, 0xad, 0xbe, 0xef, 0x3f }); // would be an invalid segment type
            Assert.Equal(new byte[] { 0xff }, DecodeBytes(s));
        }

        [Fact]
        public void InvalidSegmentTypeIsRejected()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(8, 1, 0));
            AddSegment(s, 1, 13, new byte[0]);
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => DecodeBytes(s));
            Assert.Contains("invalid segment type: 13", error.Message);
        }

        [Fact]
        public void UnknownSegmentLengthIsOnlyAllowedForGenericRegions()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(8, 1, 0));
            Put32(s, 1);
            s.Add(0); // symbol dictionary
            s.Add(0);
            s.Add(1);
            Put32(s, 0xffffffffL);
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => DecodeBytes(s));
            Assert.Contains("invalid unknown segment length", error.Message);
        }

        [Fact]
        public void InvalidReferredToFlagsAreRejected()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(8, 1, 0));
            Put32(s, 1);
            s.Add(0);
            s.Add(5 << 5); // referred-to count field 5 is reserved
            s.Add(1);
            Put32(s, 0);
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => DecodeBytes(s));
            Assert.Contains("invalid referred-to flags", error.Message);
        }

        [Fact]
        public void PageOfUnknownHeightGrowsWithEndOfStripe()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(16, 0xffffffffL, 0));
            var stripeEnd = new List<byte>();
            Put32(stripeEnd, 4); // last row of the stripe: five rows
            AddSegment(s, 1, 50, stripeEnd.ToArray());
            Assert.Equal(new byte[] { 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff }, DecodeBytes(s));
        }

        [Fact]
        public void PageOfUnknownHeightWithoutStripesIsEmpty()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(16, 0xffffffffL, 0));
            Assert.Empty(DecodeBytes(s));
        }

        [Fact]
        public void HugePageIsRejected()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(100000, 100000, 0));
            Jbig2Error error = Assert.Throws<Jbig2Error>(() => DecodeBytes(s));
            Assert.Contains("invalid page size", error.Message);
        }

        [Fact]
        public void MmrGenericRegionIsDrawnAndInverted()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(8, 2, 0));
                AddSegment(s, 1, 38, MmrRegion(8, 2, 0, 0, 0, new byte[] { 0x80, 0x01 }));
                // Black pixels (1) become 0 in the PDF polarity.
                Assert.Equal(new byte[] { 0x7f, 0xfe }, DecodeBytes(s));
            });
        }

        [Fact]
        public void RegionIsPlacedAtAnyBitOffset()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(16, 3, 0));
                // A 4x1 region (rows are padded to bytes, only the high nibble counts) at x = 6, y = 2.
                AddSegment(s, 1, 38, MmrRegion(4, 1, 6, 2, 0, new byte[] { 0xf0 }));
                // Row 2 gets pixels 6..9 black: 0b00000011 11000000 inverted.
                Assert.Equal(new byte[] { 0xff, 0xff, 0xff, 0xff, 0xfc, 0x3f }, DecodeBytes(s));
            });
        }

        [Fact]
        public void RegionPartlyOutsideThePageIsClipped()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(8, 1, 0));
                AddSegment(s, 1, 38, MmrRegion(8, 3, 4, 0, 0, new byte[] { 0xff, 0xff, 0xff }));
                Assert.Equal(new byte[] { 0xf0 }, DecodeBytes(s));
            });
        }

        [Fact]
        public void XorCombinationCancelsAnIdenticalRegion()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(8, 1, 2 << 3)); // page combination operator XOR
                AddSegment(s, 1, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0xa5 }));
                AddSegment(s, 2, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0x0f }));
                // 0xa5 ^ 0x0f = 0xaa, inverted 0x55.
                Assert.Equal(new byte[] { 0x55 }, DecodeBytes(s));
            });
        }

        [Fact]
        public void RegionCombinationOperatorOverridesThePageOneWhenAllowed()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                // Page operator OR with override allowed; the second region asks for XOR.
                AddSegment(s, 0, 48, PageInfo(8, 1, 64));
                AddSegment(s, 1, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0xff }));
                AddSegment(s, 2, 38, MmrRegion(8, 1, 0, 0, 2, new byte[] { 0x0f }));
                Assert.Equal(new byte[] { 0x0f }, DecodeBytes(s)); // (0xff ^ 0x0f) = 0xf0, inverted
            });
        }

        [Fact]
        public void PageDefaultAndOperatorIsApplied()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                // Default pixel 1 (bit 2), default operator AND (bits 3-4 = 1): a black page ANDed with 0xA5 gives 0xA5.
                var s = new List<byte>();
                AddSegment(s, 0, 48, PageInfo(8, 1, 4 | (1 << 3)));
                AddSegment(s, 1, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0xA5 }));
                Assert.Equal(new byte[] { unchecked((byte)~0xA5) }, DecodeBytes(s));
            });
        }

        [Fact]
        public void RegionBeforePageInformationIsRejected()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                var s = new List<byte>();
                AddSegment(s, 1, 38, MmrRegion(8, 1, 0, 0, 0, new byte[] { 0xff }));
                Assert.Throws<Jbig2Error>(() => DecodeBytes(s));
            });
        }

        [Fact]
        public void MmrDecodeReturnsPackedRowsAndZeroFillsMissingData()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                // 10 pixels wide = 2 bytes per row; the source ends after three bytes, so the rest reads as 0.
                byte[] packed = Jbig2Mmr.Decode(new byte[] { 0xff, 0xc0, 0x80 }, 0, 3, 10, 2, false);
                Assert.Equal(new byte[] { 0xff, 0xc0, 0x80, 0x00 }, packed);
            });
        }

        [Fact]
        public void MmrDecodeHonorsTheDataRange()
        {
            WithMmrHook(RawBytesHook, () =>
            {
                byte[] packed = Jbig2Mmr.Decode(new byte[] { 0x11, 0x22, 0x33, 0x44 }, 1, 3, 8, 2, false);
                Assert.Equal(new byte[] { 0x22, 0x33 }, packed);
            });
        }

        [Fact]
        public void MmrWithEndOfBlockConsumesUpToFiveMoreBytes()
        {
            int calls = 0;
            ICcittSource seen = null;
            WithMmrHook((source, width, height, endOfBlock) =>
            {
                seen = source;
                Assert.True(endOfBlock);
                Assert.Equal(8, width);
                Assert.Equal(1, height);
                return () => { calls++; return source.Next(); };
            }, () =>
            {
                Jbig2Mmr.Decode(new byte[10], 0, 10, 8, 1, true);
            });
            Assert.NotNull(seen);
            // One byte for the row, then the end-of-block lookahead reads 5 more.
            Assert.Equal(6, calls);
        }

        [Fact]
        public void MmrEndOfBlockLookaheadStopsAtTheEndOfData()
        {
            int calls = 0;
            WithMmrHook((source, width, height, endOfBlock) => () => { calls++; return source.Next(); }, () =>
            {
                Jbig2Mmr.Decode(new byte[] { 0xff, 0x00 }, 0, 2, 8, 1, true);
            });
            Assert.Equal(3, calls); // row byte, one lookahead byte, then -1 ends the lookahead
        }

        [Fact]
        public void MmrWithoutEndOfBlockReadsOnlyTheRows()
        {
            int calls = 0;
            WithMmrHook((source, width, height, endOfBlock) => () => { calls++; return source.Next(); }, () =>
            {
                Jbig2Mmr.Decode(new byte[10], 0, 10, 16, 3, false);
            });
            Assert.Equal(6, calls);
        }

        [Fact]
        public void MmrDecodeWithoutHookThrowsAClearError()
        {
            WithMmrHook(null, () =>
            {
                PdfException error = Assert.Throws<PdfException>(() => Jbig2Mmr.Decode(new byte[4], 0, 4, 8, 1, false));
                Assert.Equal("JBIG2 MMR needs the CCITT decoder", error.Message);
            });
        }

        [Fact]
        public void StreamExposesTheSourceAndDecodesOnce()
        {
            var s = new List<byte>();
            AddSegment(s, 0, 48, PageInfo(8, 2, 0));
            BaseStream source = new EngineStream(s.ToArray());
            BaseStream filter = FilterFactory.Create(source, "JBIG2Decode", s.Count, null);
            Assert.Same(source, filter.Source);
            Assert.Equal(new byte[] { 0xff, 0xff }, filter.GetBytes());
            filter.Reset();
            Assert.Equal(new byte[] { 0xff, 0xff }, filter.GetBytes());
        }

        // ---- Huffman tables (Annex B) ----

        private static Reader BitsReader(string bits)
        {
            var bytes = new byte[(bits.Length + 7) / 8 + 1];
            for (int i = 0; i < bits.Length; i++)
            {
                if (bits[i] == '1') bytes[i >> 3] |= (byte)(0x80 >> (i & 7));
            }
            return new Reader(bytes, 0, bytes.Length);
        }

        [Theory]
        [InlineData("00000", 0)]
        [InlineData("00101", 5)]
        [InlineData("01111", 15)]
        [InlineData("1000000000", 16)]
        [InlineData("1000000011", 19)]
        [InlineData("1011111111", 271)]
        [InlineData("110" + "0000000000000000", 272)]
        [InlineData("110" + "0000000000000101", 277)]
        [InlineData("111" + "00000000000000000000000000000000", 65808)]
        [InlineData("111" + "00000000000000000000000000001010", 65818)]
        public void StandardTableB1DecodesRanges(string bits, long expected)
        {
            Assert.Equal(expected, JbigHuffman.GetStandardTable(1).Decode(BitsReader(bits)));
        }

        [Fact]
        public void StandardTableB2HasAnOutOfBandCode()
        {
            HuffmanTable table = JbigHuffman.GetStandardTable(2);
            Assert.Null(table.Decode(BitsReader("111111")));
            Assert.Equal(0, table.Decode(BitsReader("0")));
            Assert.Equal(1, table.Decode(BitsReader("10")));
            Assert.Equal(2, table.Decode(BitsReader("110")));
        }

        [Fact]
        public void StandardTableB3DecodesLowerRangeWithNegativeOffset()
        {
            HuffmanTable table = JbigHuffman.GetStandardTable(3);
            // Lower range line: prefix 11111111 then 32 bits; value = -257 - offset.
            Assert.Equal(-257, table.Decode(BitsReader("11111111" + "00000000000000000000000000000000")));
            Assert.Equal(-267, table.Decode(BitsReader("11111111" + "00000000000000000000000000001010")));
            // First line: prefix 11111110 then 8 bits: -256 + offset.
            Assert.Equal(-256, table.Decode(BitsReader("11111110" + "00000000")));
            Assert.Equal(-1, table.Decode(BitsReader("11111110" + "11111111")));
        }

        [Fact]
        public void StandardTableB4StartsAtOne()
        {
            Assert.Equal(1, JbigHuffman.GetStandardTable(4).Decode(BitsReader("0")));
            Assert.Equal(4, JbigHuffman.GetStandardTable(4).Decode(BitsReader("1110" + "000")));
        }

        [Fact]
        public void StandardTableB14IsASmallSymmetricTable()
        {
            HuffmanTable table = JbigHuffman.GetStandardTable(14);
            Assert.Equal(-2, table.Decode(BitsReader("100")));
            Assert.Equal(-1, table.Decode(BitsReader("101")));
            Assert.Equal(0, table.Decode(BitsReader("0")));
            Assert.Equal(1, table.Decode(BitsReader("110")));
            Assert.Equal(2, table.Decode(BitsReader("111")));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(16)]
        [InlineData(-1)]
        public void UnknownStandardTableIsRejected(int number)
        {
            Assert.Throws<Jbig2Error>(() => JbigHuffman.GetStandardTable(number));
        }

        [Fact]
        public void StandardTablesAreCached()
        {
            Assert.Same(JbigHuffman.GetStandardTable(7), JbigHuffman.GetStandardTable(7));
        }

        [Fact]
        public void HuffmanDecodingFailsOnTruncatedData()
        {
            var empty = new Reader(new byte[0], 0, 0);
            Assert.Throws<Jbig2Error>(() => JbigHuffman.GetStandardTable(1).Decode(empty));
        }

        [Fact]
        public void ReaderReadsBitsMostSignificantFirstAndAligns()
        {
            var reader = new Reader(new byte[] { 0xa5, 0xff }, 0, 2);
            Assert.Equal(1, reader.ReadBit());
            Assert.Equal(0, reader.ReadBit());
            Assert.Equal(0x9, reader.ReadBits(4)); // 1010 0101 -> after 2 bits: 1001
            reader.ByteAlign();
            Assert.Equal(0xff, reader.ReadBits(8));
            Assert.Throws<Jbig2Error>(() => reader.ReadBit());
            Assert.Equal(-1, reader.Next());
        }

        [Fact]
        public void CustomTablesSegmentIsDecoded()
        {
            // Table with lowest 0, highest 4, no OOB: flags = (prefix bits - 1) << 1 | (range bits - 1) << 4.
            // HTPS = 2 bits, HTRS = 2 bits -> flags 0x12. Lines: 0..1 (range length 0, prefix length 1) and ...
            var data = new List<byte> { 0x12 };
            Put32(data, 0);
            Put32(data, 2);
            // Normal line [0]: prefix length 1, range length 1 (covers 0..1) -> 01 01; then currentRangeLow = 2 >= 2.
            // Lower range line: prefix length 2 -> 10; upper range line: prefix length 2 -> 10. Bits: 0101 1010.
            data.Add(0x5a);
            data.Add(0);
            HuffmanTable table = JbigHuffman.DecodeTablesSegment(data.ToArray(), 0, data.Count);
            // Prefix codes: length 1 -> "0"; the two length-2 lines get "10" (lower) and "11" (upper).
            Assert.Equal(0, table.Decode(BitsReader("0" + "0")));
            Assert.Equal(1, table.Decode(BitsReader("0" + "1")));
            Assert.Equal(-1, table.Decode(BitsReader("10" + "00000000000000000000000000000000")));
            Assert.Equal(2, table.Decode(BitsReader("11" + "00000000000000000000000000000000")));
        }
    }
}
