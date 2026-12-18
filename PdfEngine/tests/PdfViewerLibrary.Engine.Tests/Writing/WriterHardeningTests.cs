// Original tests (Apache-2.0) for the phase 7 fuzzing fixes in the writer.
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Tests.Forms;
using PdfViewerLibrary.Engine.Writing;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    public class WriterHardeningTests
    {
        [Fact]
        public void AnExhaustedObjectNumberSpaceIsAFormatErrorNotAnOverflow()
        {
            var changes = new PdfChangeSet(int.MaxValue);
            Assert.Throws<FormatError>(() => changes.AllocateRef());
            Assert.Throws<FormatError>(() => changes.PutNew(1));

            var other = new PdfChangeSet(5);
            Assert.Throws<FormatError>(() => other.Put(Ref.Get(int.MaxValue, 0), 1));
            Assert.Equal(0, other.Count);
            other.Put(Ref.Get(int.MaxValue - 1, 0), 1);
            Assert.Equal(int.MaxValue, other.NextNum);
            Assert.Throws<FormatError>(() => other.AllocateRef());
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(65536)]
        [InlineData(int.MinValue)]
        public void AGenerationNumberOutsideTheRangeIsAFormatError(int gen)
        {
            var changes = new PdfChangeSet(10);
            Assert.Throws<FormatError>(() => changes.Put(Ref.Get(7, gen), 1));
            Assert.Equal(0, changes.Count);
            changes.Put(Ref.Get(7, 65535), 1);
            Assert.Equal(1, changes.Count);
        }

        [Fact]
        public void ADocumentWhoseSizeIsInt32MaxCannotBeSavedButFailsWithAFormatError()
        {
            var b = new FormPdfBuilder().XrefStream(false);
            b.Text("t", value: "x");
            byte[] bytes = b.Build();
            string text = System.Text.Encoding.GetEncoding(28591).GetString(bytes);
            int at = text.LastIndexOf("/Size ", System.StringComparison.Ordinal);
            int end = at + 6;
            while (end < text.Length && char.IsDigit(text[end])) end++;
            string patched = text.Substring(0, at) + "/Size 2147483647" + text.Substring(end);
            PdfFile file = PdfFile.Open(System.Text.Encoding.GetEncoding(28591).GetBytes(patched), b.Password);
            file.AcroForm.SetValue("t", "changed");
            Assert.Throws<FormatError>(() => file.AcroForm.Save(file));
            Assert.Throws<FormatError>(() => file.AcroForm.Save(file, new PdfViewerLibrary.Engine.Forms.FormSaveOptions { Flatten = true }));
        }

        [Fact]
        public void AValueTheWriterCannotWriteBecomesNullSoTheDictionaryStaysWellFormed()
        {
            var dict = new Dict(null);
            dict.Set("P", Cmd.Get("q6d"));
            dict.Set("T", "list");
            var sb = new System.Text.StringBuilder();
            PdfSerializer.WriteValue(dict, sb, null);
            string text = sb.ToString();
            Assert.Contains("/P null", text);
            Assert.Contains("/T (list)", text);

            var array = new List<object> { 1, Cmd.Get("x"), 2 };
            sb.Length = 0;
            PdfSerializer.WriteValue(array, sb, null);
            Assert.Equal("[1 null 2]", sb.ToString());
        }

        [Fact]
        public void ChangesToOneObjectUnderTwoGenerationsAreWrittenOnceWithTheGenerationOfTheXref()
        {
            var b = new FormPdfBuilder().XrefStream(false);
            FormField t = b.Text("t", value: "x");
            byte[] bytes = b.Build();
            PdfFile file = PdfFile.Open(bytes, b.Password);
            Ref widget = file.AcroForm.FindField("t").Widgets[0].Ref;
            Assert.Equal(0, widget.Gen);
            var first = new Dict(null);
            first.Set("Marker", 1);
            var second = new Dict(null);
            second.Set("Marker", 2);

            var changes = new PdfChangeSet(file);
            changes.Put(widget, first);
            changes.Put(Ref.Get(widget.Num, 8), second);
            byte[] saved = PdfDocumentWriter.SaveIncremental(file, bytes, changes);

            PdfFile reopened = PdfFile.Open(saved, b.Password);
            Assert.Equal(0, reopened.Xref.GetEntry(widget.Num).Gen);
            var d = (Dict)reopened.Xref.Fetch(widget);
            Assert.Equal(2, d.Get("Marker"));
            string tail = System.Text.Encoding.GetEncoding(28591).GetString(saved, bytes.Length, saved.Length - bytes.Length);
            Assert.DoesNotContain(widget.Num + " 8 obj", tail);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(tail, "(^|\\n)" + widget.Num + " 0 obj").Cast<System.Text.RegularExpressions.Match>());
        }
    }
}
