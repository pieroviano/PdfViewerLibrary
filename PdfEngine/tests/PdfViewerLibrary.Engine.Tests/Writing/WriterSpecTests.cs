// Ported from pdf.js test/unit/writer_spec.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// The XFA spec ("should update AcroForm when no datasets in XFA array") is not ported: XFA saving is out of scope.
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Tests.Document;
using PdfViewerLibrary.Engine.Writing;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    public class WriterSpecTests
    {
        private static XRefInfo Info(Ref newRef, int startXRef, params object[] fileIds)
        {
            return new XRefInfo
            {
                NewRef = newRef,
                StartXRef = startXRef,
                FileIds = fileIds != null && fileIds.Length > 0 ? new List<object>(fileIds) : null,
                Filename = "foo.pdf",
                UnixTime = 0,
            };
        }

        private static string Latin1(byte[] b) { return CoreUtils.BytesToString(b); }

        private static string Serialize(object value, ICipherTransform transform = null)
        {
            var sb = new StringBuilder();
            PdfSerializer.WriteValue(value, sb, transform);
            return sb.ToString();
        }

        [Fact]
        public void UpdatesAFileWithNewObjects()
        {
            var changes = new PdfChangeSet(1);
            changes.PutRaw(Ref.Get(123, 0x2d), "abc\n");
            changes.PutRaw(Ref.Get(456, 0x4e), "defg\n");
            XRefInfo info = Info(Ref.Get(789, 0), 314, "id", "");

            string data = Latin1(IncrementalUpdate.Run(new byte[0], info, changes, null, true));
            Assert.Equal(
                "\nabc\n" +
                "defg\n" +
                "789 0 obj\n" +
                "<< /Prev 314 /Size 790 /Type /XRef /Index [123 1 456 1 789 1] " +
                "/W [1 1 1] /ID [(id) (\xeb\x4b\x2a\xe7\x31\x36\xf0\xcd\x83\x35\x94\x2a\x36\xcf\xaa\xb0)] " +
                "/Length 9>> stream\n" +
                "\x01\x01\x2d" +
                "\x01\x05\x4e" +
                "\x01\x0a\x00\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "10\n" +
                "%%EOF\n", data);

            // pdf.js reuses the change set it mutated: the xref stream's own entry is part of the table here.
            changes.PutRaw(info.NewRef, "");
            data = Latin1(IncrementalUpdate.Run(new byte[0], info, changes, null, false));
            Assert.Equal(
                "\nabc\n" +
                "defg\n" +
                "xref\n" +
                "123 1\n" +
                "0000000001 00045 n\r\n" +
                "456 1\n" +
                "0000000005 00078 n\r\n" +
                "789 1\n" +
                "0000000010 00000 n\r\n" +
                "trailer\n" +
                "<< /Prev 314 /Size 789 " +
                "/ID [(id) (\xeb\x4b\x2a\xe7\x31\x36\xf0\xcd\x83\x35\x94\x2a\x36\xcf\xaa\xb0)]>>\n" +
                "startxref\n" +
                "10\n" +
                "%%EOF\n", data);
        }

        [Fact]
        public void UpdatesAFileMissingTheIdEntry()
        {
            var changes = new PdfChangeSet(1);
            changes.PutRaw(Ref.Get(123, 0x2d), "abc\n");
            XRefInfo info = Info(Ref.Get(789, 0), 314);

            string data = Latin1(IncrementalUpdate.Run(new byte[0], info, changes, null, true));
            Assert.Equal(
                "\nabc\n" +
                "789 0 obj\n" +
                "<< /Prev 314 /Size 790 /Type /XRef /Index [123 1 789 1] " +
                "/W [1 1 1] /Length 6>> stream\n" +
                "\x01\x01\x2d" +
                "\x01\x05\x00\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "5\n" +
                "%%EOF\n", data);
        }

        [Fact]
        public void UpdatesAFileWithADeletedObject()
        {
            var changes = new PdfChangeSet(1);
            changes.Delete(Ref.Get(123, 0x2d));
            changes.PutRaw(Ref.Get(456, 0x4e), "abc\n");
            XRefInfo info = Info(Ref.Get(789, 0), 314, "id", "");

            string data = Latin1(IncrementalUpdate.Run(new byte[0], info, changes, null, true));
            Assert.Equal(
                "\nabc\n" +
                "789 0 obj\n" +
                "<< /Prev 314 /Size 790 /Type /XRef /Index [123 1 456 1 789 1] " +
                "/W [1 1 1] /ID [(id) (\x5f\xd1\x43\x8e\xf8\x62\x79\x80\xbb\xd6\xf7\xb6\xd2\xb5\x6f\xd8)] " +
                "/Length 9>> stream\n" +
                "\x00\x00\x2e" +
                "\x01\x01\x4e" +
                "\x01\x05\x00\n" +
                "endstream\n" +
                "endobj\n" +
                "startxref\n" +
                "5\n" +
                "%%EOF\n", data);

            changes.PutRaw(info.NewRef, "");
            data = Latin1(IncrementalUpdate.Run(new byte[0], info, changes, null, false));
            Assert.Equal(
                "\nabc\n" +
                "xref\n" +
                "123 1\n" +
                "0000000000 00046 f\r\n" +
                "456 1\n" +
                "0000000001 00078 n\r\n" +
                "789 1\n" +
                "0000000005 00000 n\r\n" +
                "trailer\n" +
                "<< /Prev 314 /Size 789 " +
                "/ID [(id) (\x5f\xd1\x43\x8e\xf8\x62\x79\x80\xbb\xd6\xf7\xb6\xd2\xb5\x6f\xd8)]>>\n" +
                "startxref\n" +
                "5\n" +
                "%%EOF\n", data);
        }

        [Fact]
        public void WritesADict()
        {
            var dict = new Dict(null);
            dict.Set("A", Name.Get("B"));
            dict.Set("B", Ref.Get(123, 456));
            dict.Set("C", 789);
            dict.Set("D", "hello world");
            dict.Set("E", "(hello\\world)");
            dict.Set("F", new List<object> { 1.23001, 4.50001, 6 });

            var gdict = new Dict(null);
            gdict.Set("H", 123.00001);
            const string str = "a stream";
            var stream = new StringStream(str, new Dict());
            stream.Dict.Set("Length", str.Length);
            gdict.Set("I", stream);

            dict.Set("G", gdict);
            dict.Set("J", true);
            dict.Set("K", false);
            dict.Set("NullArr", new List<object> { null, 10 });
            dict.Set("NullVal", null);

            var sb = new StringBuilder();
            PdfSerializer.WriteDict(dict, sb, null);
            Assert.Equal(
                "<< /A /B /B 123 456 R /C 789 /D (hello world) " +
                "/E (\\(hello\\\\world\\)) /F [1.23001 4.50001 6] " +
                "/G << /H 123.00001 /I << /Length 8>> stream\n" +
                "a stream\n" +
                "endstream>> /J true /K false " +
                "/NullArr [null 10] /NullVal null>>", sb.ToString());
        }

        [Fact]
        public void WritesADictEscapingPdfNames()
        {
            var dict = new Dict(null);
            dict.Set("\u00feA#", Name.Get("hello"));
            dict.Set("B", Name.Get("#hello"));
            dict.Set("C", Name.Get("he\u00fello\u00ff"));

            var sb = new StringBuilder();
            PdfSerializer.WriteDict(dict, sb, null);
            Assert.Equal("<< /#feA#23 /hello /B /#23hello /C /he#fello#ff>>", sb.ToString());
        }

        private sealed class UppercaseTransform : ICipherTransform
        {
            public Name LastCryptFilterName;
            public string DecryptString(string s) { return s; }
            public BaseStream CreateStream(BaseStream stream, int length, Name cryptName = null) { return stream; }
            public string EncryptString(string s) { return s; }
            public string EncryptStream(string s, Dict dict, Name cryptFilterName = null)
            {
                LastCryptFilterName = cryptFilterName;
                return s.ToUpperInvariant();
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("StdCF")]
        public void EncryptsAStreamWithItsCryptFilter(string cryptFilterName)
        {
            string str = new string('a', 300);
            var transform = new UppercaseTransform();
            var stream = new StringStream(str, new Dict());
            stream.Dict.Set("Filter", Name.Get("Crypt"));
            string expectedParams = "";
            if (cryptFilterName != null)
            {
                var parms = new Dict();
                parms.Set("Name", Name.Get(cryptFilterName));
                stream.Dict.Set("DecodeParms", parms);
                expectedParams = " /DecodeParms << /Name /" + cryptFilterName + ">>";
            }

            // /Crypt must stay first, even for long streams.
            Assert.Equal("<< /Filter /Crypt" + expectedParams + " /Length 300>> stream\n" + str.ToUpperInvariant() + "\nendstream",
                Serialize(stream, transform));
            // /Name defaults to /Identity (ISO 32000-1, Table 14).
            Assert.Same(Name.Get(cryptFilterName ?? "Identity"), transform.LastCryptFilterName);
        }

        [Fact]
        public void RemovesACryptFilterWhenTheStreamIsNotEncrypted()
        {
            const string str = "616263>";
            var cryptParams = new Dict();
            cryptParams.Set("Name", Name.Get("Identity"));

            var single = new StringStream(str, new Dict(new FakeXRef()));
            single.Dict.Set("Filter", Name.Get("Crypt"));
            single.Dict.Set("DecodeParms", cryptParams);
            Assert.Equal("<< /Length 7>> stream\n" + str + "\nendstream", Serialize(single));

            var array = new StringStream(str, new Dict(new FakeXRef()));
            array.Dict.Set("Filter", new List<object> { Name.Get("Crypt"), Name.Get("ASCIIHexDecode") });
            array.Dict.Set("DecodeParms", new List<object> { cryptParams, null });
            Assert.Equal("<< /Filter [/ASCIIHexDecode] /DecodeParms [null] /Length 7>> stream\n" + str + "\nendstream", Serialize(array));
            // The loaded stream's own dictionary is left alone.
            Assert.Equal(2, ((List<object>)array.Dict.Get("Filter")).Count);
        }

        [Fact]
        public void DoesNotCompressAMetadataStream()
        {
            string str = new string('a', 300);
            var stream = new StringStream(str, new Dict());
            stream.Dict.SetIfName("Type", "Metadata");
            stream.Dict.SetIfName("Subtype", "XML");
            Assert.Equal("<< /Type /Metadata /Subtype /XML /Length 300>> stream\n" + str + "\nendstream", Serialize(stream));
        }

        [Fact]
        public void CompressesALongPlainStreamAndKeepsOtherFilters()
        {
            string str = new string('a', 300);
            var plain = new StringStream(str, new Dict());
            string written = Serialize(plain);
            Assert.StartsWith("<< /Filter /FlateDecode /Length ", written);
            Assert.True(written.Length < 300);

            // A short stream is left as is.
            Assert.Equal("<< /Length 5>> stream\nabcde\nendstream", Serialize(new StringStream("abcde", new Dict())));

            // Other filters stay behind /FlateDecode, with a null placeholder in /DecodeParms.
            var hex = new StringStream(new string('4', 300) + ">", new Dict());
            hex.Dict.Set("Filter", Name.Get("ASCIIHexDecode"));
            hex.Dict.Set("DecodeParms", new Dict());
            written = Serialize(hex);
            Assert.StartsWith("<< /Filter [/FlateDecode /ASCIIHexDecode] /DecodeParms [null <<>>] /Length ", written);

            // Already compressed data is not compressed again.
            var flate = new StringStream(new string('z', 300), new Dict());
            flate.Dict.Set("Filter", Name.Get("FlateDecode"));
            Assert.Equal("<< /Filter /FlateDecode /Length 300>> stream\n" + new string('z', 300) + "\nendstream", Serialize(flate));
        }

        [Fact]
        public void CompressedStreamsInflateBackToTheOriginalData()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 400; i++) sb.Append("0 0 m ").Append(i).Append(" 10 l S\n");
            string content = sb.ToString();
            string written = Serialize(new StringStream(content, new Dict()));
            int start = written.IndexOf("stream\n", System.StringComparison.Ordinal) + 7;
            int end = written.LastIndexOf("\nendstream", System.StringComparison.Ordinal);
            byte[] compressed = CoreUtils.StringToBytes(written.Substring(start, end - start));
            var flate = new PdfViewerLibrary.Engine.Filters.FlateStream(new Core.Stream(compressed), 0);
            Assert.Equal(content, CoreUtils.BytesToString(flate.GetBytes()));
        }

        [Theory]
        [InlineData(0.0, "0")]
        [InlineData(1.0, "1")]
        [InlineData(-42.0, "-42")]
        [InlineData(123456789.0, "123456789")]
        [InlineData(1.5, "1.5")]
        [InlineData(-3.14, "-3.14")]
        [InlineData(1.23001, "1.23001")]
        [InlineData(1.1, "1.1")]
        [InlineData(2.0, "2")]
        [InlineData(0.000008, "0.000008")]
        [InlineData(0.000001, "0.000001")]
        [InlineData(0.0000001, "0.0000001")]
        [InlineData(-0.000008, "-0.000008")]
        [InlineData(1e10, "10000000000")]
        [InlineData(1.5e6, "1500000")]
        [InlineData(1e20, "100000000000000000000")]
        [InlineData(1e21, "1000000000000000000000")]
        [InlineData(1e30, "1000000000000000019884624838656")]
        [InlineData(-1e30, "-1000000000000000019884624838656")]
        [InlineData(1.0 / 3, "0.3333333333")]
        [InlineData(2.0 / 3, "0.6666666667")]
        [InlineData(1e-11, "0")]
        [InlineData(0.00000000005, "0.0000000001")]
        [InlineData(double.NaN, "0")]
        [InlineData(double.PositiveInfinity, "0")]
        public void WritesNumbersWithoutExponentAndTrailingZeros(double value, string expected)
        {
            Assert.Equal(expected, Serialize(value));
        }

        [Fact]
        public void WritesNegativeZeroAsZero()
        {
            Assert.Equal("0", Serialize(-0.0));
        }

        [Fact]
        public void WritesVeryLargeNumbersWithAllDigits()
        {
            Assert.Equal(101, Serialize(1e100).Length);
        }

        [Fact]
        public void WritesIntegersAndOtherNumericTypes()
        {
            Assert.Equal("123456789", Serialize(123456789));
            Assert.Equal("4294967296", Serialize(4294967296L));
            Assert.Equal("2.5", Serialize(2.5f));
        }

        [Fact]
        public void EscapesStringsAndWritesNestedArrays()
        {
            Assert.Equal("(a\\(b\\)c\\\\d\\ne\\rf)", Serialize("a(b)c\\d\ne\rf"));
            Assert.Equal("[[1 [2 /N]] <</K (v)>> null]", Serialize(new List<object>
            {
                new List<object> { 1, new List<object> { 2, Name.Get("N") } },
                MakeDict("K", "v"),
                null,
            }).Replace("<< /K (v)>>", "<</K (v)>>"));
        }

        private static Dict MakeDict(string key, object value)
        {
            var d = new Dict(null);
            d.Set(key, value);
            return d;
        }

        [Fact]
        public void AddsNewlineWhenTheOriginalDoesNotEndWithOne()
        {
            var changes = new PdfChangeSet(1);
            changes.PutRaw(Ref.Get(3, 0), "3 0 obj\nnull\nendobj\n");
            byte[] original = Encoding.ASCII.GetBytes("%%EOF");
            string tail = Latin1(IncrementalUpdate.BuildTail(original, Info(Ref.Get(4, 0), 0), changes, null, false));
            Assert.StartsWith("\n3 0 obj", tail);
            // The object really starts after the added newline.
            Assert.Contains("3 1\n0000000006 00000 n\r\n", tail);

            string crTail = Latin1(IncrementalUpdate.BuildTail(Encoding.ASCII.GetBytes("%%EOF\r"), Info(Ref.Get(4, 0), 0), changes, null, false));
            Assert.StartsWith("3 0 obj", crTail);
            Assert.Contains("0000000006 00000 n\r\n", crTail);
        }

        [Fact]
        public void XRefStreamRequiresTheNewRefAfterEveryChange()
        {
            var changes = new PdfChangeSet(1);
            changes.PutRaw(Ref.Get(10, 0), "x");
            Assert.Throws<System.ArgumentException>(() =>
                IncrementalUpdate.BuildTail(new byte[0], Info(Ref.Get(10, 0), 0), changes, null, true));
        }

        [Fact]
        public void ObjectStreamEntriesAreWrittenAsCompressedXRefEntries()
        {
            var changes = new PdfChangeSet(1);
            changes.Add(Ref.Get(5, 0), ChangeEntry.InObjectStream(Ref.Get(20, 0), 3));
            XRefInfo info = Info(Ref.Get(30, 0), 0);
            string data = Latin1(IncrementalUpdate.Run(new byte[0], info, changes, null, true));
            Assert.Contains("/Index [5 1 30 1] /W [1 1 1]", data);
            Assert.Contains("\x02\x14\x03\x01\x01\x00", data);
            Assert.Throws<System.ArgumentException>(() => IncrementalUpdate.BuildTail(new byte[0], info, changes, null, false));
        }
    }
}
