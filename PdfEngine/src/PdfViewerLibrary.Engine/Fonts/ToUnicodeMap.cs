// Ported from pdf.js src/core/to_unicode_map.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// CharCodeMap (the storage of CMap, ToUnicode and CIDToGIDMap entries) lives in CharCodeMap.cs.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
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
                callback((int)charCode, CodePointAt0((string)entry));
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

        public bool Has(int charCode) { return charCode >= 0 && _map.Has((uint)charCode); }

        public object Get(int charCode) { return charCode >= 0 ? _map.Get((uint)charCode) : null; }

        public int CharCodeOf(object value) { return (int)_map.CharCodeOf(value); }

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
