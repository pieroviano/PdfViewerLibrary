// Tests for the CCITT fax decoder ported from pdf.js v3.11.174 src/core/ccitt.js and ccitt_stream.js (Apache-2.0).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Filters
{
    public class CcittFaxTests
    {
        // ---- helpers -------------------------------------------------------------------------------------------

        private static bool[][] RandomImage(int seed, int rows, int cols)
        {
            var rnd = new Random(seed);
            var image = new bool[rows][];
            for (int r = 0; r < rows; r++)
            {
                var row = new bool[cols];
                if (r == 1) { image[r] = row; continue; }                       // all white
                if (r == 2) { for (int x = 0; x < cols; x++) row[x] = true; image[r] = row; continue; } // all black
                int pos = 0;
                bool black = rnd.Next(4) == 0;
                while (pos < cols)
                {
                    int len = rnd.Next(3) == 0 ? rnd.Next(1, Math.Max(2, cols / 2)) : rnd.Next(1, 9);
                    for (int i = 0; i < len && pos < cols; i++) row[pos++] = black;
                    black = !black;
                }
                // Make some rows resemble the previous one so that vertical modes occur.
                if (r > 3 && rnd.Next(2) == 0)
                {
                    Array.Copy(image[r - 1], row, cols);
                    int p = rnd.Next(cols);
                    row[p] = !row[p];
                }
                image[r] = row;
            }
            return image;
        }

        private static byte[] G4(bool[][] rows, int cols, bool eofb = true, bool align = false)
        {
            var w = new BitWriter();
            bool[] reference = CcittTestEncoder.AllWhite(cols);
            foreach (bool[] row in rows)
            {
                w.Write(CcittTestEncoder.Row2D(row, reference));
                if (align) w.AlignByte();
                reference = row;
            }
            if (eofb) w.Write(CcittTestEncoder.Eol + CcittTestEncoder.Eol);
            return w.ToArray();
        }

        private static byte[] G3(bool[][] rows, bool eol, bool align = false, int rtc = 6)
        {
            var w = new BitWriter();
            foreach (bool[] row in rows)
            {
                if (eol)
                {
                    // With byte alignment the EOL (and so the line) starts on a byte boundary.
                    if (align) w.AlignByte();
                    w.Write(CcittTestEncoder.Eol);
                }
                w.Write(CcittTestEncoder.Row1D(row));
                if (align && !eol) w.AlignByte();
            }
            for (int i = 0; i < rtc; i++) w.Write(CcittTestEncoder.Eol);
            return w.ToArray();
        }

        // K > 0: every row is preceded by EOL + a tag bit (1 = 1D, 0 = 2D relative to the previous row).
        private static byte[] G3Mixed(bool[][] rows, int cols, int k, bool align = false)
        {
            var w = new BitWriter();
            bool[] reference = CcittTestEncoder.AllWhite(cols);
            for (int r = 0; r < rows.Length; r++)
            {
                if (align) w.AlignByte();
                w.Write(CcittTestEncoder.Eol);
                if (r % k == 0)
                {
                    w.Write("1");
                    w.Write(CcittTestEncoder.Row1D(rows[r]));
                }
                else
                {
                    w.Write("0");
                    w.Write(CcittTestEncoder.Row2D(rows[r], reference));
                }
                reference = rows[r];
            }
            for (int i = 0; i < 6; i++) { w.Write(CcittTestEncoder.Eol); w.Write("1"); }
            return w.ToArray();
        }

        private static byte[] Decode(byte[] data, CcittFaxOptions options, out List<string> messages)
        {
            var log = new List<string>();
            // PdfLog is process-wide and other test classes may run in parallel: keep only the decoder's messages.
            Action<string> handler = m =>
            {
                if (m.StartsWith("bad ") || m.StartsWith("Bad two dim") || m.StartsWith("row is wrong")
                    || m.StartsWith("invalid code"))
                {
                    lock (log) log.Add(m);
                }
            };
            PdfLog.Info += handler;
            try
            {
                int pos = 0;
                var decoder = new CcittFaxDecoder(() => pos < data.Length ? data[pos++] : -1, options);
                var output = new List<byte>();
                int c;
                while ((c = decoder.ReadNextChar()) != -1) output.Add((byte)c);
                messages = log;
                return output.ToArray();
            }
            finally
            {
                PdfLog.Info -= handler;
            }
        }

        // For Group 3 data ending with the six EOLs of an RTC: the decoder reads them as (invalid) rows and logs it.
        private static byte[] DecodeLoose(byte[] data, CcittFaxOptions options)
        {
            List<string> messages;
            return Decode(data, options, out messages);
        }

        private static byte[] Decode(byte[] data, CcittFaxOptions options)
        {
            List<string> messages;
            byte[] result = Decode(data, options, out messages);
            // After the EOFB of a Group 4 image the decoder reads its second EOL as a 2D code: one expected message.
            if (options.K < 0 && options.EndOfBlock) messages.Remove("Bad two dim code");
            Assert.True(messages.Count == 0, string.Join(" | ", messages.ToArray()));
            return result;
        }

        // The decoder may emit trailing bytes of a final empty row after the end-of-block code, so only a prefix
        // of the expected length is compared.
        private static void AssertImage(byte[] expected, byte[] actual, int bpr)
        {
            Assert.True(actual.Length >= expected.Length, "decoded " + actual.Length + " bytes, expected " + expected.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                {
                    Assert.Fail("byte " + i + " (row " + i / bpr + ", column byte " + i % bpr + "): expected 0x"
                        + expected[i].ToString("x2") + " got 0x" + actual[i].ToString("x2"));
                }
            }
        }

        // The decoder (like pdf.js) sets its end-of-data flag while decoding the last row when it meets an aligned RTC,
        // and then returns -1 straight after the first byte of that row: only that byte of the last row is emitted.
        private static byte[] WithLastRowTruncated(byte[] packed, int bpr)
        {
            var copy = new byte[packed.Length - bpr + 1];
            Array.Copy(packed, copy, copy.Length);
            return copy;
        }

        // ---- code tables ---------------------------------------------------------------------------------------

        [Theory]
        [InlineData(0, false, "00110101")]
        [InlineData(1, false, "000111")]
        [InlineData(2, false, "0111")]
        [InlineData(13, false, "000011")]
        [InlineData(63, false, "00110100")]
        [InlineData(64, false, "1101100110101")]
        [InlineData(1728, false, "01001101100110101")]
        [InlineData(1792, false, "0000000100000110101")]
        [InlineData(2560, false, "00000001111100110101")]
        [InlineData(0, true, "0000110111")]
        [InlineData(1, true, "010")]
        [InlineData(2, true, "11")]
        [InlineData(63, true, "000001100111")]
        [InlineData(64, true, "00000011110000110111")]
        [InlineData(1728, true, "00000011001010000110111")]
        [InlineData(2560, true, "0000000111110000110111")]
        public void TableCodesMatchTheStandardCodeWords(int run, bool black, string expected)
        {
            Assert.Equal(expected, CcittTestEncoder.RunCode(run, black));
        }

        // ---- Group 4 -------------------------------------------------------------------------------------------

        [Fact]
        public void G4_DecodesAHandBuiltImage()
        {
            // 8 columns. Row 1: 3 white, 2 black, 3 white = horizontal(3W, 2B) then V0 for the end of the line.
            // Row 2 is identical: V0 (a1 = 3), V0 (a1 = 5), V0 (end).
            var w = new BitWriter();
            w.Write("001" + "1000" + "11" + "1");
            w.Write("1" + "1" + "1");
            w.Write(CcittTestEncoder.Eol + CcittTestEncoder.Eol);
            byte[] decoded = Decode(w.ToArray(), new CcittFaxOptions { K = -1, Columns = 8 });
            Assert.True(decoded.Length >= 2);
            Assert.Equal(0xE7, decoded[0]);   // 11100111: black pixels are 0
            Assert.Equal(0xE7, decoded[1]);
        }

        [Theory]
        [InlineData(1, 8)]
        [InlineData(2, 37)]
        [InlineData(3, 64)]
        [InlineData(4, 200)]
        [InlineData(5, 1)]
        [InlineData(6, 7)]
        public void G4_DecodesSyntheticRows(int seed, int cols)
        {
            bool[][] image = RandomImage(seed, 20, cols);
            byte[] decoded = Decode(G4(image, cols), new CcittFaxOptions { K = -1, Columns = cols });
            AssertImage(CcittTestEncoder.Pack(image, cols), decoded, (cols + 7) / 8);
        }

        [Fact]
        public void G4_LongRunsUseMakeUpCodes()
        {
            const int cols = 5000;
            var rows = new bool[3][];
            rows[0] = new bool[cols];
            for (int x = 100; x < 4400; x++) rows[0][x] = true;     // black run of 4300 = 2560 + makeup + terminating
            rows[1] = new bool[cols];
            for (int x = 2000; x < 2100; x++) rows[1][x] = true;
            rows[2] = (bool[])rows[0].Clone();
            byte[] decoded = Decode(G4(rows, cols), new CcittFaxOptions { K = -1, Columns = cols });
            AssertImage(CcittTestEncoder.Pack(rows, cols), decoded, (cols + 7) / 8);
        }

        [Fact]
        public void G4_RowsOptionLimitsTheOutputWhenThereIsNoEndOfBlock()
        {
            const int cols = 40;
            bool[][] image = RandomImage(9, 10, cols);
            byte[] data = G4(image, cols, eofb: false);
            byte[] decoded = Decode(data, new CcittFaxOptions { K = -1, Columns = cols, Rows = 10, EndOfBlock = false });
            Assert.Equal(CcittTestEncoder.Pack(image, cols), decoded);
        }

        [Fact]
        public void G4_ByteAlignedRows()
        {
            const int cols = 50;
            bool[][] image = RandomImage(11, 12, cols);
            byte[] data = G4(image, cols, eofb: false, align: true);
            byte[] decoded = Decode(data, new CcittFaxOptions
            {
                K = -1, Columns = cols, Rows = 12, EndOfBlock = false, EncodedByteAlign = true,
            });
            Assert.Equal(CcittTestEncoder.Pack(image, cols), decoded);
        }

        [Fact]
        public void G4_AlignedDataDecodesDifferentlyWithoutEncodedByteAlign()
        {
            const int cols = 50;
            bool[][] image = RandomImage(11, 12, cols);
            byte[] data = G4(image, cols, eofb: false, align: true);
            List<string> messages;
            byte[] decoded = Decode(data, new CcittFaxOptions { K = -1, Columns = cols, Rows = 12, EndOfBlock = false },
                out messages);
            Assert.NotEqual(CcittTestEncoder.Pack(image, cols), decoded);
        }

        // ---- BlackIs1 ------------------------------------------------------------------------------------------

        [Fact]
        public void BlackIs1_InvertsEveryOutputByte()
        {
            const int cols = 45;
            bool[][] image = RandomImage(21, 15, cols);
            byte[] data = G4(image, cols);
            byte[] normal = Decode(data, new CcittFaxOptions { K = -1, Columns = cols });
            byte[] inverted = Decode(data, new CcittFaxOptions { K = -1, Columns = cols, BlackIs1 = true });
            Assert.Equal(normal.Length, inverted.Length);
            for (int i = 0; i < normal.Length; i++) Assert.Equal((byte)(normal[i] ^ 0xff), inverted[i]);
            AssertImage(CcittTestEncoder.Pack(image, cols, true), inverted, (cols + 7) / 8);
        }

        // ---- Group 3 1D ----------------------------------------------------------------------------------------

        [Theory]
        [InlineData(31, 8)]
        [InlineData(32, 33)]
        [InlineData(33, 200)]
        public void G3_1D_WithEolBeforeEveryRow(int seed, int cols)
        {
            bool[][] image = RandomImage(seed, 14, cols);
            byte[] decoded = DecodeLoose(G3(image, eol: true), new CcittFaxOptions { K = 0, Columns = cols, EndOfLine = true });
            AssertImage(CcittTestEncoder.Pack(image, cols), decoded, (cols + 7) / 8);
        }

        [Fact]
        public void G3_1D_WithoutEolAndWithRowsLimit()
        {
            const int cols = 29;
            bool[][] image = RandomImage(41, 9, cols);
            byte[] data = G3(image, eol: false, rtc: 0);
            byte[] decoded = Decode(data, new CcittFaxOptions { K = 0, Columns = cols, Rows = 9, EndOfBlock = false });
            Assert.Equal(CcittTestEncoder.Pack(image, cols), decoded);
        }

        [Fact]
        public void G3_1D_ByteAlignedRowsWithoutEol()
        {
            const int cols = 60;
            bool[][] image = RandomImage(42, 10, cols);
            byte[] data = G3(image, eol: false, align: true, rtc: 0);
            byte[] decoded = Decode(data, new CcittFaxOptions
            {
                K = 0, Columns = cols, Rows = 10, EndOfBlock = false, EncodedByteAlign = true,
            });
            Assert.Equal(CcittTestEncoder.Pack(image, cols), decoded);
        }

        [Fact]
        public void G3_1D_ByteAlignedEolTerminatedRows()
        {
            const int cols = 60;
            bool[][] image = RandomImage(43, 10, cols);
            byte[] data = G3(image, eol: true, align: true);
            byte[] decoded = DecodeLoose(data, new CcittFaxOptions
            {
                K = 0, Columns = cols, EndOfLine = true, EncodedByteAlign = true,
            });
            Assert.Equal(WithLastRowTruncated(CcittTestEncoder.Pack(image, cols), 8), decoded);
        }

        [Fact]
        public void G3_1D_LeadingFillBitsBeforeTheFirstEolAreSkipped()
        {
            const int cols = 16;
            bool[][] image = RandomImage(44, 5, cols);
            byte[] data = G3(image, eol: true);
            var padded = new byte[data.Length + 2];
            Array.Copy(data, 0, padded, 2, data.Length);
            byte[] decoded = DecodeLoose(padded, new CcittFaxOptions { K = 0, Columns = cols, EndOfLine = true });
            AssertImage(CcittTestEncoder.Pack(image, cols), decoded, 2);
        }

        // ---- Group 3 2D ----------------------------------------------------------------------------------------

        [Theory]
        [InlineData(51, 40, 2)]
        [InlineData(52, 100, 4)]
        [InlineData(53, 9, 3)]
        public void G3_2D_MixesOneAndTwoDimensionalRows(int seed, int cols, int k)
        {
            bool[][] image = RandomImage(seed, 16, cols);
            byte[] decoded = DecodeLoose(G3Mixed(image, cols, k), new CcittFaxOptions { K = k, Columns = cols, EndOfLine = true });
            AssertImage(CcittTestEncoder.Pack(image, cols), decoded, (cols + 7) / 8);
        }

        [Fact]
        public void G3_2D_ByteAligned()
        {
            const int cols = 40;
            bool[][] image = RandomImage(54, 10, cols);
            byte[] decoded = DecodeLoose(G3Mixed(image, cols, 3, align: true), new CcittFaxOptions
            {
                K = 3, Columns = cols, EndOfLine = true, EncodedByteAlign = true,
            });
            Assert.Equal(WithLastRowTruncated(CcittTestEncoder.Pack(image, cols), 5), decoded);
        }

        // ---- failure cases -------------------------------------------------------------------------------------

        [Fact]
        public void InvalidCodesAreReportedAndDecodingEnds()
        {
            // 0000001 is no valid 2D code.
            var w = new BitWriter();
            w.Write("0000001" + "0000000000");
            List<string> messages;
            byte[] decoded = Decode(w.ToArray(), new CcittFaxOptions { K = -1, Columns = 16 }, out messages);
            Assert.Contains("Bad two dim code", messages);
            Assert.NotNull(decoded);
        }

        [Fact]
        public void EmptyInputProducesAtMostOneByte()
        {
            byte[] decoded = Decode(new byte[0], new CcittFaxOptions { K = -1, Columns = 16 }, out List<string> _);
            Assert.True(decoded.Length <= 1);
        }

        [Fact]
        public void NullSourceIsRejected()
        {
            Assert.Throws<ArgumentException>(() => new CcittFaxDecoder(null));
        }

        [Fact]
        public void NegativeColumnsAreRejected()
        {
            Assert.Throws<FormatException>(() => new CcittFaxDecoder(() => -1, new CcittFaxOptions { Columns = -5 }));
        }

        [Fact]
        public void ZeroColumnsSelectTheDefault1728()
        {
            bool[][] image = RandomImage(61, 4, 1728);
            byte[] decoded = Decode(G4(image, 1728), new CcittFaxOptions { K = -1, Columns = 0 });
            AssertImage(CcittTestEncoder.Pack(image, 1728), decoded, 216);
        }

        // ---- CcittFaxStream and the filter registry -----------------------------------------------------------

        private static Dict Params(int k, int cols, int rows = 0, bool blackIs1 = false, bool? endOfBlock = null)
        {
            var d = new Dict();
            d.Set("K", k);
            d.Set("Columns", cols);
            if (rows > 0) d.Set("Rows", rows);
            if (blackIs1) d.Set("BlackIs1", true);
            if (endOfBlock.HasValue) d.Set("EndOfBlock", endOfBlock.Value);
            return d;
        }

        private static byte[] ReadAll(BaseStream stream)
        {
            ArraySegment<byte> seg = stream.GetBytesSegment();
            var bytes = new byte[seg.Count];
            Array.Copy(seg.Array, seg.Offset, bytes, 0, seg.Count);
            return bytes;
        }

        [Fact]
        public void Stream_DecodesAndExposesTheSourceDict()
        {
            const int cols = 30;
            bool[][] image = RandomImage(71, 8, cols);
            var dict = new Dict();
            var source = new PdfViewerLibrary.Engine.Core.Stream(G4(image, cols), 0, -1, dict);
            var stream = new CcittFaxStream(source, 0, Params(-1, cols));
            Assert.Same(dict, stream.Dict);
            Assert.Same(source, stream.Source);
            AssertImage(CcittTestEncoder.Pack(image, cols), ReadAll(stream), 4);
        }

        [Fact]
        public void Stream_WithoutParamsUsesG3WithDefaultColumns()
        {
            bool[][] image = RandomImage(72, 3, 1728);
            var source = new PdfViewerLibrary.Engine.Core.Stream(G3(image, eol: true), 0, -1, new Dict());
            var stream = new CcittFaxStream(source, 0, null);
            AssertImage(CcittTestEncoder.Pack(image, 1728), ReadAll(stream), 216);
        }

        [Fact]
        public void Stream_HonoursBlackIs1AndEndOfBlockParameters()
        {
            const int cols = 24;
            bool[][] image = RandomImage(73, 6, cols);
            var source = new PdfViewerLibrary.Engine.Core.Stream(G4(image, cols, eofb: false), 0, -1, new Dict());
            var stream = new CcittFaxStream(source, 0, Params(-1, cols, rows: 6, blackIs1: true, endOfBlock: false));
            Assert.Equal(CcittTestEncoder.Pack(image, cols, true), ReadAll(stream));
        }

        [Fact]
        public void FilterFactory_CreatesTheCcittFilterAlsoForTheInlineAbbreviation()
        {
            const int cols = 20;
            bool[][] image = RandomImage(74, 5, cols);
            byte[] data = G4(image, cols);
            foreach (string name in new[] { "CCITTFaxDecode", "CCF" })
            {
                var source = new PdfViewerLibrary.Engine.Core.Stream(data, 0, -1, new Dict());
                BaseStream filtered = FilterFactory.Create(source, name, null, Params(-1, cols));
                Assert.IsType<CcittFaxStream>(filtered);
                AssertImage(CcittTestEncoder.Pack(image, cols), ReadAll(filtered), 3);
            }
        }

        // ---- corpus --------------------------------------------------------------------------------------------

        private static string CorpusDir()
        {
            string root = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
            if (string.IsNullOrEmpty(root)) root = @"C:\CommonLibrary\_PortSources\pdf.js";
            string dir = Path.Combine(root, Path.Combine("test", "pdfs"));
            if (!Directory.Exists(dir))
            {
                throw new DirectoryNotFoundException("The pdf.js corpus was not found at '" + dir
                    + "'. Set PDFENGINE_PDFJS_DIR to the pdf.js checkout.");
            }
            return dir;
        }

        private sealed class CcittImage
        {
            public string File;
            public int Offset;
            public byte[] Data;
            public int Columns = 1728;
            public int Rows;
            public int Height;
            public int K;
            public bool BlackIs1, EndOfLine, ByteAlign;
            public bool EndOfBlock = true;
        }

        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        // Finds the CCITT image streams by scanning the file bytes: object header, dictionary, then raw stream data.
        private static List<CcittImage> FindCcittImages(string path)
        {
            byte[] bytes = System.IO.File.ReadAllBytes(path);
            string text = Latin1.GetString(bytes);
            var result = new List<CcittImage>();
            int from = 0;
            while (true)
            {
                int hit = text.IndexOf("CCITTFaxDecode", from, StringComparison.Ordinal);
                if (hit < 0) break;
                from = hit + 1;
                int winStart = Math.Max(0, hit - 3000);
                int objStart = -1;
                foreach (Match m in Regex.Matches(text.Substring(winStart, hit - winStart), @"\d+ \d+ obj"))
                {
                    objStart = winStart + m.Index;
                }
                if (objStart < 0) continue;
                Match st = Regex.Match(text.Substring(hit, Math.Min(3000, text.Length - hit)), @">>\s*stream(\r\n|\n|\r)");
                if (!st.Success) continue;
                string dict = text.Substring(objStart, hit + st.Index + 2 - objStart);
                Match parms = Regex.Match(dict, @"/DecodeParms\s+(\d+)\s+0\s+R");
                if (parms.Success)
                {
                    Match target = Regex.Match(text, @"(^|[\r\n])" + parms.Groups[1].Value + @" 0 obj(.*?)endobj", RegexOptions.Singleline);
                    if (target.Success) dict += target.Groups[2].Value;
                }
                if (Regex.IsMatch(dict, @"/Filter\s*\[")) continue;
                if (!Regex.IsMatch(dict, @"/Subtype\s*/Image")) continue;
                int dataStart = hit + st.Index + st.Length;
                int end = text.IndexOf("endstream", dataStart, StringComparison.Ordinal);
                if (end < 0) continue;
                Match len = Regex.Match(dict, @"/Length\s+(\d+)(?![\d])(?!\s+\d+\s+R)");
                int length = len.Success ? int.Parse(len.Groups[1].Value) : end - dataStart;
                if (dataStart + length > bytes.Length) length = end - dataStart;
                var img = new CcittImage { File = Path.GetFileName(path), Offset = hit };
                img.Data = new byte[length];
                Array.Copy(bytes, dataStart, img.Data, 0, length);
                Match h = Regex.Match(dict, @"/Height\s+(\d+)");
                if (!h.Success) continue;
                img.Height = int.Parse(h.Groups[1].Value);
                Match c = Regex.Match(dict, @"/Columns\s+(\d+)");
                if (c.Success) img.Columns = int.Parse(c.Groups[1].Value);
                Match r = Regex.Match(dict, @"/Rows\s+(\d+)");
                if (r.Success) img.Rows = int.Parse(r.Groups[1].Value);
                Match k = Regex.Match(dict, @"/K\s+(-?\d+)");
                if (k.Success) img.K = int.Parse(k.Groups[1].Value);
                img.BlackIs1 = Regex.IsMatch(dict, @"/BlackIs1\s+true");
                img.EndOfLine = Regex.IsMatch(dict, @"/EndOfLine\s+true");
                img.ByteAlign = Regex.IsMatch(dict, @"/EncodedByteAlign\s+true");
                img.EndOfBlock = !Regex.IsMatch(dict, @"/EndOfBlock\s+false");
                result.Add(img);
            }
            return result;
        }

        private static readonly string[] CorpusFiles =
        {
            "bug1795263.pdf", "bug1815476.pdf", "ccitt_EndOfBlock_false.pdf", "images_1bit_grayscale.pdf",
            "issue13372.pdf", "issue13561_reduced.pdf", "issue1985.pdf", "issue4379.pdf", "issue5747.pdf",
            "perf_codecs_ccitt.pdf", "bug1245391_reduced.pdf", "freeculture.pdf",
        };

        private static CcittFaxOptions OptionsOf(CcittImage img)
        {
            return new CcittFaxOptions
            {
                K = img.K, Columns = img.Columns, Rows = img.Rows, BlackIs1 = img.BlackIs1,
                EndOfLine = img.EndOfLine, EncodedByteAlign = img.ByteAlign, EndOfBlock = img.EndOfBlock,
            };
        }

        [Fact]
        public void Corpus_CcittImagesDecodeToRowsTimesBytesPerRow()
        {
            string dir = CorpusDir();
            int decodedImages = 0;
            var problems = new List<string>();
            foreach (string name in CorpusFiles)
            {
                // bug1815476 holds deliberately damaged data, see the next test.
                if (name == "bug1815476.pdf") continue;
                string path = Path.Combine(dir, name);
                Assert.True(System.IO.File.Exists(path), "Corpus file missing: " + path);
                foreach (CcittImage img in FindCcittImages(path))
                {
                    string id = img.File + "@" + img.Offset;
                    List<string> messages;
                    byte[] decoded;
                    try
                    {
                        decoded = Decode(img.Data, OptionsOf(img), out messages);
                    }
                    catch (Exception ex)
                    {
                        problems.Add(id + ": " + ex.GetType().Name + " " + ex.Message);
                        continue;
                    }
                    int bpr = (img.Columns + 7) / 8;
                    int rows = img.Rows > 0 ? Math.Min(img.Rows, img.Height) : img.Height;
                    long expected = (long)rows * bpr;
                    // With an end-of-block marker in Group 3 data the RTC is decoded as extra (garbage) rows, which
                    // image consumers ignore; otherwise at most one extra byte row may follow.
                    bool trailingGarbage = img.K >= 0 && img.EndOfBlock;
                    if (decoded.Length < expected || (!trailingGarbage && decoded.Length > expected + bpr))
                    {
                        problems.Add(id + ": decoded " + decoded.Length + " bytes, expected " + expected + " (K=" + img.K
                            + " cols=" + img.Columns + " h=" + img.Height + ")");
                    }
                    if (img.K < 0 && img.EndOfBlock) messages.Remove("Bad two dim code");
                    if (!trailingGarbage && messages.Count > 0)
                    {
                        problems.Add(id + ": " + messages.Count + " decoder message(s), first '" + messages[0] + "'");
                    }
                    decodedImages++;
                }
            }
            Assert.True(decodedImages >= 10, "Only " + decodedImages + " CCITT images were found in the corpus.");
            Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.ToArray()));
        }

        [Fact]
        public void Corpus_DamagedImagesEndWithoutCrashing()
        {
            // bug1815476: image data that is not valid CCITT; pdf.js raises a FormatError or ends early.
            string path = Path.Combine(CorpusDir(), "bug1815476.pdf");
            List<CcittImage> images = FindCcittImages(path);
            Assert.True(images.Count >= 3);
            foreach (CcittImage img in images)
            {
                List<string> messages;
                try
                {
                    byte[] decoded = Decode(img.Data, OptionsOf(img), out messages);
                    Assert.True(decoded.Length < (long)img.Height * ((img.Columns + 7) / 8));
                    Assert.NotEmpty(messages);
                }
                catch (FormatException)
                {
                }
            }
        }
    }
}
