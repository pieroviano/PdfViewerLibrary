// End-to-end tests: stream dictionaries parsed by Parser, filters created through FilterFactory.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    // The filter registry is process-wide and ParserTests unregisters built-ins, hence the shared collection.
    [Collection("FilterFactory")]
    public class FilterPipelineTests
    {
        public FilterPipelineTests()
        {
            BuiltIns.RegisterBasicFilters();
        }

        private static byte[] Decode(string dict, byte[] data)
        {
            return FilterTestUtil.ParseStream(dict, data).GetBytes();
        }

        private static byte[] AsciiHex(byte[] data)
        {
            var sb = new StringBuilder();
            foreach (byte b in data) sb.Append(b.ToString("X2")).Append(sb.Length % 61 == 0 ? "\n" : string.Empty);
            return FilterTestUtil.Bytes(sb + ">");
        }

        [Fact]
        public void BuiltIns_AreRegisteredUnderCanonicalAndAbbreviatedNames()
        {
            foreach (string name in new[]
            {
                "FlateDecode", "Fl", "LZWDecode", "LZW", "ASCII85Decode", "A85", "ASCIIHexDecode", "AHx", "RunLengthDecode", "RL",
            })
            {
                Assert.True(FilterFactory.IsRegistered(name), name);
            }
        }

        [Fact]
        public void Flate_Single()
        {
            byte[] data = FilterTestUtil.Text(5000);
            Assert.Equal(data, Decode("/Filter /FlateDecode", FilterTestUtil.Zlib(data)));
            Assert.Equal(data, Decode("/Filter /Fl", FilterTestUtil.Zlib(data)));
        }

        [Fact]
        public void Flate_FilterArray_AsciiHexThenFlate()
        {
            byte[] data = FilterTestUtil.Text(3000, 2);
            byte[] enc = AsciiHex(FilterTestUtil.Zlib(data));
            Assert.Equal(data, Decode("/Filter [/ASCIIHexDecode /FlateDecode]", enc));
            Assert.Equal(data, Decode("/Filter [/AHx /Fl]", enc));
        }

        [Fact]
        public void FilterArray_Ascii85ThenLzwThenRunLength()
        {
            byte[] data = FilterTestUtil.Text(2000, 6);
            var rl = new List<byte>();
            for (int i = 0; i < data.Length; i += 100)
            {
                int n = Math.Min(100, data.Length - i);
                rl.Add((byte)(n - 1));
                for (int k = 0; k < n; k++) rl.Add(data[i + k]);
            }
            rl.Add(128);
            byte[] lzw = LzwStreamTests.Encode(rl.ToArray(), 1);
            string a85 = EncodeA85(lzw) + "~>";
            Assert.Equal(data, Decode("/Filter [/A85 /LZW /RL]", FilterTestUtil.Bytes(a85)));
        }

        private static string EncodeA85(byte[] data)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < data.Length; i += 4)
            {
                int n = Math.Min(4, data.Length - i);
                long v = 0;
                for (int k = 0; k < 4; k++) v = (v << 8) | (k < n ? data[i + k] : (byte)0);
                var chars = new char[5];
                for (int k = 4; k >= 0; k--)
                {
                    chars[k] = (char)(v % 85 + 33);
                    v /= 85;
                }
                sb.Append(chars, 0, n + 1);
            }
            return sb.ToString();
        }

        [Fact]
        public void Flate_WithPngPredictor_ThroughDecodeParms()
        {
            int columns = 20, rows = 30, colors = 3;
            int rowBytes = columns * colors;
            byte[] raw = FilterTestUtil.Random(rowBytes * rows, 4);
            var filtered = new List<byte>();
            for (int r = 0; r < rows; r++)
            {
                filtered.Add(2); // Up
                for (int i = 0; i < rowBytes; i++)
                {
                    int up = r > 0 ? raw[(r - 1) * rowBytes + i] : 0;
                    filtered.Add((byte)(raw[r * rowBytes + i] - up));
                }
            }
            byte[] z = FilterTestUtil.Zlib(filtered.ToArray());
            string dict = "/Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /Columns 20 /BitsPerComponent 8 >>";
            Assert.Equal(raw, Decode(dict, z));
        }

        [Fact]
        public void Flate_WithTiffPredictor_ThroughDecodeParmsArray()
        {
            byte[] raw = { 10, 20, 30, 11, 22, 33, 10, 22, 34 };
            byte[] diff = { 10, 20, 30, 1, 2, 3, 255, 0, 1 };
            byte[] enc = AsciiHex(FilterTestUtil.Zlib(diff));
            string dict = "/Filter [/ASCIIHexDecode /FlateDecode] /DecodeParms [null << /Predictor 2 /Colors 3 /Columns 3 >>]";
            Assert.Equal(raw, Decode(dict, enc));
        }

        [Fact]
        public void Flate_WithPredictorOne_IsNotWrapped()
        {
            byte[] data = FilterTestUtil.Text(300);
            BaseStream s = FilterTestUtil.ParseStream("/Filter /FlateDecode /DecodeParms << /Predictor 1 >>", FilterTestUtil.Zlib(data));
            Assert.IsType<FlateStream>(s);
            Assert.Equal(data, s.GetBytes());
        }

        [Fact]
        public void Flate_WithPredictor_IsWrappedInAPredictorStream()
        {
            BaseStream s = FilterTestUtil.ParseStream("/Filter /FlateDecode /DecodeParms << /Predictor 12 /Columns 2 >>",
                FilterTestUtil.Zlib(new byte[] { 2, 1, 2 }));
            Assert.IsType<PredictorStream>(s);
            Assert.IsType<FlateStream>(s.Source);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Lzw_EarlyChangeFromDecodeParms(int earlyChange)
        {
            byte[] data = FilterTestUtil.Text(8000, 5 + earlyChange);
            byte[] enc = LzwStreamTests.Encode(data, earlyChange);
            string dict = "/Filter /LZWDecode /DecodeParms << /EarlyChange " + earlyChange + " >>";
            Assert.Equal(data, Decode(dict, enc));
        }

        [Fact]
        public void Lzw_DefaultEarlyChangeIsOne()
        {
            byte[] data = FilterTestUtil.Text(8000, 12);
            Assert.Equal(data, Decode("/Filter /LZWDecode", LzwStreamTests.Encode(data, 1)));
            Assert.Equal(data, Decode("/Filter /LZWDecode /DecodeParms << /Columns 4 >>", LzwStreamTests.Encode(data, 1)));
        }

        [Fact]
        public void Lzw_WithPredictor()
        {
            byte[] diff = { 5, 1, 1, 1, 7, 2, 2, 2 };
            byte[] enc = LzwStreamTests.Encode(diff, 1);
            string dict = "/Filter /LZW /DecodeParms << /Predictor 2 /Columns 4 /EarlyChange 1 >>";
            Assert.Equal(new byte[] { 5, 6, 7, 8, 7, 9, 11, 13 }, Decode(dict, enc));
        }

        [Fact]
        public void Lzw_EarlyChangeWithoutOtherParams_StillWrapsInPredictorStreamOnlyWhenNeeded()
        {
            BaseStream s = FilterTestUtil.ParseStream("/Filter /LZWDecode /DecodeParms << /EarlyChange 0 >>",
                LzwStreamTests.Encode(new byte[] { 1, 2, 3 }, 0));
            Assert.IsType<LzwStream>(s);
        }

        [Fact]
        public void RunLength_Abbreviation()
        {
            Assert.Equal(FilterTestUtil.Bytes("abxxx"), Decode("/Filter /RL", new byte[] { 1, (byte)'a', (byte)'b', 254, (byte)'x', 128 }));
        }

        [Fact]
        public void UnsupportedPredictor_YieldsAnEmptyNullStream()
        {
            var warnings = new List<string>();
            Action<string> handler = warnings.Add;
            PdfLog.Warning += handler;
            try
            {
                BaseStream s = FilterTestUtil.ParseStream("/Filter /FlateDecode /DecodeParms << /Predictor 9 >>", FilterTestUtil.Zlib(new byte[] { 1, 2 }));
                Assert.IsType<NullStream>(s);
                Assert.Contains(warnings, w => w.Contains("Unsupported predictor: 9"));
            }
            finally
            {
                PdfLog.Warning -= handler;
            }
        }

        [Fact]
        public void BadFlateHeader_YieldsANullStream()
        {
            BaseStream s = FilterTestUtil.ParseStream("/Filter /FlateDecode", new byte[] { 1, 2, 3, 4 });
            Assert.IsType<NullStream>(s);
        }

        [Fact]
        public void ZeroLength_IsAnEmptyNullStream()
        {
            string text = "<< /Length 0 /Filter /FlateDecode >>\nstream\n\nendstream";
            var s = (BaseStream)new Parser(new Lexer(new StringStream(text)), null, true).GetObj();
            Assert.Empty(s.GetBytes());
        }

        // ------------------------------------------------------------------ real file

        [Fact]
        public void Corpus_SixEncodingsOfTheSameImageDecodeIdentically()
        {
            // perf_codecs_legacy_filters.pdf holds one 600x390 RGB image as LZW+TIFF predictor, LZW, RunLength,
            // ASCII85+Flate, ASCIIHex and ASCII85+LZW.
            byte[] pdf = FilterTestUtil.ReadCorpusFile("perf_codecs_legacy_filters.pdf");
            string text = FilterTestUtil.Str(pdf);
            var filters = new List<string>();
            var decoded = new List<byte[]>();
            foreach (Match m in Regex.Matches(text, @"<</Type /XObject /Subtype /Image"))
            {
                var stream = new Stream(pdf, m.Index, pdf.Length - m.Index);
                var parsed = (BaseStream)new Parser(new Lexer(stream), null, true).GetObj();
                filters.Add(Regex.Match(text.Substring(m.Index, 400), @"/Filter\s*(\[[^\]]*\]|/\w+)").Groups[1].Value);
                decoded.Add(parsed.GetBytes());
            }

            Assert.Equal(6, decoded.Count);
            Assert.Contains("/RunLengthDecode", filters);
            Assert.Contains("/ASCIIHexDecode", filters);
            for (int i = 0; i < decoded.Count; i++)
            {
                Assert.True(decoded[i].Length == 600 * 390 * 3, filters[i] + " decoded to " + decoded[i].Length + " bytes");
                Assert.Equal(FilterTestUtil.Str(decoded[0]), FilterTestUtil.Str(decoded[i]));
            }
            // The picture is not blank.
            var distinct = new HashSet<byte>(decoded[0]);
            Assert.True(distinct.Count > 50);
        }
    }
}
