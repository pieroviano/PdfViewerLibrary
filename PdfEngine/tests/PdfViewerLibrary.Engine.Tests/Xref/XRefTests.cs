// Test cases ported from pdf.js test/unit/document_spec.js ("XRef") plus synthetic documents for src/core/xref.js
// and the opening steps of src/core/document.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Text;
using NSubstitute;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Xref
{
    public class XRefSpecTests
    {
        [Fact]
        public void ComparesXrefSectionsWithAbsoluteFileOffsets()
        {
            var stream = new StringStream(new string(' ', 200));
            stream.Pos = 10;
            stream.MoveStart();

            var xref = new XRef(stream, new object());
            xref.XRefSectionOffsetsAdd(100);

            Assert.Equal(1, xref.CountUpdatesAfter(105));
            Assert.Equal(0, xref.CountUpdatesAfter(111));
        }

        [Fact]
        public void ReturnsUnknownUpdateCountForIncompleteXrefChain()
        {
            var stream = new StringStream("xref\n0 1\n0000000000 65535 f \ntrailer\n<< /Size 1 /Prev 999 >>\n");
            var xref = new XRef(stream, new object());
            xref.SetStartXRef(0);

            Assert.NotNull(xref.ReadXRef());
            Assert.Null(xref.CountUpdatesAfter(0));
        }

        [Fact]
        public void SkipsXrefStreamWhoseEntriesHaveZeroWidth()
        {
            const string previousXRef = "xref\n0 2\n0000000000 65535 f \n0000000123 00000 n \ntrailer\n<</Size 2>>\n";
            var stream = new StringStream(previousXRef +
                "3 0 obj\n<</Type/XRef/W[0 0 0]/Size 10000000/Prev 0/Length 0>>\nstream\nendstream\nendobj\n");
            var xref = new XRef(stream, new object());
            xref.SetStartXRef(previousXRef.Length);
            xref.ReadXRef();

            Assert.Equal(123, xref.GetEntry(1).Offset);
            Assert.Equal(2, xref.CountUpdatesAfter(0));
        }

        [Fact]
        public void ParsesXrefStreamOffsetsThatDoNotFitIn32Bits()
        {
            var stream = new StringStream("%PDF-1.5\n3 0 obj\n<</Type/XRef/W[1 5 2]/Index[0 3]/Size 4/Root 1 0 R/Length 24>>\nstream\n" +
                "\x00\x00\x00\x00\x00\x00\xff\xff" + // free
                "\x01\x00\x80\x00\x00\x00\x00\x00" + // 2^31
                "\x01\x01\x00\x00\x00\x0a\x00\x00" + // 2^32 + 10
                "\nendstream\nendobj\nstartxref\n9\n%%EOF\n");
            var xref = new XRef(stream, new object());
            xref.SetStartXRef(9);
            xref.ReadXRef();

            Assert.Equal(Math.Pow(2, 31), xref.GetEntry(1).Offset);
            Assert.Equal(Math.Pow(2, 32) + 10, xref.GetEntry(2).Offset);
        }
    }

    public class XRefDocumentTests
    {
        private static Dict Page(PdfFile f) { return (Dict)f.Xref.Fetch(Ref.Get(3, 0)); }

        [Fact]
        public void OpensClassicTable()
        {
            PdfFile file = PdfFile.Open(SyntheticPdf.Classic().ToBytes());

            Assert.Equal("1.4", file.Version);
            Assert.False(file.IsLinearized);
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.Equal(4, file.Trailer.Get("Size"));
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
            var pages = (Dict)file.Root.Get("Pages");
            Assert.Equal(1, pages.Get("Count"));
            Assert.Equal("2R", pages.ObjId);
            var mediaBox = (List<object>)Page(file).Get("MediaBox");
            Assert.Equal(new object[] { 0, 0, 200, 200 }, mediaBox.ToArray());
        }

        [Fact]
        public void FetchCachesAndSetsObjId()
        {
            PdfFile file = PdfFile.Open(SyntheticPdf.Classic().ToBytes());
            object a = file.Xref.Fetch(Ref.Get(3, 0));
            Assert.Same(a, file.Xref.Fetch(Ref.Get(3, 0)));
            Assert.Equal("3R", ((Dict)a).ObjId);
        }

        [Fact]
        public void FreeAndUnknownObjectsFetchAsNull()
        {
            PdfFile file = PdfFile.Open(SyntheticPdf.Classic().ToBytes());
            Assert.Null(file.Xref.Fetch(Ref.Get(0, 65535)));
            Assert.Null(file.Xref.Fetch(Ref.Get(99, 0)));
            Assert.Null(file.Xref.GetEntry(0));
        }

        [Fact]
        public void WrongGenerationThrows()
        {
            PdfFile file = PdfFile.Open(SyntheticPdf.Classic().ToBytes());
            var ex = Assert.Throws<XRefEntryException>(() => file.Xref.Fetch(Ref.Get(3, 5)));
            Assert.Contains("Inconsistent generation", ex.Message);
        }

        [Fact]
        public void OffsetPointingAtAnotherObjectThrows()
        {
            SyntheticPdf pdf = SyntheticPdf.Basic();
            int xref = pdf.XrefTable(0, 4);
            pdf.Trailer("/Size 4 /Root 1 0 R").StartXref(xref);
            // Table entry of object 3 now points at object 2: valid table, inconsistent entry.
            string text = pdf.ToString();
            string good = pdf.OffsetOf(3).ToString("D10");
            string bad = pdf.OffsetOf(2).ToString("D10");
            int at = text.LastIndexOf(good + " 00000 n", StringComparison.Ordinal);
            text = text.Substring(0, at) + bad + text.Substring(at + 10);

            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.Throws<XRefEntryException>(() => file.Xref.Fetch(Ref.Get(3, 0)));
        }

        [Fact]
        public void ObjWithTrailingDigitsYieldsNumber()
        {
            // Object 4 is written by hand to know where it starts.
            SyntheticPdf p2 = SyntheticPdf.Basic();
            int off4 = p2.Position;
            p2.Raw("4 0 obj1234\nendobj\n");
            p2.Obj(5, "null");
            int xref = p2.Position;
            var sb = new StringBuilder("xref\n0 6\n0000000000 65535 f \n");
            foreach (int n in new[] { 1, 2, 3 }) sb.Append(p2.OffsetOf(n).ToString("D10")).Append(" 00000 n \n");
            sb.Append(off4.ToString("D10")).Append(" 00000 n \n").Append(p2.OffsetOf(5).ToString("D10")).Append(" 00000 n \n");
            p2.Raw(sb.ToString()).Trailer("/Size 6 /Root 1 0 R").StartXref(xref);

            PdfFile file = PdfFile.Open(p2.ToBytes());
            Assert.Equal(1234, file.Xref.Fetch(Ref.Get(4, 0)));
        }

        [Fact]
        public void RecoveryFallsBackToAnEarlierGenerationWhenTheTrailerRefHasAHigherOne()
        {
            // No startxref and no xref table: the table is rebuilt. The only trailer says /Root 1 1 R but object 1 has
            // generation 0, so the first pass fails validation and the generation-fallback pass must accept it.
            SyntheticPdf pdf = SyntheticPdf.Basic();
            pdf.Trailer("/Size 4 /Root 1 1 R /ID [(abcdefghijklmnop) (abcdefghijklmnop)]");

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.True(file.Xref.ParsedWithRecovery);
            var root = Assert.IsType<Dict>(file.Root);
            Assert.True(Primitives.IsName(root.Get("Type"), "Catalog"));
            var fetched = Assert.IsType<Dict>(file.Xref.Fetch(Ref.Get(1, 1)));
            Assert.True(Primitives.IsName(fetched.Get("Type"), "Catalog"));
        }

        [Fact]
        public void ShortFileFingerprintHashesTheHeadZeroPaddedTo1024Bytes()
        {
            byte[] data = SyntheticPdf.Classic().ToBytes();
            Assert.True(data.Length < 1024);
            var padded = new byte[1024];
            Buffer.BlockCopy(data, 0, padded, 0, data.Length);
            string expected;
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                expected = BitConverter.ToString(md5.ComputeHash(padded)).Replace("-", "").ToLowerInvariant();
            }
            Assert.Equal(expected, PdfFile.Open(data).Fingerprint);
        }

        [Fact]
        public void SelfReferencingStreamLengthDoesNotHang()
        {
            SyntheticPdf pdf = SyntheticPdf.Basic();
            pdf.Obj(4, "<< /Length 4 0 R >>\nstream\nabcde\nendstream");
            int xref = pdf.XrefTable(0, 5);
            pdf.Trailer("/Size 5 /Root 1 0 R").StartXref(xref);

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            var stream = Assert.IsAssignableFrom<BaseStream>(file.Xref.Fetch(Ref.Get(4, 0)));
            // The length is unusable, so the end is found by scanning for "endstream" (the EOL stays part of the data).
            Assert.Equal("abcde", stream.GetString().TrimEnd('\n'));
        }

        [Fact]
        public void IncrementalUpdateFollowsPrevAndNewestWins()
        {
            SyntheticPdf pdf = SyntheticPdf.Basic();
            int xref1 = pdf.XrefTable(0, 4);
            pdf.Trailer("/Size 4 /Root 1 0 R").StartXref(xref1);
            pdf.Obj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] >>");
            int xref2 = pdf.XrefTable(3, 1);
            pdf.Trailer("/Size 4 /Root 1 0 R /Prev " + xref1 + " /Extra (new)").StartXref(xref2);

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.Equal(xref2, file.StartXRef);
            Assert.Equal("new", file.Trailer.Get("Extra"));
            var box = (List<object>)Page(file).Get("MediaBox");
            Assert.Equal(300, box[2]);
            Assert.Equal(400, box[3]);
            // Objects only in the older section stay reachable.
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(2, 0)), "Pages"));
            Assert.Equal(2, file.Xref.CountUpdatesAfter(0));
        }

        [Fact]
        public void CircularPrevChainTerminates()
        {
            SyntheticPdf pdf = SyntheticPdf.Basic();
            int xrefPos = pdf.Position;
            pdf.XrefTable(0, 4);
            pdf.Trailer("/Size 4 /Root 1 0 R /Prev " + xrefPos).StartXref(xrefPos);

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
        }

        [Fact]
        public void FirstSubsectionStartingAtOneIsShiftedToZero()
        {
            // pdf.js fixes entries "1 N" whose first entry is the free head (issue 3248 and 7229).
            SyntheticPdf pdf = SyntheticPdf.Basic();
            int xref = pdf.Position;
            pdf.Raw("xref\n1 4\n0000000000 65535 f \n");
            foreach (int n in new[] { 1, 2, 3 }) pdf.Raw(pdf.OffsetOf(n).ToString("D10") + " 00000 n \n");
            pdf.Trailer("/Size 4 /Root 1 0 R").StartXref(xref);

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
        }

        private static string Be(long value, int width)
        {
            var chars = new char[width];
            for (int i = width - 1; i >= 0; i--)
            {
                chars[i] = (char)(value & 0xff);
                value >>= 8;
            }
            return new string(chars);
        }

        /// <summary>Catalog (1) plain; Pages (2) and Page (3) inside object stream 4; xref stream 5.</summary>
        private static SyntheticPdf XrefStreamFile(bool withIndex, out int xrefStreamOffset)
        {
            string obj2 = SyntheticPdf.Pages, obj3 = SyntheticPdf.Page;
            string header = "2 0 3 " + (obj2.Length + 1) + " ";
            string objStmData = header + obj2 + " " + obj3;
            SyntheticPdf pdf = new SyntheticPdf().Raw("%PDF-1.5\n");
            pdf.Obj(1, SyntheticPdf.Catalog);
            pdf.StreamObj(4, "/Type /ObjStm /N 2 /First " + header.Length, objStmData);
            xrefStreamOffset = pdf.Position;
            // W [1 2 1]: type, offset (or objstm number), gen (or index)
            string entries =
                Be(0, 1) + Be(0, 2) + Be(255, 1) +
                Be(1, 1) + Be(pdf.OffsetOf(1), 2) + Be(0, 1) +
                Be(2, 1) + Be(4, 2) + Be(0, 1) +
                Be(2, 1) + Be(4, 2) + Be(1, 1) +
                Be(1, 1) + Be(pdf.OffsetOf(4), 2) + Be(0, 1) +
                Be(1, 1) + Be(xrefStreamOffset, 2) + Be(0, 1);
            pdf.Raw("5 0 obj\n<< /Type /XRef /W [1 2 1] /Size 6 " + (withIndex ? "/Index [0 6] " : "") +
                    "/Root 1 0 R /ID [(0123456789abcdef) (0123456789abcdef)] /Length " + entries.Length + " >>\nstream\n" + entries + "\nendstream\nendobj\n");
            pdf.StartXref(xrefStreamOffset);
            return pdf;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void OpensXrefStreamWithObjectStream(bool withIndex)
        {
            int off;
            PdfFile file = PdfFile.Open(XrefStreamFile(withIndex, out off).ToBytes());

            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.Equal("1.5", file.Version);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
            var pages = (Dict)file.Root.Get("Pages");
            Assert.True(Primitives.IsDict(pages, "Pages"));
            Assert.Equal(1, pages.Get("Count"));
            // Both compressed objects were cached when the stream was read.
            XRefEntry e3 = file.Xref.GetEntry(3);
            Assert.False(e3.Uncompressed);
            Assert.Equal(1, e3.Gen);
            var page = (Dict)file.Xref.Fetch(Ref.Get(3, 0));
            Assert.Equal("3R", page.ObjId);
            Assert.Equal(200, ((List<object>)page.Get("MediaBox"))[2]);
            // /ID holds a valid 16 byte string: it is the fingerprint, and equal IDs give no modified one.
            Assert.Equal("30313233343536373839616263646566", file.Fingerprint);
            Assert.Null(file.Fingerprints[1]);
        }

        [Fact]
        public void ObjectStreamIndexMismatchIsRepaired()
        {
            // bug 1978317: the gen field of a type-2 entry may disagree with the position inside the object stream.
            int off;
            string text = XrefStreamFile(true, out off).ToString();
            // Swap the index bytes of entries 2 and 3 (gen 0 <-> 1) in the binary xref data.
            string e2 = Be(2, 1) + Be(4, 2) + Be(0, 1), e3 = Be(2, 1) + Be(4, 2) + Be(1, 1);
            int at = text.IndexOf(e2 + e3, StringComparison.Ordinal);
            Assert.True(at > 0);
            text = text.Substring(0, at) + (Be(2, 1) + Be(4, 2) + Be(1, 1)) + (Be(2, 1) + Be(4, 2) + Be(0, 1)) +
                   text.Substring(at + e2.Length + e3.Length);

            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            // Object 3 is declared at index 0, but the stream header says index 1: fetching must still work.
            var page = (Dict)file.Xref.Fetch(Ref.Get(3, 1));
            Assert.True(Primitives.IsDict(page, "Page"));
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(2, 0)), "Pages"));
        }

        [Fact]
        public void HybridFileReadsXRefStm()
        {
            // Classic table lists 0, 1 and the object stream 4; objects 2 and 3 live only in the /XRefStm stream.
            string obj2 = SyntheticPdf.Pages, obj3 = SyntheticPdf.Page;
            string header = "2 0 3 " + (obj2.Length + 1) + " ";
            SyntheticPdf pdf = new SyntheticPdf().Raw("%PDF-1.5\n");
            pdf.Obj(1, SyntheticPdf.Catalog);
            pdf.StreamObj(4, "/Type /ObjStm /N 2 /First " + header.Length, header + obj2 + " " + obj3);
            int stmOffset = pdf.Position;
            string entries = Be(2, 1) + Be(4, 2) + Be(0, 1) + Be(2, 1) + Be(4, 2) + Be(1, 1);
            pdf.Raw("5 0 obj\n<< /Type /XRef /W [1 2 1] /Index [2 2] /Size 6 /Length " + entries.Length +
                    " >>\nstream\n" + entries + "\nendstream\nendobj\n");
            int table = pdf.Position;
            pdf.Raw("xref\n0 2\n0000000000 65535 f \n" + pdf.OffsetOf(1).ToString("D10") + " 00000 n \n" +
                    "4 1\n" + pdf.OffsetOf(4).ToString("D10") + " 00000 n \n");
            pdf.Trailer("/Size 6 /Root 1 0 R /XRefStm " + stmOffset).StartXref(table);

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root.Get("Pages"), "Pages"));
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(3, 0)), "Page"));
            // The hybrid stream is not counted as an update.
            Assert.Equal(1, file.Xref.CountUpdatesAfter(0));
        }

        [Fact]
        public void WrongOffsetsAreRepairedByIndexingObjects()
        {
            byte[] data = SyntheticPdf.Classic(shiftOffsets: 7).ToBytes();

            // The raw table is internally consistent but every offset is wrong: a plain parse must fail.
            var xref = new XRef(new Stream(data), new object());
            xref.SetStartXRef(FindStartXRef(data));
            Assert.Throws<XRefParseException>(() => xref.Parse());

            PdfFile file = PdfFile.Open(data);
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
            Assert.Equal(1, ((Dict)file.Root.Get("Pages")).Get("Count"));
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(3, 0)), "Page"));
        }

        private static int FindStartXRef(byte[] data)
        {
            string s = CoreUtils.BytesToString(data);
            int at = s.LastIndexOf("startxref\n", StringComparison.Ordinal) + "startxref\n".Length;
            return int.Parse(s.Substring(at, s.IndexOf('\n', at) - at));
        }

        [Fact]
        public void MissingStartxrefIsRepaired()
        {
            string text = SyntheticPdf.Classic().ToString();
            text = text.Substring(0, text.LastIndexOf("startxref", StringComparison.Ordinal));

            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            Assert.Equal(0, file.StartXRef);
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
            Assert.Equal(4, file.Trailer.Get("Size"));
        }

        [Fact]
        public void StartxrefPointingIntoTheWeedsIsRepaired()
        {
            string text = SyntheticPdf.Classic().ToString();
            int at = text.LastIndexOf("startxref\n", StringComparison.Ordinal) + "startxref\n".Length;
            text = text.Substring(0, at) + "17" + text.Substring(text.IndexOf('\n', at));

            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            Assert.Equal(17, file.StartXRef);
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
        }

        [Fact]
        public void MissingTrailerAndXrefIsRepairedFromXrefStreamObject()
        {
            // No startxref/trailer, but a /Type /XRef stream object exists: indexObjects reads it.
            int off;
            string text = XrefStreamFile(true, out off).ToString();
            text = text.Substring(0, text.LastIndexOf("startxref", StringComparison.Ordinal));
            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root.Get("Pages"), "Pages"));
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(3, 0)), "Page"));
        }

        [Fact]
        public void LastTrailerWithIdIsPreferredWhenRecovering()
        {
            // Two objects-and-trailer revisions, no xref tables at all.
            SyntheticPdf pdf = SyntheticPdf.Basic();
            pdf.Trailer("/Size 4 /Root 1 0 R /Tag (first)");
            pdf.Obj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 50 60] >>");
            pdf.Trailer("/Size 4 /Root 1 0 R /ID [(aaaaaaaaaaaaaaaa) (aaaaaaaaaaaaaaaa)] /Tag (second)");

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.Equal("second", file.Trailer.Get("Tag"));
            // The later definition of object 3 wins.
            Assert.Equal(50, ((List<object>)Page(file).Get("MediaBox"))[2]);
        }

        [Fact]
        public void ObjectsWithoutEndobjAreSeparated()
        {
            SyntheticPdf pdf = new SyntheticPdf().Raw("%PDF-1.4\n");
            pdf.Raw("1 0 obj\n" + SyntheticPdf.Catalog + "\n2 0 obj\n" + SyntheticPdf.Pages + "\n3 0 obj\n" +
                    SyntheticPdf.Page + "\n");
            pdf.Raw("endobj\ntrailer\n<< /Size 4 /Root 1 0 R >>\n");

            PdfFile file = PdfFile.Open(pdf.ToBytes());
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root.Get("Pages"), "Pages"));
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(3, 0)), "Page"));
        }

        [Fact]
        public void RecoverReparsesAnOpenFile()
        {
            PdfFile file = PdfFile.Open(SyntheticPdf.Classic().ToBytes());
            Assert.False(file.Xref.ParsedWithRecovery);
            file.Recover();
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
        }

        [Fact]
        public void EmptyFileIsRejected()
        {
            Assert.Throws<InvalidPdfException>(() => PdfFile.Open(new byte[0]));
        }

        [Fact]
        public void GarbageIsRejected()
        {
            Assert.Throws<InvalidPdfException>(() => PdfFile.Open(Encoding.ASCII.GetBytes("hello, this is not a pdf at all")));
        }

        [Fact]
        public void HeaderMayBePrecededByJunkAndIsOffsetRelative()
        {
            string junk = "JUNKJUNK\n";
            SyntheticPdf pdf = SyntheticPdf.Classic();
            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(junk + pdf));
            Assert.Equal("1.4", file.Version);
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(3, 0)), "Page"));
        }

        [Fact]
        public void InvalidHeaderVersionIsIgnored()
        {
            string text = SyntheticPdf.Classic().ToString().Replace("%PDF-1.4", "%PDF-x.y");
            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            Assert.Null(file.Version);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
        }

        [Fact]
        public void OpensFromSystemStream()
        {
            using (var ms = new System.IO.MemoryStream(SyntheticPdf.Classic().ToBytes()))
            {
                PdfFile file = PdfFile.Open(ms);
                Assert.True(Primitives.IsDict(file.Root, "Catalog"));
            }
        }

        private static string BuildLinearized(int lengthField)
        {
            const string header = "%PDF-1.4\n";
            string linObj = "4 0 obj\n<< /Linearized 1 /L " + lengthField.ToString("D7") +
                            " /H [ 100 50 ] /O 3 /E 500 /N 1 /T 600 >>\nendobj\n";
            const string trailer = "trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n0\n%%EOF\n";
            int tableStart = header.Length + linObj.Length;
            int tableLength = "xref\n0 5\n".Length + 5 * 20;
            string[] bodies = { SyntheticPdf.Catalog, SyntheticPdf.Pages, SyntheticPdf.Page };
            var objs = new StringBuilder();
            var table = new StringBuilder("xref\n0 5\n0000000000 65535 f \n");
            int pos = tableStart + tableLength + trailer.Length;
            for (int i = 0; i < 3; i++)
            {
                table.Append((pos + objs.Length).ToString("D10")).Append(" 00000 n \n");
                objs.Append(i + 1).Append(" 0 obj\n").Append(bodies[i]).Append("\nendobj\n");
            }
            table.Append(header.Length.ToString("D10")).Append(" 00000 n \n");
            return header + linObj + table + trailer + objs;
        }

        [Fact]
        public void LinearizedFileIsDetectedAndStartsAtFirstXref()
        {
            string text = BuildLinearized(0);
            text = BuildLinearized(text.Length);
            int tableStart = text.IndexOf("xref\n", StringComparison.Ordinal);

            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));

            Assert.True(file.IsLinearized);
            Assert.Equal(1, file.Linearization.NumPages);
            Assert.Equal(text.Length, file.Linearization.Length);
            Assert.Equal(tableStart, file.StartXRef);
            Assert.False(file.Xref.ParsedWithRecovery);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
            Assert.True(Primitives.IsDict(file.Xref.Fetch(Ref.Get(3, 0)), "Page"));
        }

        [Fact]
        public void LinearizationWithWrongLengthIsIgnored()
        {
            string text = BuildLinearized(1234567);
            PdfFile file = PdfFile.Open(CoreUtils.StringToBytes(text));
            Assert.False(file.IsLinearized);
            Assert.True(Primitives.IsDict(file.Root, "Catalog"));
        }

        [Fact]
        public void FingerprintFallsBackToMd5OfTheHead()
        {
            PdfFile file = PdfFile.Open(SyntheticPdf.Classic().ToBytes());
            Assert.Equal(32, file.Fingerprint.Length);
            Assert.Null(file.Fingerprints[1]);
            // Stable for identical content.
            Assert.Equal(file.Fingerprint, PdfFile.Open(SyntheticPdf.Classic().ToBytes()).Fingerprint);
        }
    }

    [Collection("SecurityHandlers")]
    public class XRefEncryptionTests : IDisposable
    {
        private readonly SecurityHandlerFactory _saved;

        public XRefEncryptionTests()
        {
            _saved = SecurityHandlers.Standard;
        }

        public void Dispose()
        {
            SecurityHandlers.Standard = _saved;
        }

        private static byte[] EncryptedFile()
        {
            SyntheticPdf pdf = new SyntheticPdf().Raw("%PDF-1.6\n");
            pdf.Obj(1, SyntheticPdf.Catalog).Obj(2, SyntheticPdf.Pages)
                .Obj(3, "<< /Type /Page /Parent 2 0 R /Title (terces) /MediaBox [0 0 10 10] >>")
                .Obj(4, "<< /Filter /Standard /V 1 /R 2 /O (ownerownerownerownerownerowner12) >>");
            int xref = pdf.XrefTable(0, 5);
            pdf.Trailer("/Size 5 /Root 1 0 R /Encrypt 4 0 R /ID [<00112233445566778899aabbccddeeff> <00>]").StartXref(xref);
            return pdf.ToBytes();
        }

        [Fact]
        public void WithoutHandlerAnEncryptedFileIsRejectedClearly()
        {
            SecurityHandlers.Standard = null;
            var ex = Assert.Throws<PdfException>(() => PdfFile.Open(EncryptedFile()));
            Assert.IsNotType<PasswordException>(ex);
            Assert.Contains("security handler", ex.Message);
        }

        [Fact]
        public void HandlerReceivesEncryptDictionaryFileIdAndPassword()
        {
            Dict seenEncrypt = null;
            string seenId = null, seenPassword = null;
            var factory = Substitute.For<ICipherTransformFactory>();
            var transform = Substitute.For<ICipherTransform>();
            transform.DecryptString(Arg.Any<string>()).Returns(ci =>
            {
                char[] c = ((string)ci[0]).ToCharArray();
                Array.Reverse(c);
                return new string(c);
            });
            factory.CreateCipherTransform(Arg.Any<int>(), Arg.Any<int>()).Returns(transform);
            SecurityHandlers.Standard = delegate (Dict encrypt, string fileId, string password)
            {
                seenEncrypt = encrypt;
                seenId = fileId;
                seenPassword = password;
                return factory;
            };

            PdfFile file = PdfFile.Open(EncryptedFile(), "pw");

            Assert.Equal("pw", seenPassword);
            Assert.Equal("\u0000\u0011\u0022\u0033\u0044\u0055\u0066\u0077\u0088\u0099\u00aa\u00bb\u00cc\u00dd\u00ee\u00ff", seenId);
            Assert.True(Primitives.IsName(seenEncrypt.Get("Filter"), "Standard"));
            Assert.True(seenEncrypt.SuppressEncryption);
            Assert.Same(factory, file.Xref.Encrypt);

            // Strings of ordinary objects go through the per-object transform; the Encrypt dictionary does not.
            var page = (Dict)file.Xref.Fetch(Ref.Get(3, 0));
            Assert.Equal("secret", page.Get("Title"));
            factory.Received().CreateCipherTransform(3, 0);
            factory.DidNotReceive().CreateCipherTransform(4, 0);
        }

        [Fact]
        public void PasswordExceptionPassesThrough()
        {
            SecurityHandlers.Standard = delegate (Dict e, string id, string pw)
            {
                throw new PasswordException("No password given", PasswordReason.NeedPassword);
            };
            var ex = Assert.Throws<PasswordException>(() => PdfFile.Open(EncryptedFile()));
            Assert.Equal(PasswordReason.NeedPassword, ex.Reason);
        }
    }
}
