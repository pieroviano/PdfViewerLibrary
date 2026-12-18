// Round trips of the incremental writer over hand-built files (every xref flavour), then re-read by the engine.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Writing;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Writing.RoundTripHelpers;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    public class RoundTripTests
    {
        [Theory]
        [InlineData(XRefKind.Table)]
        [InlineData(XRefKind.Stream)]
        [InlineData(XRefKind.ObjectStream)]
        [InlineData(XRefKind.Hybrid)]
        public void SaveReopenAndCompare(XRefKind kind)
        {
            byte[] original = WriterDocs.Build(kind);
            PdfFile file = PdfFile.Open(original);
            Assert.Equal("Original", file.DocumentInfo.Title);

            Ref extraRef;
            PdfChangeSet changes = StandardChanges(file, out extraRef);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);

            PdfFile reopened = PdfFile.Open(saved);
            Assert.False(reopened.Xref.ParsedWithRecovery);
            AssertStandardChanges(reopened, extraRef);
            AssertStructure(original, saved, reopened, changes);
            Assert.Equal(1, reopened.Catalog.NumPages);

            // The new section is of the same kind as the source's last one; /Prev is the old startxref.
            string tail = Tail(original, saved);
            bool streamKind = kind == XRefKind.Stream || kind == XRefKind.ObjectStream;
            Assert.Equal(streamKind, tail.Contains("/Type /XRef"));
            Assert.Equal(!streamKind, tail.Contains("\nxref\n") && tail.Contains("trailer\n"));
            Assert.Contains("/Prev " + file.StartXRef + " ", tail);
            Assert.EndsWith("%%EOF\n", tail);
            Assert.Equal(streamKind, Primitives.IsDict(reopened.Xref.TopDict, "XRef"));

            // /ID: the first element is kept, the second one is new.
            var ids = (List<object>)reopened.Trailer.Get("ID");
            Assert.Equal(WriterDocs.Id, ids[0]);
            Assert.NotEqual(WriterDocs.Id, ids[1]);
            Assert.Equal(16, ((string)ids[1]).Length);
            Assert.Equal(file.Trailer.GetRaw("Root"), reopened.Trailer.GetRaw("Root"));
            Assert.Equal(file.Trailer.GetRaw("Info"), reopened.Trailer.GetRaw("Info"));

            // The objects that did not change read the same.
            Assert.True(DeepEqual(file.Xref.Fetch(Ref.Get(2, 0)), reopened.Xref.Fetch(Ref.Get(2, 0))));
            Assert.True(DeepEqual(file.Xref.Fetch(Ref.Get(3, 0)), reopened.Xref.Fetch(Ref.Get(3, 0))));
        }

        [Theory]
        [InlineData(XRefKind.Table)]
        [InlineData(XRefKind.Stream)]
        [InlineData(XRefKind.ObjectStream)]
        [InlineData(XRefKind.Hybrid)]
        public void SavingTwiceChainsTheSections(XRefKind kind)
        {
            byte[] original = WriterDocs.Build(kind);
            PdfFile file = PdfFile.Open(original);
            Ref extraRef;
            byte[] first = PdfDocumentWriter.SaveIncremental(file, original, StandardChanges(file, out extraRef));

            PdfFile reopened = PdfFile.Open(first);
            Ref secondRef;
            PdfChangeSet changes = StandardChanges(reopened, out secondRef, "Second title");
            Assert.True(secondRef.Num > extraRef.Num + 1);
            byte[] second = PdfDocumentWriter.SaveIncremental(reopened, first, changes);

            PdfFile final = PdfFile.Open(second);
            Assert.False(final.Xref.ParsedWithRecovery);
            AssertStandardChanges(final, secondRef, "Second title");
            // The object added by the first save survives the second.
            Assert.Equal(Secret, ((Dict)final.Xref.Fetch(extraRef)).Get("Text"));
            AssertStructure(first, second, final, changes);
        }

        [Fact]
        public void DeletedObjectBecomesFree()
        {
            byte[] original = WriterDocs.Build(XRefKind.Table);
            PdfFile file = PdfFile.Open(original);
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
            Ref r = changes.PutNew("temporary");
            changes.Delete(Ref.Get(4, 0));
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);

            PdfFile reopened = PdfFile.Open(saved);
            Assert.Null(reopened.Xref.Fetch(Ref.Get(4, 0)));
            Assert.Equal("temporary", reopened.Xref.Fetch(r));
            Assert.Contains("0000000000 00001 f\r\n", Tail(original, saved));
        }

        [Fact]
        public void NoChangesLeavesTheFileUnchanged()
        {
            byte[] original = WriterDocs.Build(XRefKind.Table);
            PdfFile file = PdfFile.Open(original);
            Assert.Equal(original, PdfDocumentWriter.SaveIncremental(file, original, PdfDocumentWriter.CreateChangeSet(file)));
        }

        [Fact]
        public void AllocatedRefsDoNotCollideWithTheSourceObjects()
        {
            PdfFile file = PdfFile.Open(WriterDocs.Build(XRefKind.Table));
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
            Assert.Equal(5, changes.AllocateRef().Num);
            Assert.Equal(6, changes.AllocateRef().Num);
            changes.Put(Ref.Get(20, 0), 1);
            Assert.Equal(21, changes.AllocateRef().Num);

            PdfFile stream = PdfFile.Open(WriterDocs.Build(XRefKind.ObjectStream));
            Assert.Equal(7, PdfDocumentWriter.CreateChangeSet(stream).AllocateRef().Num);
            Assert.Throws<ArgumentException>(() => changes.Put(Ref.Get(0, 0), 1));
        }

        [Fact]
        public void SourceWithoutTrailingNewlineAndTrailingGarbage()
        {
            // No EOL after %%EOF.
            byte[] noEol = WriterDocs.Build(XRefKind.Table);
            Array.Resize(ref noEol, noEol.Length - 1);
            Assert.Equal((byte)'F', noEol[noEol.Length - 1]);
            AssertSaves(noEol);

            // Junk after %%EOF, inside the last 1024 bytes.
            byte[] junk = WriterDocs.Build(XRefKind.Stream, suffix: "\0\0 trailing junk \xff\xfe\n");
            AssertSaves(junk);
        }

        private static void AssertSaves(byte[] original)
        {
            PdfFile file = PdfFile.Open(original);
            Ref extraRef;
            PdfChangeSet changes = StandardChanges(file, out extraRef);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);
            PdfFile reopened = PdfFile.Open(saved);
            Assert.False(reopened.Xref.ParsedWithRecovery);
            AssertStandardChanges(reopened, extraRef);
            AssertStructure(original, saved, reopened, changes);
        }

        [Theory]
        [InlineData(XRefKind.Table)]
        [InlineData(XRefKind.Stream)]
        public void OffsetsAreRelativeToTheHeader(XRefKind kind)
        {
            byte[] original = WriterDocs.Build(kind, prefix: "garbage before the header\r\n");
            PdfFile file = PdfFile.Open(original);
            Assert.Equal(27, ((Core.Stream)file.Stream).Start);
            Ref extraRef;
            PdfChangeSet changes = StandardChanges(file, out extraRef);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);
            PdfFile reopened = PdfFile.Open(saved);
            Assert.False(reopened.Xref.ParsedWithRecovery);
            AssertStandardChanges(reopened, extraRef);
            AssertStructure(original, saved, reopened, changes);
        }

        [Theory]
        [InlineData(XRefKind.Table)]
        [InlineData(XRefKind.Stream)]
        [InlineData(XRefKind.ObjectStream)]
        public void FileOpenedThroughRecoveryGetsASelfContainedXRef(XRefKind kind)
        {
            // Break startxref so that the xref cannot be read and the engine rebuilds it.
            string text = Latin1(WriterDocs.Build(kind));
            int at = text.LastIndexOf("startxref\n", StringComparison.Ordinal) + "startxref\n".Length;
            int end = text.IndexOf('\n', at);
            text = text.Substring(0, at) + "7" + text.Substring(end);
            text = text.Replace("xref\n0 5", "xrex\n0 5");
            byte[] original = CoreUtils.StringToBytes(text);

            PdfFile file = PdfFile.Open(original);
            Assert.True(file.Xref.ParsedWithRecovery);
            Assert.Equal("Original", file.DocumentInfo.Title);

            Ref extraRef;
            PdfChangeSet changes = StandardChanges(file, out extraRef);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);

            // The saved file opens without any recovery, through its own self-contained section.
            PdfFile reopened = PdfFile.Open(saved);
            Assert.False(reopened.Xref.ParsedWithRecovery);
            AssertStandardChanges(reopened, extraRef);
            AssertStructure(original, saved, reopened, changes);
            Assert.DoesNotContain("/Prev", Tail(original, saved));
            Assert.Equal(1, reopened.Catalog.NumPages);
            Assert.True(DeepEqual(file.Xref.Fetch(Ref.Get(3, 0)), reopened.Xref.Fetch(Ref.Get(3, 0))));
            Assert.True(DeepEqual(file.Xref.Fetch(Ref.Get(2, 0)), reopened.Xref.Fetch(Ref.Get(2, 0))));
        }

        [Fact]
        public void ObjectsOfObjectStreamsAreRewrittenAsPlainObjects()
        {
            byte[] original = WriterDocs.Build(XRefKind.ObjectStream);
            PdfFile file = PdfFile.Open(original);
            Assert.False(file.Xref.GetEntry(4).Uncompressed);
            Assert.False(file.Xref.GetEntry(1).Uncompressed);

            Ref extraRef;
            PdfChangeSet changes = StandardChanges(file, out extraRef);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, original, changes);
            PdfFile reopened = PdfFile.Open(saved);
            Assert.True(reopened.Xref.GetEntry(4).Uncompressed);
            Assert.True(reopened.Xref.GetEntry(1).Uncompressed);
            Assert.Equal("Changed title", reopened.DocumentInfo.Title);
            // An object that stayed in the object stream is still readable.
            Assert.Equal("WriterTests", reopened.DocumentInfo.Producer);
        }

        [Fact]
        public void LoadedDocumentIsNotModifiedBySaving()
        {
            byte[] original = WriterDocs.Build(XRefKind.Table);
            PdfFile file = PdfFile.Open(original);
            var streamDict = new Dict();
            var stream = new StringStream(StreamText(), streamDict);
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
            changes.PutNew(stream);
            PdfDocumentWriter.SaveIncremental(file, original, changes);
            // The source dictionary got neither /Filter nor /Length.
            Assert.False(streamDict.Has("Filter"));
            Assert.False(streamDict.Has("Length"));
        }

        [Fact]
        public void SaveToFileReplacesTheFileTheDocumentWasOpenedFrom()
        {
            string dir = Path.Combine(Path.GetTempPath(), "writer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "doc.pdf");
                byte[] original = WriterDocs.Build(XRefKind.Table);
                File.WriteAllBytes(path, original);

                // Open(Stream) copies the data and does not keep the file: dispose it, then save over it.
                PdfFile file;
                using (var fs = File.OpenRead(path)) file = PdfFile.Open(fs);
                Ref extraRef;
                PdfChangeSet changes = StandardChanges(file, out extraRef);
                PdfDocumentWriter.SaveToFile(file, changes, path);

                byte[] onDisk = File.ReadAllBytes(path);
                Assert.True(onDisk.Length > original.Length);
                Assert.Equal(original, Slice(onDisk, original.Length));
                AssertStandardChanges(PdfFile.Open(onDisk), extraRef);
                // No temporary file is left behind.
                Assert.Equal(new[] { path }, Directory.GetFiles(dir));

                // The document that was loaded from the old file still reads (it lives in memory) and can be saved again.
                Assert.Equal("Original", file.DocumentInfo.Title);
                Ref again;
                PdfDocumentWriter.SaveToFile(file, GetBytes(original), StandardChanges(file, out again, "Again"), path);
                AssertStandardChanges(PdfFile.Open(File.ReadAllBytes(path)), again, "Again");

                // A new target path works too.
                string other = Path.Combine(dir, "copy.pdf");
                PdfDocumentWriter.SaveToFile(file, changes, other);
                Assert.True(File.Exists(other));
                Assert.Equal(2, Directory.GetFiles(dir).Length);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void SaveToFileLeavesTheTargetUntouchedOnFailure()
        {
            string dir = Path.Combine(Path.GetTempPath(), "writer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "doc.pdf");
                byte[] original = WriterDocs.Build(XRefKind.Table);
                File.WriteAllBytes(path, original);
                PdfFile file = PdfFile.Open(original);
                PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);
                // A value the serializer cannot write makes no error, but a table cannot hold object stream entries.
                changes.Add(Ref.Get(9, 0), ChangeEntry.InObjectStream(Ref.Get(5, 0), 0));
                Assert.Throws<ArgumentException>(() => PdfDocumentWriter.SaveToFile(file, original, changes, path));
                Assert.Equal(original, File.ReadAllBytes(path));
                Assert.Equal(new[] { path }, Directory.GetFiles(dir));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static byte[] GetBytes(byte[] b) { return b; }

        private static byte[] Slice(byte[] b, int length)
        {
            var r = new byte[length];
            Buffer.BlockCopy(b, 0, r, 0, length);
            return r;
        }

        [Fact]
        public void GetOriginalBytesNeedsAMemoryFile()
        {
            byte[] original = WriterDocs.Build(XRefKind.Table);
            Assert.Same(original, PdfDocumentWriter.GetOriginalBytes(PdfFile.Open(original)));
        }
    }
}
