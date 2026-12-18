// Ported from pdf.js src/core/default_appearance.js (FakeUnicodeFont: constructor, descendantFontRef, baseFontRef,
// resources, createFontResources) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: a Type 0 font that is not embedded (so the engine draws it with its substitute font) with an Identity-H
// encoding where the code is the UTF-16 code unit, used to draw text the field font cannot encode on screen and on paper.
// Deviation: pdf.js measures the glyph widths with a canvas (measureText of "1000px sans-serif" or "monospace"). The engine
// has no canvas: the widths come from the standard Helvetica metrics (the bundled substitute for a sans-serif font is
// metric compatible with Helvetica) or Courier (600) for the monospace family used for comb fields; code points outside the
// Latin metrics (CJK ideographs, kana, Hangul, full width forms) are 1000 wide and any other code point 556 wide.
// Left out: createAppearance and getFirstPositionInfo (they serve FreeText annotation editing, not form fields) and the
// persistent object references (the dictionaries are inlined in the resources, nothing is written to a file).
using System;
using System.Collections.Generic;
using System.Threading;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Forms
{
    internal sealed class FakeUnicodeFont
    {
        private static int _fontNameId;
        private static Dictionary<int, int> _helveticaWidths;

        private readonly string _fontFamily;
        private readonly SortedDictionary<int, int> _widths = new SortedDictionary<int, int>();
        private int _firstChar = int.MaxValue;
        private int _lastChar = int.MinValue;

        public FakeUnicodeFont(string fontFamily)
        {
            _fontFamily = fontFamily;
            FontName = "InvalidPDFjsFont_" + fontFamily + "_" + Interlocked.Increment(ref _fontNameId);
        }

        public string FontName { get; private set; }

        /// <summary>The width (1/1000 em) of a UTF-16 code unit in the stand-in font.</summary>
        internal static int MeasureWidth(int code, string fontFamily)
        {
            if (fontFamily == "monospace") return 600;
            if (code == 0xA0) code = 0x20;
            Dictionary<int, int> table = HelveticaWidths();
            int width;
            if (table.TryGetValue(code, out width)) return width;
            if (SubstituteFont.IsCjk(code)) return 1000;
            return 556;
        }

        private static Dictionary<int, int> HelveticaWidths()
        {
            if (_helveticaWidths != null) return _helveticaWidths;
            var table = new Dictionary<int, int>();
            object metrics;
            if (FontMetrics.GetMetrics().TryGetValue("Helvetica", out metrics))
            {
                var widths = metrics as Dictionary<string, int>;
                Dictionary<string, int> glyphs = GlyphList.GetGlyphsUnicode();
                if (widths != null)
                {
                    foreach (KeyValuePair<string, int> kv in widths)
                    {
                        int unicode;
                        if (glyphs.TryGetValue(kv.Key, out unicode) && unicode > 0 && !table.ContainsKey(unicode)) table[unicode] = kv.Value;
                    }
                }
            }
            _helveticaWidths = table;
            return table;
        }

        /// <summary>pdf.js createFontResources: the resources dictionary (/Font with the fake font) for the characters of the text.</summary>
        public Dict CreateFontResources(string text)
        {
            foreach (char ch in text)
            {
                if (ch == '\r' || ch == '\n') continue;
                int code = ch;
                if (_widths.ContainsKey(code)) continue;
                _widths[code] = MeasureWidth(code, _fontFamily);
                _firstChar = Math.Min(code, _firstChar);
                _lastChar = Math.Max(code, _lastChar);
            }
            return Resources();
        }

        private Dict Resources()
        {
            var resources = new Dict();
            var font = new Dict();
            font.Set(FontName, BaseFont());
            resources.Set("Font", font);
            return resources;
        }

        private Dict BaseFont()
        {
            var baseFont = new Dict();
            baseFont.Set("BaseFont", Name.Get(FontName));
            baseFont.Set("Type", Name.Get("Font"));
            baseFont.Set("Subtype", Name.Get("Type0"));
            baseFont.Set("Encoding", Name.Get("Identity-H"));
            baseFont.Set("DescendantFonts", new List<object> { DescendantFont() });
            baseFont.Set("ToUnicode", Name.Get("Identity-H"));
            return baseFont;
        }

        private Dict FontDescriptor()
        {
            var fontDescriptor = new Dict();
            fontDescriptor.Set("Type", Name.Get("FontDescriptor"));
            fontDescriptor.Set("FontName", Name.Get(FontName));
            fontDescriptor.Set("FontFamily", "MyriadPro Regular");
            fontDescriptor.Set("FontBBox", new List<object> { 0, 0, 0, 0 });
            fontDescriptor.Set("FontStretch", Name.Get("Normal"));
            fontDescriptor.Set("FontWeight", 400);
            fontDescriptor.Set("ItalicAngle", 0);
            return fontDescriptor;
        }

        private Dict DescendantFont()
        {
            var descendantFont = new Dict();
            descendantFont.Set("BaseFont", Name.Get(FontName));
            descendantFont.Set("Type", Name.Get("Font"));
            descendantFont.Set("Subtype", Name.Get("CIDFontType0"));
            descendantFont.Set("CIDToGIDMap", Name.Get("Identity"));
            descendantFont.Set("FirstChar", _firstChar);
            descendantFont.Set("LastChar", _lastChar);
            descendantFont.Set("FontDescriptor", FontDescriptor());
            descendantFont.Set("DW", 1000);

            // [first [w w w] first2 [w ...]]: runs of consecutive codes.
            var widths = new List<object>();
            int currentChar = -1;
            List<object> currentWidths = null;
            foreach (KeyValuePair<int, int> kv in _widths)
            {
                if (currentChar < 0)
                {
                    currentChar = kv.Key;
                    currentWidths = new List<object> { kv.Value };
                    continue;
                }
                if (kv.Key == currentChar + currentWidths.Count)
                {
                    currentWidths.Add(kv.Value);
                }
                else
                {
                    widths.Add(currentChar);
                    widths.Add(currentWidths);
                    currentChar = kv.Key;
                    currentWidths = new List<object> { kv.Value };
                }
            }
            if (currentChar >= 0)
            {
                widths.Add(currentChar);
                widths.Add(currentWidths);
            }
            descendantFont.Set("W", widths);

            var cidSystemInfo = new Dict();
            cidSystemInfo.Set("Ordering", "Identity");
            cidSystemInfo.Set("Registry", "Adobe");
            cidSystemInfo.Set("Supplement", 0);
            descendantFont.Set("CIDSystemInfo", cidSystemInfo);
            return descendantFont;
        }
    }
}
