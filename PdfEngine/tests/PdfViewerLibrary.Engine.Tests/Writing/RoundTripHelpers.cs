// Test helpers shared by the writer round-trip tests.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Writing;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    internal static class RoundTripHelpers
    {
        /// <summary>The marker string the tests put in new objects; it must never show up in clear in an encrypted file.</summary>
        public const string Secret = "SECRET-ROUNDTRIP-VALUE";

        /// <summary>Content of the new stream: long enough to be compressed (and so to exercise filter + encryption).</summary>
        public static string StreamText()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 40; i++) sb.Append("BT /F1 12 Tf (").Append(Secret).Append(i).Append(") Tj ET\n");
            return sb.ToString();
        }

        public static string Latin1(byte[] bytes, int start = 0)
        {
            return CoreUtils.BytesToString(bytes, start, bytes.Length - start);
        }

        public static Ref RootRef(PdfFile file) { return (Ref)file.Trailer.GetRaw("Root"); }

        /// <summary>
        /// Standard edit: a new Info /Title (when the file has an Info dictionary), a new string+stream object that
        /// the catalog references as /WriterTest, and the changed catalog.
        /// </summary>
        public static PdfChangeSet StandardChanges(PdfFile file, out Ref extraRef, string title = "Changed title")
        {
            PdfChangeSet changes = PdfDocumentWriter.CreateChangeSet(file);

            var infoRef = file.Trailer.GetRaw("Info") as Ref;
            var info = file.Trailer.Get("Info") as Dict;
            if (infoRef != null && info != null)
            {
                Dict newInfo = info.Clone();
                newInfo.Set("Title", title);
                changes.Put(infoRef, newInfo);
            }

            var streamDict = new Dict();
            streamDict.Set("Note", Secret);
            Ref streamRef = changes.PutNew(new StringStream(StreamText(), streamDict));
            var extra = new Dict();
            extra.Set("Text", Secret);
            extra.Set("Number", 3.14159);
            extra.Set("Nested", new List<object> { 1, Name.Get("N#1"), new List<object> { "a(b)", streamRef } });
            extraRef = changes.PutNew(extra);

            Dict catalog = file.Root.Clone();
            catalog.Set("WriterTest", extraRef);
            changes.Put(RootRef(file), catalog);
            return changes;
        }

        /// <summary>Checks the values written by <see cref="StandardChanges"/> on a reopened file.</summary>
        public static void AssertStandardChanges(PdfFile saved, Ref extraRef, string title = "Changed title")
        {
            if (saved.Trailer.GetRaw("Info") is Ref) Assert.Equal(title, saved.DocumentInfo.Title);
            var extra = saved.Xref.Fetch(extraRef) as Dict;
            Assert.NotNull(extra);
            Assert.Equal(Secret, extra.Get("Text"));
            Assert.Equal(3.14159, PdfNumber.ToDouble(extra.Get("Number")), 10);
            var nested = (List<object>)extra.Get("Nested");
            Assert.Equal(1, nested[0]);
            Assert.Same(Name.Get("N#1"), nested[1]);
            var inner = (List<object>)nested[2];
            Assert.Equal("a(b)", inner[0]);
            var stream = saved.Xref.Fetch((Ref)inner[1]) as BaseStream;
            Assert.NotNull(stream);
            Assert.Equal(Secret, stream.Dict.Get("Note"));
            Assert.Equal(StreamText(), CoreUtils.BytesToString(stream.GetBytes()));
            Assert.Equal(extraRef, ((Dict)saved.Root).GetRaw("WriterTest"));
        }

        /// <summary>The unchanged-prefix check and "every new xref offset points to N G obj" check.</summary>
        public static void AssertStructure(byte[] original, byte[] saved, PdfFile reopened, PdfChangeSet changes)
        {
            Assert.True(saved.Length > original.Length);
            for (int i = 0; i < original.Length; i++)
            {
                if (original[i] != saved[i]) Assert.Fail("Original byte " + i + " changed.");
            }
            string text = Latin1(saved);
            int start = ((Core.Stream)reopened.Stream).Start;
            foreach (KeyValuePair<Ref, ChangeEntry> kv in changes.GetSortedItems())
            {
                XRefEntry entry = reopened.Xref.GetEntry(kv.Key.Num);
                if (kv.Value.IsDeleted)
                {
                    Assert.Null(entry);
                    continue;
                }
                Assert.NotNull(entry);
                Assert.True(entry.Uncompressed, "entry " + kv.Key + " should be a plain object");
                int pos = (int)entry.Offset + start;
                Assert.True(pos >= original.Length, "entry " + kv.Key + " points into the original bytes");
                string expected = kv.Key.Num + " " + kv.Key.Gen + " obj";
                Assert.True(string.CompareOrdinal(text, pos, expected, 0, expected.Length) == 0,
                    "entry " + kv.Key + " at " + pos + " does not point to \"" + expected + "\"");
            }
        }

        public static string Tail(byte[] original, byte[] saved)
        {
            return Latin1(saved, original.Length);
        }

        /// <summary>Structural equality of two parsed values (streams compare dictionaries and raw bytes).</summary>
        public static bool DeepEqual(object a, object b, int depth = 0)
        {
            if (depth > 12) return true;
            if (a == null || b == null) return a == null && b == null;
            if (a is Dict && b is Dict)
            {
                var da = (Dict)a;
                var db = (Dict)b;
                if (da.Size != db.Size) return false;
                foreach (KeyValuePair<string, object> kv in da.GetRawEntries())
                {
                    if (!db.Has(kv.Key) || !DeepEqual(kv.Value, db.GetRaw(kv.Key), depth + 1)) return false;
                }
                return true;
            }
            if (a is List<object> && b is List<object>)
            {
                var la = (List<object>)a;
                var lb = (List<object>)b;
                if (la.Count != lb.Count) return false;
                for (int i = 0; i < la.Count; i++) if (!DeepEqual(la[i], lb[i], depth + 1)) return false;
                return true;
            }
            if (a is BaseStream && b is BaseStream)
            {
                var sa = (BaseStream)a;
                var sb = (BaseStream)b;
                if (!DeepEqual(sa.Dict, sb.Dict, depth + 1)) return false;
                // The raw (still filter-encoded) bytes: decoding is not what the writer is about.
                sa = sa.GetOriginalStream();
                sb = sb.GetOriginalStream();
                sa.Reset();
                sb.Reset();
                return CoreUtils.BytesToString(sa.GetBytes()) == CoreUtils.BytesToString(sb.GetBytes());
            }
            if (PdfNumber.IsNumber(a) && PdfNumber.IsNumber(b)) return PdfNumber.ToDouble(a) == PdfNumber.ToDouble(b);
            return a.Equals(b);
        }

        public static object TryFetch(PdfFile file, int num)
        {
            try { return file.Xref.Fetch(Ref.Get(num, 0)); }
            catch (Exception ex) { return "ERR:" + ex.GetType().Name; }
        }
    }
}
