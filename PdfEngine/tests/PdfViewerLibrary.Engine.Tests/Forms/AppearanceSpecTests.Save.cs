using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using PdfViewerLibrary.Engine.Tests.Forms.Oracles;
using PdfViewerLibrary.Engine.Writing;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;
using static PdfViewerLibrary.Engine.Tests.Forms.AppearanceTestKit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public partial class AppearanceSpecTests
    {
        private static readonly Ref WidgetRef = Ref.Get(123, 0);

        private static PdfChangeSet SaveWidget(WidgetAnnotation w, object value, FakeXRef xref, int? rotation = null)
        {
            FormValueEntry entry = Entry(w, value, rotation);
            var changes = new PdfChangeSet(2);
            w.SaveInto(changes, entry, xref);
            return changes;
        }

        private static Ref FreshRef(PdfChangeSet changes, params int[] existing)
        {
            foreach (KeyValuePair<Ref, ChangeEntry> kv in changes.GetSortedItems()) if (Array.IndexOf(existing.Length == 0 ? new[] { 123 } : existing, kv.Key.Num) < 0) return kv.Key;
            return null;
        }

        private static void AssertSaveCase(OracleCase c, PdfChangeSet changes, string oldKey)
        {
            Assert.Equal((int)c.Get("data.length"), changes.Count);
            Assert.Equal(c.Get("oldData.ref"), "123 0 R");
            Assert.Equal((string)c.Get(oldKey), Serialize(changes, WidgetRef));
        }

        private static void RegisterTextSaveCases()
        {
            const string old = "oldData.data (the /M date replaced by (date))";

            Register(TextSuite, "should save text", c =>
            {
                var xref = new FakeXRef();
                TextWidgetAnnotation w = TextWith(null, widgetRef: WidgetRef, xref: xref);
                PdfChangeSet changes = SaveWidget(w, "hello world", xref);
                AssertSaveCase(c, changes, old);
                Assert.Equal((string)c.Get("newData.data"), Serialize(changes, FreshRef(changes)));
            });

            Register(TextSuite, "should save rotated text", c =>
            {
                var xref = new FakeXRef();
                TextWidgetAnnotation w = TextWith(null, widgetRef: WidgetRef, xref: xref);
                PdfChangeSet changes = SaveWidget(w, "hello world", xref, 90);
                AssertSaveCase(c, changes, old);
                Assert.Equal((string)c.Get("newData.data"), Serialize(changes, FreshRef(changes)));
            });

            Register(TextSuite, "should save Japanese text", c =>
            {
                var xref = new FakeXRef();
                TextWidgetAnnotation w = TextWith((x, d, f) => UseGoth(x, d, f), widgetRef: WidgetRef, xref: xref);
                PdfChangeSet changes = SaveWidget(w, AnnotationSpecOracle.Konnichiwa, xref);
                AssertSaveCase(c, changes, old);
                Assert.Equal((string)c.Get("newData.data"), Serialize(changes, FreshRef(changes)));
            });

            Register(TextSuite, "should compress and save text", c =>
            {
                var xref = new FakeXRef();
                TextWidgetAnnotation w = TextWith(null, widgetRef: WidgetRef, xref: xref);
                string value = Repeat("a", 256);
                PdfChangeSet changes = SaveWidget(w, value, xref);
                AssertSaveCase(c, changes, old);
                // The stream is written compressed: smaller than a third of the 256 chars, with /Filter /FlateDecode.
                var sb = new System.Text.StringBuilder();
                PdfSerializer.WriteObject(FreshRef(changes), changes.Get(FreshRef(changes)).Value, sb);
                string written = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"^\d+ 0 obj", "2 0 obj");
                Assert.StartsWith("2 0 obj\n<< /Subtype /Form /Resources << /Font << /Helv 314 0 R>>>> /BBox [0 0 32 10] /Filter /FlateDecode /Length ", written);
                int len = int.Parse(written.Substring(written.IndexOf("/Length ") + 8, written.IndexOf(">>", written.IndexOf("/Length ")) - written.IndexOf("/Length ") - 8));
                Assert.True(len < (double)c.Get("compressedStream.length is less than"));
                var stream = (BaseStream)changes.Get(FreshRef(changes)).Value; stream.Reset();
                Assert.Equal((string)c.Get("FlateStream(compressedStream).getString()"), stream.GetString());
            });

            Register(TextSuite, "should save the text in two fields with the same name", c =>
            {
                var xref = new FakeXRef();
                Ref parentRef = Ref.Get(125, 0);
                Dict fonts;
                Dict d1 = WidgetDict(xref, "Tx", out fonts);
                d1.Set("Parent", parentRef);
                Dict d2 = d1.Clone();
                xref.Add(123, d1);
                xref.Add(124, d2);
                xref.Add(125, xref.D("Kids", L(Ref.Get(123, 0), Ref.Get(124, 0)), "T", "foo"));
                IList<Annotation> annots = BuildMany(xref, null, Ref.Get(123, 0), Ref.Get(124, 0));
                var changes = new PdfChangeSet(4);
                foreach (Annotation a in annots)
                {
                    var w = (WidgetAnnotation)a;
                    w.SaveInto(changes, Entry(w, "hello world"), xref);
                }
                Assert.Equal((int)c.Get("data.length"), changes.Count);
                Assert.Equal((string)c.Get("data1.data"), Serialize(changes, Ref.Get(123, 0), 4, 123, 124, 125));
                Assert.Equal((string)c.Get("data2.data"), Serialize(changes, Ref.Get(124, 0), 4, 123, 124, 125));
                Assert.Equal((string)c.Get("parentData.data"), Serialize(changes, parentRef, 4, 123, 124, 125));
            });
        }
    }
}
