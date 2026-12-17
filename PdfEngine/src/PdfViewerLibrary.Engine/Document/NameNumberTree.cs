// Ported from pdf.js src/core/name_number_tree.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System.Collections;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>
    /// Insertion-ordered map with PDF-value keys (strings or numbers), standing in for the JS <c>Map</c> returned
    /// by <c>getAll()</c>. Integral doubles are normalised to <c>int</c> keys; null keys are not stored.
    /// </summary>
    public sealed class PdfMap : IEnumerable<KeyValuePair<object, object>>
    {
        private readonly Dictionary<object, object> _map = new Dictionary<object, object>();
        private readonly List<object> _keys = new List<object>();

        public int Count { get { return _keys.Count; } }

        public void Set(object key, object value)
        {
            if (key == null) return;
            if (key is double || key is long) key = PdfNumber.Normalize(PdfNumber.ToDouble(key));
            if (!_map.ContainsKey(key)) _keys.Add(key);
            _map[key] = value;
        }

        public bool ContainsKey(object key)
        {
            if (key == null) return false;
            if (key is double || key is long) key = PdfNumber.Normalize(PdfNumber.ToDouble(key));
            return _map.ContainsKey(key);
        }

        /// <summary>The value, or null when the key is absent.</summary>
        public object Get(object key)
        {
            if (key == null) return null;
            if (key is double || key is long) key = PdfNumber.Normalize(PdfNumber.ToDouble(key));
            object v;
            _map.TryGetValue(key, out v);
            return v;
        }

        public IEnumerator<KeyValuePair<object, object>> GetEnumerator()
        {
            foreach (object k in _keys) yield return new KeyValuePair<object, object>(k, _map[k]);
        }

        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    /// <summary>
    /// A NameTree/NumberTree (PDF 32000-1 sections 7.9.6 and 7.9.7). Keys are PDF strings (name trees) or
    /// numbers (number trees).
    /// </summary>
    public abstract class NameOrNumberTree
    {
        private const int MaxLevels = 10;
        private readonly object _root;
        private readonly IXRef _xref;
        private readonly string _type;

        protected NameOrNumberTree(object root, IXRef xref, string type)
        {
            _root = root;
            _xref = xref;
            _type = type;
        }

        public PdfMap GetAll(bool isRaw = false)
        {
            var map = new PdfMap();
            if (!IsTruthy(_root)) return map;
            var processed = new RefSet();
            var rootRef = _root as Ref;
            if (rootRef != null) processed.Put(rootRef);
            var queue = new List<object> { _root };
            for (int q = 0; q < queue.Count; q++)
            {
                var obj = _xref.FetchIfRef(queue[q]) as Dict;
                if (obj == null) continue;
                if (obj.Has("Kids"))
                {
                    var kids = obj.Get("Kids") as List<object>;
                    if (kids == null) continue;
                    foreach (object kid in kids)
                    {
                        var kidRef = kid as Ref;
                        if (kidRef != null)
                        {
                            if (processed.Has(kidRef))
                            {
                                throw new FormatError("Duplicate entry in \"" + _type + "\" tree.");
                            }
                            processed.Put(kidRef);
                        }
                        queue.Add(kid);
                    }
                    continue;
                }
                var entries = obj.Get(_type) as List<object>;
                if (entries == null) continue;
                for (int i = 0; i < entries.Count; i += 2)
                {
                    object value = i + 1 < entries.Count ? entries[i + 1] : null;
                    map.Set(isRaw ? entries[i] : _xref.FetchIfRef(entries[i]), isRaw ? value : _xref.FetchIfRef(value));
                }
            }
            return map;
        }

        /// <summary>Binary-searches the tree; returns the raw (possibly indirect) value, or null.</summary>
        public object GetRaw(object key)
        {
            if (!IsTruthy(_root)) return null;
            var kidsOrEntries = _xref.FetchIfRef(_root) as Dict;
            int loopCount = 0;

            while (kidsOrEntries != null && kidsOrEntries.Has("Kids"))
            {
                if (++loopCount > MaxLevels)
                {
                    PdfLog.Warn("Search depth limit reached for \"" + _type + "\" tree.");
                    return null;
                }
                var kids = kidsOrEntries.Get("Kids") as List<object>;
                if (kids == null) return null;

                int l = 0, r = kids.Count - 1;
                while (l <= r)
                {
                    int m = (l + r) >> 1;
                    var kid = _xref.FetchIfRef(kids[m]) as Dict;
                    var limits = kid == null ? null : kid.Get("Limits") as List<object>;
                    if (limits == null || limits.Count < 2) return null;

                    if (Less(key, _xref.FetchIfRef(limits[0])))
                    {
                        r = m - 1;
                    }
                    else if (Less(_xref.FetchIfRef(limits[1]), key))
                    {
                        l = m + 1;
                    }
                    else
                    {
                        kidsOrEntries = kid;
                        break;
                    }
                }
                if (l > r) return null;
            }
            if (kidsOrEntries == null) return null;

            var entries = kidsOrEntries.Get(_type) as List<object>;
            if (entries != null)
            {
                int l = 0, r = entries.Count - 2;
                while (l <= r)
                {
                    // Only even indices hold keys.
                    int tmp = (l + r) >> 1, m = tmp + (tmp & 1);
                    object currentKey = _xref.FetchIfRef(entries[m]);
                    if (Less(key, currentKey)) r = m - 2;
                    else if (Less(currentKey, key)) l = m + 2;
                    else return m + 1 < entries.Count ? entries[m + 1] : null;
                }
            }
            return null;
        }

        public object Get(object key)
        {
            return _xref.FetchIfRef(GetRaw(key));
        }

        // JS truthiness of a tree root: null and (never occurring here) false/0/"" are falsy.
        private static bool IsTruthy(object root)
        {
            return root != null;
        }

        // JS "a < b" for two strings (UTF-16 code unit order) or two numbers; false for anything else.
        private static bool Less(object a, object b)
        {
            var sa = a as string;
            var sb = b as string;
            if (sa != null && sb != null) return string.CompareOrdinal(sa, sb) < 0;
            if (PdfNumber.IsNumber(a) && PdfNumber.IsNumber(b)) return PdfNumber.ToDouble(a) < PdfNumber.ToDouble(b);
            return false;
        }
    }

    public sealed class NameTree : NameOrNumberTree
    {
        public NameTree(object root, IXRef xref) : base(root, xref, "Names") { }
    }

    public sealed class NumberTree : NameOrNumberTree
    {
        public NumberTree(object root, IXRef xref) : base(root, xref, "Nums") { }
    }
}
