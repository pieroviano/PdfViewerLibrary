// Ported from pdf.js src/core/char_code_map.js (project pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>
    /// Map from 32-bit char codes to values (boxed <c>int</c> for cids, <c>string</c> for bf chars).
    /// Codes up to 0xFFFF use a dense array, larger ones a dictionary; iteration is in insertion order.
    /// </summary>
    public sealed class CharCodeMap
    {
        // Build the reverse map once linear searches have visited this many times the number of entries.
        private const int ReverseMapFactor = 32;

        private List<uint> _codes = new List<uint>();
        private object[] _dense = new object[0];
        private Dictionary<uint, object> _sparse;
        private Dictionary<object, uint> _reverse;
        private long _visited;

        public int Size { get { return _codes.Count; } }

        /// <summary>The value for <paramref name="code"/>, or null when absent.</summary>
        public object Get(uint code)
        {
            if (code <= 0xffff)
            {
                return code < (uint)_dense.Length ? _dense[code] : null;
            }
            object v;
            return _sparse != null && _sparse.TryGetValue(code, out v) ? v : null;
        }

        public bool Has(uint code) { return Get(code) != null; }

        public void Set(uint code, object value)
        {
            _reverse = null;
            if (code <= 0xffff)
            {
                if (code >= (uint)_dense.Length)
                {
                    Array.Resize(ref _dense, (int)Math.Min(0x10000, Math.Max(code + 1, (uint)_dense.Length * 2)));
                }
                if (_dense[code] == null) _codes.Add(code);
                _dense[code] = value;
                return;
            }
            if (_sparse == null) _sparse = new Dictionary<uint, object>();
            if (!_sparse.ContainsKey(code)) _codes.Add(code);
            _sparse[code] = value;
        }

        /// <summary>Iterates the entries in insertion order.</summary>
        public void ForEach(Action<uint, object> callback)
        {
            List<uint> codes = _codes;
            for (int i = 0, ii = codes.Count; i < ii; i++)
            {
                uint code = codes[i];
                callback(code, Get(code));
            }
        }

        /// <summary>First inserted code mapping to <paramref name="value"/>, or -1 if absent.</summary>
        public long CharCodeOf(object value)
        {
            if (_reverse == null && _visited > (long)ReverseMapFactor * Size)
            {
                var reverse = new Dictionary<object, uint>();
                ForEach(delegate (uint code, object entry)
                {
                    if (!reverse.ContainsKey(entry)) reverse[entry] = code;
                });
                _reverse = reverse;
            }
            if (value == null) return -1;
            if (_reverse != null)
            {
                uint c;
                return _reverse.TryGetValue(value, out c) ? c : -1;
            }
            List<uint> codes = _codes;
            for (int i = 0, ii = codes.Count; i < ii; i++)
            {
                if (value.Equals(Get(codes[i])))
                {
                    _visited += i + 1;
                    return codes[i];
                }
            }
            _visited += codes.Count;
            return -1;
        }

        public CharCodeMap Clone()
        {
            var map = new CharCodeMap();
            map._codes = new List<uint>(_codes);
            map._dense = (object[])_dense.Clone();
            map._sparse = _sparse == null ? null : new Dictionary<uint, object>(_sparse);
            return map;
        }
    }
}
