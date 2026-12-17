// Ported from pdf.js src/core/char_code_map.js and src/core/to_unicode_map.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// CharCodeMap is the storage of CMap, ToUnicode and CIDToGIDMap entries. JavaScript's Array/Map split
// (codes in [0, 0xFFFF] index an array, others a Map) is kept; values must not be null.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
    public sealed class CharCodeMap
    {
        // Build the reverse map once linear searches have visited this many times the number of entries.
        private const int ReverseMapFactor = 32;

        private List<int> _codes = new List<int>();
        private object[] _dense = new object[0];
        private Dictionary<object, int> _reverse;
        private Dictionary<int, object> _sparse;
        private long _visited;

        public int Size { get { return _codes.Count; } }

        public object Get(int code)
        {
            if ((code & 0xffff) == code)
            {
                return code < _dense.Length ? _dense[code] : null;
            }
            object v;
            return _sparse != null && _sparse.TryGetValue(code, out v) ? v : null;
        }

        public bool Has(int code)
        {
            return Get(code) != null;
        }

        public void Set(int code, object value)
        {
            if (value == null) throw new ArgumentNullException("value");
            _reverse = null;

            if ((code & 0xffff) == code)
            {
                if (code >= _dense.Length)
                {
                    Array.Resize(ref _dense, Math.Max(code + 1, Math.Min(0x10000, _dense.Length * 2)));
                }
                if (_dense[code] == null) _codes.Add(code);
                _dense[code] = value;
                return;
            }
            if (_sparse == null) _sparse = new Dictionary<int, object>();
            if (!_sparse.ContainsKey(code)) _codes.Add(code);
            _sparse[code] = value;
        }

        /// <summary>Iterates the entries in insertion order.</summary>
        public void ForEach(Action<int, object> callback)
        {
            for (int i = 0, ii = _codes.Count; i < ii; i++)
            {
                int code = _codes[i];
                callback(code, Get(code));
            }
        }

        /// <summary>The first inserted code mapping to <paramref name="value"/>, or -1 if absent.</summary>
        public int CharCodeOf(object value)
        {
            if (_reverse == null && _visited > ReverseMapFactor * (long)Size)
            {
                var reverse = new Dictionary<object, int>();
                ForEach((code, entry) =>
                {
                    if (!reverse.ContainsKey(entry)) reverse[entry] = code;
                });
                _reverse = reverse;
            }
            if (_reverse != null)
            {
                int c;
                return value != null && _reverse.TryGetValue(value, out c) ? c : -1;
            }
            for (int i = 0, ii = _codes.Count; i < ii; i++)
            {
                if (Equals(Get(_codes[i]), value))
                {
                    _visited += i + 1;
                    return _codes[i];
                }
            }
            _visited += _codes.Count;
            return -1;
        }

        public CharCodeMap Clone()
        {
            var map = new CharCodeMap();
            map._codes = new List<int>(_codes);
            map._dense = (object[])_dense.Clone();
            map._sparse = _sparse == null ? null : new Dictionary<int, object>(_sparse);
            return map;
        }
    }

    /// <summary>A char code to Unicode map (pdf.js ToUnicodeMap and IdentityToUnicodeMap share this shape).</summary>
    public interface IToUnicodeMap
    {
        int Size { get; }

        /// <summary>Calls back with the char code and the first code point of its entry.</summary>
        void ForEach(Action<int, int> callback);

        bool Has(int charCode);

        /// <summary>The entry (a string), or null when the code is not mapped.</summary>
        object Get(int charCode);

        int CharCodeOf(object value);

        void Amend(CharCodeMap map);
    }

    public sealed class ToUnicodeMap : IToUnicodeMap
    {
        private readonly CharCodeMap _map;

        public ToUnicodeMap(CharCodeMap cmap)
        {
            if (cmap == null) throw new ArgumentNullException("cmap");
            _map = cmap;
        }

        public int Size { get { return _map.Size; } }

        public void ForEach(Action<int, int> callback)
        {
            _map.ForEach((charCode, entry) =>
            {
                callback(charCode, CodePointAt0((string)entry));
            });
        }

        // entry.codePointAt(0); -1 stands for undefined (empty string).
        private static int CodePointAt0(string s)
        {
            if (s.Length == 0) return -1;
            if (s.Length > 1 && char.IsHighSurrogate(s[0]) && char.IsLowSurrogate(s[1]))
            {
                return char.ConvertToUtf32(s[0], s[1]);
            }
            return s[0];
        }

        public bool Has(int charCode) { return _map.Has(charCode); }

        public object Get(int charCode) { return _map.Get(charCode); }

        public int CharCodeOf(object value) { return _map.CharCodeOf(value); }

        public void Amend(CharCodeMap map)
        {
            map.ForEach((charCode, entry) => { _map.Set(charCode, entry); });
        }
    }

    public sealed class IdentityToUnicodeMap : IToUnicodeMap
    {
        private readonly int _firstChar;
        private readonly int _lastChar;

        public IdentityToUnicodeMap(int firstChar, int lastChar)
        {
            _firstChar = firstChar;
            _lastChar = lastChar;
        }

        public int FirstChar { get { return _firstChar; } }

        public int LastChar { get { return _lastChar; } }

        public int Size { get { return _lastChar + 1 - _firstChar; } }

        public void ForEach(Action<int, int> callback)
        {
            for (int i = _firstChar, ii = _lastChar; i <= ii; i++) callback(i, i);
        }

        public bool Has(int charCode) { return _firstChar <= charCode && charCode <= _lastChar; }

        public object Get(int charCode)
        {
            return _firstChar <= charCode && charCode <= _lastChar ? ((char)charCode).ToString() : null;
        }

        /// <summary>The value itself when it is an integer (int, or integral double) inside the range; else -1.</summary>
        public int CharCodeOf(object value)
        {
            int v;
            if (value is int) v = (int)value;
            else if (value is double && Math.Floor((double)value) == (double)value && Math.Abs((double)value) < int.MaxValue) v = (int)(double)value;
            else return -1;
            return v >= _firstChar && v <= _lastChar ? v : -1;
        }

        public void Amend(CharCodeMap map)
        {
            throw new InvalidOperationException("Should not call amend()");
        }
    }
}
