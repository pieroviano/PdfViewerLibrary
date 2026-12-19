// Design after the `changes` RefMap of pdf.js src/core/worker.js (saveDocument) and src/core/writer.js
// (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Writing
{
    /// <summary>One new, replaced or deleted object of an incremental update (pdf.js <c>{ data, objStreamRef, index }</c>).</summary>
    public sealed class ChangeEntry
    {
        private ChangeEntry() { }

        /// <summary>The value to serialize (a Dict, BaseStream, array, number, ...).</summary>
        public object Value { get; private set; }

        /// <summary>An already serialized object body, written as is (pdf.js: <c>data</c> as a string).</summary>
        public string RawData { get; private set; }

        /// <summary>True for a deleted object: a free entry in the new xref section.</summary>
        public bool IsDeleted { get; private set; }

        /// <summary>The object stream holding the object; only for xref streams, the object itself is not written.</summary>
        public Ref ObjStreamRef { get; private set; }

        /// <summary>The index of the object inside <see cref="ObjStreamRef"/>.</summary>
        public int Index { get; private set; }

        public static ChangeEntry FromValue(object value) { return new ChangeEntry { Value = value }; }

        public static ChangeEntry FromRaw(string data)
        {
            if (data == null) throw new ArgumentNullException("data");
            return new ChangeEntry { RawData = data };
        }

        public static ChangeEntry Deleted() { return new ChangeEntry { IsDeleted = true }; }

        public static ChangeEntry InObjectStream(Ref objStreamRef, int index)
        {
            if (objStreamRef == null) throw new ArgumentNullException("objStreamRef");
            return new ChangeEntry { ObjStreamRef = objStreamRef, Index = index };
        }
    }

    /// <summary>
    /// The objects an incremental save adds, replaces or deletes, plus a reference allocator that never collides
    /// with the objects of the source document. Not thread safe.
    /// </summary>
    public sealed class PdfChangeSet
    {
        private readonly RefMap<ChangeEntry> _changes = new RefMap<ChangeEntry>();
        private int _nextNum;

        /// <summary>A change set whose allocator starts after the last object of <paramref name="file"/> (and its /Size).</summary>
        public PdfChangeSet(PdfFile file)
        {
            if (file == null) throw new ArgumentNullException("file");
            int next = file.Xref.EntryCount;
            Dict trailer = file.Xref.Trailer;
            object size = trailer != null ? trailer.Get("Size") : null;
            if (PdfNumber.IsInteger(size)) next = Math.Max(next, PdfNumber.ToInt(size));
            _nextNum = Math.Max(next, 1);
        }

        /// <summary>A change set whose allocator starts at <paramref name="firstFreeNum"/> (for synthetic updates).</summary>
        public PdfChangeSet(int firstFreeNum)
        {
            _nextNum = Math.Max(firstFreeNum, 1);
        }

        public int Count { get { return _changes.Size; } }

        /// <summary>The object number the next <see cref="AllocateRef"/> returns.</summary>
        public int NextNum { get { return _nextNum; } }

        /// <summary>A new, never used reference (generation 0).</summary>
        /// <exception cref="FormatError">The object numbers of the document are used up (a damaged /Size).</exception>
        public Ref AllocateRef()
        {
            if (_nextNum <= 0 || _nextNum >= int.MaxValue) throw new FormatError("No object number is left for a new object.");
            return Ref.Get(_nextNum++, 0);
        }

        public bool Contains(Ref r) { return _changes.Has(r); }

        /// <summary>The pending change of <paramref name="r"/>, or null.</summary>
        public ChangeEntry Get(Ref r) { return _changes.Get(r); }

        /// <summary>Replaces or adds an object; strings are PDF strings (Latin-1 bytes) and are encrypted when the document is.</summary>
        public void Put(Ref r, object value)
        {
            Add(r, ChangeEntry.FromValue(value));
        }

        /// <summary>Adds a new object under a freshly allocated reference and returns that reference.</summary>
        public Ref PutNew(object value)
        {
            Ref r = AllocateRef();
            Put(r, value);
            return r;
        }

        /// <summary>Adds an already serialized object body (not encrypted by the writer).</summary>
        public void PutRaw(Ref r, string data)
        {
            Add(r, ChangeEntry.FromRaw(data));
        }

        /// <summary>Marks an object as deleted (a free xref entry with an incremented generation).</summary>
        public void Delete(Ref r)
        {
            Add(r, ChangeEntry.Deleted());
        }

        public void Add(Ref r, ChangeEntry entry)
        {
            if (r == null) throw new ArgumentNullException("r");
            if (entry == null) throw new ArgumentNullException("entry");
            if (r.Num <= 0) throw new ArgumentException("Object number 0 is reserved.", "r");
            if (r.Gen < 0 || r.Gen > 65535) throw new FormatError("Object " + r + " has a generation number outside 0..65535.");
            if (r.Num == int.MaxValue) throw new FormatError("Object " + r + " leaves no number for the new cross-reference entry.");
            _changes.Put(r, entry);
            if (r.Num >= _nextNum) _nextNum = r.Num + 1;
        }

        /// <summary>The changes, ordered by object number.</summary>
        public List<KeyValuePair<Ref, ChangeEntry>> GetSortedItems()
        {
            var list = new List<KeyValuePair<Ref, ChangeEntry>>(_changes.Items);
            // Stable: equal numbers keep insertion order.
            var indexed = new List<KeyValuePair<int, KeyValuePair<Ref, ChangeEntry>>>(list.Count);
            for (int i = 0; i < list.Count; i++) indexed.Add(new KeyValuePair<int, KeyValuePair<Ref, ChangeEntry>>(i, list[i]));
            indexed.Sort(delegate(KeyValuePair<int, KeyValuePair<Ref, ChangeEntry>> a, KeyValuePair<int, KeyValuePair<Ref, ChangeEntry>> b)
            {
                int c = a.Value.Key.Num.CompareTo(b.Value.Key.Num);
                return c != 0 ? c : a.Key.CompareTo(b.Key);
            });
            var result = new List<KeyValuePair<Ref, ChangeEntry>>(list.Count);
            foreach (var kv in indexed) result.Add(kv.Value);
            return result;
        }
    }
}
