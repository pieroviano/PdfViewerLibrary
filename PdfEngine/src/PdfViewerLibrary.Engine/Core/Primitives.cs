// Ported from pdf.js src/core/primitives.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
//
// Value representation (mirrors pdf.js): null -> null, bool -> bool, integer -> int (see PdfNumber),
// real -> double, string -> string of Latin-1 byte chars, name -> Name, array -> List<object>,
// dictionary -> Dict, stream -> BaseStream, reference -> Ref, operator -> Cmd, end of input -> Primitives.EOF.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Marker type of the <see cref="Primitives.EOF"/> and <see cref="Primitives.CircularRef"/> singletons.</summary>
    public sealed class Marker
    {
        private readonly string _name;
        internal Marker(string name) { _name = name; }
        public override string ToString() { return _name; }
    }

    public static class Primitives
    {
        public static readonly Marker CircularRef = new Marker("CIRCULAR_REF");
        public static readonly Marker EOF = new Marker("EOF");

        public static void ClearPrimitiveCaches()
        {
            Cmd.Cache.Clear();
            Name.Cache.Clear();
            Ref.Cache.Clear();
        }

        public static bool IsName(object v, string name = null)
        {
            var n = v as Name;
            return n != null && (name == null || n.Value == name);
        }

        public static bool IsCmd(object v, string cmd = null)
        {
            var c = v as Cmd;
            return c != null && (cmd == null || c.Value == cmd);
        }

        public static bool IsDict(object v, string type = null)
        {
            var d = v as Dict;
            return d != null && (type == null || IsName(d.Get("Type"), type));
        }

        public static bool IsRefsEqual(Ref v1, Ref v2)
        {
            return v1.Num == v2.Num && v1.Gen == v2.Gen;
        }
    }

    /// <summary>A PDF name object; interned, so reference equality is value equality.</summary>
    public sealed class Name
    {
        internal static readonly ConcurrentDictionary<string, Name> Cache = new ConcurrentDictionary<string, Name>();

        private Name(string name) { Value = name; }

        /// <summary>The name without the leading slash (pdf.js <c>name.name</c>).</summary>
        public string Value { get; private set; }

        public static Name Get(string name)
        {
            if (name == null) throw new ArgumentNullException("name", "Name: The \"name\" must be a string.");
            Name n;
            if (!Cache.TryGetValue(name, out n))
            {
                n = Cache.GetOrAdd(name, new Name(name));
            }
            return n;
        }

        public override string ToString() { return "/" + Value; }
    }

    /// <summary>A content-stream operator or punctuation token; interned.</summary>
    public sealed class Cmd
    {
        internal static readonly ConcurrentDictionary<string, Cmd> Cache = new ConcurrentDictionary<string, Cmd>();

        private Cmd(string cmd) { Value = cmd; }

        /// <summary>The operator text (pdf.js <c>cmd.cmd</c>).</summary>
        public string Value { get; private set; }

        public static Cmd Get(string cmd)
        {
            if (cmd == null) throw new ArgumentNullException("cmd", "Cmd: The \"cmd\" must be a string.");
            Cmd c;
            if (!Cache.TryGetValue(cmd, out c))
            {
                c = Cache.GetOrAdd(cmd, new Cmd(cmd));
            }
            return c;
        }

        public override string ToString() { return Value; }
    }

    /// <summary>An indirect reference ("12 0 R"); interned.</summary>
    public sealed class Ref
    {
        internal static readonly ConcurrentDictionary<string, Ref> Cache = new ConcurrentDictionary<string, Ref>();
        private static readonly Regex RefPattern = new Regex(@"^([1-9][0-9]*)R([1-9][0-9]*)?$", RegexOptions.CultureInvariant);

        private readonly string _str;

        private Ref(string str, int num, int gen)
        {
            _str = str;
            Num = num;
            Gen = gen;
        }

        public int Num { get; private set; }
        public int Gen { get; private set; }

        /// <summary>Compact form, "12R" or "12R3", used as hash key.</summary>
        public override string ToString() { return _str; }

        public static Ref FromString(string str)
        {
            Ref r;
            if (Cache.TryGetValue(str, out r)) return r;
            Match m = RefPattern.Match(str);
            if (!m.Success) return null;
            int num, gen = 0;
            if (!int.TryParse(m.Groups[1].Value, out num)) return null;
            if (m.Groups[2].Success && !int.TryParse(m.Groups[2].Value, out gen)) return null;
            return Cache.GetOrAdd(str, new Ref(str, num, gen));
        }

        public static Ref Get(int num, int gen)
        {
            string str = gen == 0 ? num + "R" : num + "R" + gen;
            Ref r;
            if (!Cache.TryGetValue(str, out r))
            {
                r = Cache.GetOrAdd(str, new Ref(str, num, gen));
            }
            return r;
        }
    }

    /// <summary>Set of references, keyed by number and generation.</summary>
    public sealed class RefSet : IEnumerable<string>
    {
        private readonly HashSet<string> _set = new HashSet<string>();

        public RefSet() { }

        public RefSet(RefSet parent)
        {
            if (parent != null)
            {
                foreach (string s in parent._set) _set.Add(s);
            }
        }

        public bool Has(object refOrString) { return _set.Contains(KeyOf(refOrString)); }
        public void Put(object refOrString) { _set.Add(KeyOf(refOrString)); }
        public void Remove(object refOrString) { _set.Remove(KeyOf(refOrString)); }
        public void Clear() { _set.Clear(); }
        public int Count { get { return _set.Count; } }

        private static string KeyOf(object o)
        {
            if (o is Ref || o is string) return o.ToString();
            throw new ArgumentException("RefSet: Invalid \"ref\" value.");
        }

        public IEnumerator<string> GetEnumerator() { return _set.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    /// <summary>Map from references to values (pdf.js <c>RefMap</c>, the successor of <c>RefSetCache</c>).</summary>
    public sealed class RefMap<T> : IEnumerable<T>
    {
        private readonly Dictionary<string, T> _map = new Dictionary<string, T>();

        public int Size { get { return _map.Count; } }

        /// <summary>Returns the value, or <c>default(T)</c> when absent.</summary>
        public T Get(Ref r)
        {
            T v;
            _map.TryGetValue(r.ToString(), out v);
            return v;
        }

        public bool Has(Ref r) { return _map.ContainsKey(r.ToString()); }
        public void Put(Ref r, T obj) { _map[r.ToString()] = obj; }
        public void PutAlias(Ref r, Ref aliasRef) { _map[r.ToString()] = Get(aliasRef); }
        public void Remove(Ref r) { _map.Remove(r.ToString()); }
        public void Clear() { _map.Clear(); }

        public T GetOrPutComputed(Ref r, Func<Ref, T> callback)
        {
            string key = r.ToString();
            T v;
            if (!_map.TryGetValue(key, out v))
            {
                v = callback(r);
                _map[key] = v;
            }
            return v;
        }

        public IEnumerable<T> Values { get { return _map.Values; } }

        public IEnumerable<Ref> Keys
        {
            get { foreach (string k in _map.Keys) yield return Ref.FromString(k); }
        }

        public IEnumerable<KeyValuePair<Ref, T>> Items
        {
            get { foreach (var kv in _map) yield return new KeyValuePair<Ref, T>(Ref.FromString(kv.Key), kv.Value); }
        }

        public IEnumerator<T> GetEnumerator() { return _map.Values.GetEnumerator(); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }

    /// <summary>
    /// A PDF dictionary. Insertion order is preserved. When an <see cref="IXRef"/> is set, <see cref="Get"/>
    /// and <see cref="GetArray"/> resolve references transparently; <see cref="GetRaw"/> never does.
    /// A missing key yields <c>null</c> (there is no distinction between undefined and PDF null).
    /// </summary>
    public sealed class Dict : IEnumerable<KeyValuePair<string, object>>
    {
        private static readonly Dict EmptyDict = new Dict(null, true);

        private readonly Dictionary<string, object> _map = new Dictionary<string, object>();
        private readonly List<string> _keys = new List<string>();
        private readonly bool _readOnly;

        public Dict(IXRef xref = null) : this(xref, false) { }

        private Dict(IXRef xref, bool readOnly)
        {
            Xref = xref;
            _readOnly = readOnly;
        }

        public IXRef Xref { get; private set; }

        /// <summary>Object identifier ("12R") set by the owner, used for diagnostics and encryption.</summary>
        public string ObjId { get; set; }

        public bool SuppressEncryption { get; set; }

        public void AssignXref(IXRef newXref) { Xref = newXref; }

        public int Size { get { return _keys.Count; } }

        /// <summary>The shared, immutable empty dictionary.</summary>
        public static Dict Empty { get { return EmptyDict; } }

        private object GetValue(string key1, string key2)
        {
            object value = null;
            bool found = key1 != null && _map.TryGetValue(key1, out value);
            if (!found && key2 != null) _map.TryGetValue(key2, out value);
            var r = value as Ref;
            if (r != null && Xref != null) return Xref.Fetch(r, SuppressEncryption);
            return value;
        }

        /// <summary>Value for <paramref name="key1"/>, else <paramref name="key2"/>; references are resolved.</summary>
        public object Get(string key1, string key2 = null) { return GetValue(key1, key2); }

        /// <summary>Like <see cref="Get"/>, but every element of a resulting array is resolved too (on a copy).</summary>
        public object GetArray(string key1, string key2 = null)
        {
            object value = GetValue(key1, key2);
            var list = value as List<object>;
            if (list != null)
            {
                var copy = new List<object>(list);
                for (int i = 0; i < copy.Count; i++)
                {
                    var r = copy[i] as Ref;
                    if (r != null && Xref != null) copy[i] = Xref.Fetch(r, SuppressEncryption);
                }
                return copy;
            }
            return value;
        }

        /// <summary>Value without dereferencing.</summary>
        public object GetRaw(string key)
        {
            object v = null;
            if (key != null) _map.TryGetValue(key, out v);
            return v;
        }

        public IEnumerable<string> GetKeys() { return _keys.ToArray(); }

        public IEnumerable<object> GetRawValues()
        {
            foreach (string k in _keys.ToArray()) yield return _map[k];
        }

        public IEnumerable<KeyValuePair<string, object>> GetRawEntries()
        {
            foreach (string k in _keys.ToArray()) yield return new KeyValuePair<string, object>(k, _map[k]);
        }

        public bool Has(string key) { return key != null && _map.ContainsKey(key); }

        public void Set(string key, object value)
        {
            if (_readOnly) throw new InvalidOperationException("Should not call `Set` on the empty dictionary.");
            if (key == null) throw new ArgumentNullException("key", "Dict.Set: The \"key\" must be a string.");
            if (!_map.ContainsKey(key)) _keys.Add(key);
            _map[key] = value;
        }

        public void SetIfNotExists(string key, object value) { if (!Has(key)) Set(key, value); }
        public void SetIfNumber(string key, object value) { if (PdfNumber.IsNumber(value)) Set(key, value); }
        public void SetIfArray(string key, object value) { if (value is List<object> || value is Array) Set(key, value); }
        public void SetIfDefined(string key, object value) { if (value != null) Set(key, value); }

        public void SetIfName(string key, object value)
        {
            var s = value as string;
            if (s != null) Set(key, Name.Get(s));
            else if (value is Name) Set(key, value);
        }

        public void SetIfDict(string key, object value) { if (value is Dict) Set(key, value); }

        public void Delete(string key)
        {
            if (_readOnly) throw new InvalidOperationException("Cannot modify the empty dictionary.");
            if (key != null && _map.Remove(key)) _keys.Remove(key);
        }

        public Dict Clone()
        {
            var d = new Dict(Xref);
            foreach (string k in _keys) d.Set(k, _map[k]);
            return d;
        }

        /// <summary>Enumerates entries, resolving references (pdf.js <c>[Symbol.iterator]</c>).</summary>
        public IEnumerator<KeyValuePair<string, object>> GetEnumerator()
        {
            foreach (string k in _keys.ToArray())
            {
                object v = _map[k];
                var r = v as Ref;
                if (r != null && Xref != null) v = Xref.Fetch(r, SuppressEncryption);
                yield return new KeyValuePair<string, object>(k, v);
            }
        }

        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }

        public static Dict Merge(IXRef xref, IEnumerable<object> dictArray, bool mergeSubDicts = false)
        {
            var merged = new Dict(xref);
            var properties = new Dictionary<string, List<object>>();
            var order = new List<string>();

            foreach (object o in dictArray)
            {
                var dict = o as Dict;
                if (dict == null) continue;
                foreach (var kv in dict.GetRawEntries())
                {
                    List<object> property;
                    if (!properties.TryGetValue(kv.Key, out property))
                    {
                        property = new List<object>();
                        properties[kv.Key] = property;
                        order.Add(kv.Key);
                    }
                    if (property.Count > 0 && !(mergeSubDicts && kv.Value is Dict)) continue;
                    property.Add(kv.Value);
                }
            }
            foreach (string name in order)
            {
                List<object> values = properties[name];
                if (values.Count == 1 || !(values[0] is Dict))
                {
                    merged.Set(name, values[0]);
                    continue;
                }
                var sub = new Dict(xref);
                foreach (object v in values)
                {
                    foreach (var kv in ((Dict)v).GetRawEntries()) sub.SetIfNotExists(kv.Key, kv.Value);
                }
                if (sub.Size > 0) merged.Set(name, sub);
            }
            return merged.Size > 0 ? merged : Empty;
        }
    }
}
