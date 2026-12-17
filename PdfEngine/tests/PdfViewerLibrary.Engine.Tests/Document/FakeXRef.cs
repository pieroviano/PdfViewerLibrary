using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    /// <summary>In-memory IXRef: a dictionary of Ref to object, like pdf.js's XRefMock.</summary>
    internal sealed class FakeXRef : IXRef
    {
        private readonly Dictionary<string, object> _objects = new Dictionary<string, object>();
        public int FetchCount;

        public Ref Add(int num, object value)
        {
            Ref r = Ref.Get(num, 0);
            _objects[r.ToString()] = value;
            var d = value as Dict;
            if (d != null)
            {
                d.AssignXref(this);
                d.ObjId = r.ToString();
            }
            return r;
        }

        public object Fetch(Ref r, bool suppressEncryption = false)
        {
            FetchCount++;
            object v;
            if (!_objects.TryGetValue(r.ToString(), out v)) return null;
            return v;
        }

        public object FetchIfRef(object o)
        {
            var r = o as Ref;
            return r != null ? Fetch(r) : o;
        }

        public object PdfManager { get { return null; } }

        /// <summary>New dictionary bound to this xref from key/value pairs.</summary>
        public Dict D(params object[] kv)
        {
            var d = new Dict(this);
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        public static List<object> L(params object[] items)
        {
            return new List<object>(items);
        }

        public static Name N(string s)
        {
            return Name.Get(s);
        }
    }
}
