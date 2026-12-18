// Ported from pdf.js src/core/glyphlist.js (commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0,
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Adobe Glyph List (names to Unicode) and the ZapfDingbats list. The data is generated
// (GlyphList.Generated.cs). pdf.js' addAMSGlyphsUnicode/addGlyphsUnicodeSequences extend the map used for text
// extraction, which also holds strings, hence GlyphsUnicodeTextMap.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Fonts
{
    public static partial class GlyphList
    {
        private static readonly Lazy<Dictionary<string, int>> _glyphsUnicode =
            new Lazy<Dictionary<string, int>>(() => FontData.ParseNameInt(GlyphsUnicodeData, true));

        private static readonly Lazy<Dictionary<string, int>> _dingbatsGlyphsUnicode =
            new Lazy<Dictionary<string, int>>(() => FontData.ParseNameInt(DingbatsGlyphsUnicodeData, true));

        /// <summary>Glyph name to Unicode value (insertion order of the pdf.js table). Shared; do not modify.</summary>
        public static Dictionary<string, int> GetGlyphsUnicode()
        {
            return _glyphsUnicode.Value;
        }

        /// <summary>ZapfDingbats glyph name (a1...) to Unicode value. Shared; do not modify.</summary>
        public static Dictionary<string, int> GetDingbatsGlyphsUnicode()
        {
            return _dingbatsGlyphsUnicode.Value;
        }

        /// <summary>Adds the AMS (TeX) glyph names; only used for the extracted text.</summary>
        public static void AddAMSGlyphsUnicode(GlyphsUnicodeTextMap t)
        {
            Fill(t, AmsGlyphsUnicodeData);
        }

        /// <summary>Adds the glyph names made of several characters; only used for the extracted text.</summary>
        public static void AddGlyphsUnicodeSequences(GlyphsUnicodeTextMap t)
        {
            Fill(t, GlyphsUnicodeSequencesData);
        }

        private static void Fill(GlyphsUnicodeTextMap t, object[] data)
        {
            for (int i = 0; i < data.Length; i += 2)
            {
                t.Set((string)data[i], data[i + 1]);
            }
        }
    }

    /// <summary>
    /// A glyph name to Unicode map whose values are an <c>int</c> code point or a <c>string</c> (several
    /// characters), layered over a parent like a JavaScript prototype chain (<c>Object.create(parent)</c>).
    /// </summary>
    public sealed class GlyphsUnicodeTextMap
    {
        private readonly Dictionary<string, object> _own = new Dictionary<string, object>();
        private readonly GlyphsUnicodeTextMap _parent;
        private readonly Dictionary<string, int> _baseMap;

        public GlyphsUnicodeTextMap(Dictionary<string, int> baseMap)
        {
            if (baseMap == null) throw new ArgumentNullException("baseMap");
            _baseMap = baseMap;
        }

        public GlyphsUnicodeTextMap(GlyphsUnicodeTextMap parent)
        {
            if (parent == null) throw new ArgumentNullException("parent");
            _parent = parent;
        }

        /// <summary>Sets an own entry; <paramref name="value"/> is an int code point or a string.</summary>
        public void Set(string name, object value)
        {
            if (!(value is int) && !(value is string))
            {
                throw new ArgumentException("The value must be an int or a string.", "value");
            }
            _own[name] = value;
        }

        public bool TryGetValue(string name, out object value)
        {
            for (var m = this; m != null; m = m._parent)
            {
                if (m._own.TryGetValue(name, out value)) return true;
                if (m._baseMap != null)
                {
                    int i;
                    if (m._baseMap.TryGetValue(name, out i))
                    {
                        value = i;
                        return true;
                    }
                }
            }
            value = null;
            return false;
        }

        /// <summary>The int or string value, or null when the glyph name is unknown.</summary>
        public object this[string name]
        {
            get
            {
                object v;
                return TryGetValue(name, out v) ? v : null;
            }
        }
    }
}
