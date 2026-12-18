// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: the public text facade. It feeds Page.GetTextContent
// through TextContentToChars (with the glyph advances of the real font) into TextPageLayout.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>The text of one page: the page text, the words, and the export text of the page.</summary>
    public sealed class PageText
    {
        private readonly TextPageLayout _layout;

        internal PageText(TextPageLayout layout, int pageNumber)
        {
            _layout = layout;
            PageNumber = pageNumber;
        }

        /// <summary>The 1-based page number.</summary>
        public int PageNumber { get; private set; }

        /// <summary>The layout the other members read.</summary>
        public TextPageLayout Layout { get { return _layout; } }

        /// <summary>The page text in physical layout (the ExportText(true) form of one page, ending with a form feed).</summary>
        public string Text { get { return _layout.Text; } }

        /// <summary>The page text in reading order.</summary>
        public string ReadingOrderText { get { return _layout.ReadingOrderText; } }

        /// <summary>The words with their bounds in the displayed page (points, from the top left).</summary>
        public IList<TextWord> Words { get { return _layout.Words; } }

        public string ExportText(bool physicalLayout)
        {
            return _layout.ExportText(physicalLayout);
        }

        /// <summary>Extracts the text of a page (0-based index).</summary>
        public static PageText Extract(PdfFile file, int pageIndex)
        {
            if (file == null) throw new ArgumentNullException("file");
            return Extract(file.Catalog.GetPage(pageIndex), null);
        }

        public static PageText Extract(Page page, TextLayoutOptions options)
        {
            if (page == null) throw new ArgumentNullException("page");
            TextContent content;
            try
            {
                // The layout works on single glyphs with their own positions (the pdf.js items merge runs and hide gaps).
                List<TextItem> glyphItems = new List<TextItem>();
                TextContent full = page.GetTextContent(new TextContentOptions
                {
                    DisableNormalization = true,
                    GlyphUnicode = NativeUnicode.Map,
                    GlyphItems = glyphItems,
                });
                content = new TextContent { Lang = full.Lang };
                foreach (KeyValuePair<string, TextStyle> kv in full.Styles) content.Styles[kv.Key] = kv.Value;
                foreach (TextItem gi in glyphItems) content.Items.Add(gi);
            }
            catch (Exception ex)
            {
                if (ex is MissingDataException) throw;
                PdfLog.Warn("Text extraction of page " + (page.PageIndex + 1) + " failed: " + ex.Message);
                content = new TextContent();
            }
            double[] view = page.View;
            double width = Math.Abs(view[2] - view[0]);
            double height = Math.Abs(view[3] - view[1]);
            PageViewport viewport = new PageViewport(view, 1, 1, page.Rotate);
            FontAdvances advances = new FontAdvances(page.Objects);
            List<TextChar> chars = TextContentToChars.Convert(content, viewport.Transform, advances.Advance, advances.BaseFontName, advances.VerticalMetrics, advances.ReportedFontName);
            TextPageLayout layout = new TextPageLayout(chars, new TextPageGeometry(width, height, page.Rotate), options ?? new TextLayoutOptions());
            return new PageText(layout, page.PageIndex + 1);
        }

        // Glyph advances by Unicode string for each loaded font.
        private sealed class FontAdvances
        {
            private readonly EvaluatorObjects _objects;
            private readonly Dictionary<string, Dictionary<string, double>> _byFont = new Dictionary<string, Dictionary<string, double>>();

            public FontAdvances(EvaluatorObjects objects)
            {
                _objects = objects;
            }

            private Font FontOf(string loadedName)
            {
                TranslatedFont translated;
                if (loadedName != null && _objects.Fonts.TryGetValue(loadedName, out translated))
                {
                    return translated.Font as Font;
                }
                return null;
            }

            // The PDF BaseFont (subset tag kept): the reference word list reports it as is.
            public string ReportedFontName(TextItem item, TextStyle style)
            {
                Font font = FontOf(item.FontName);
                return font != null ? font.Name : null;
            }

            public string BaseFontName(TextItem item, TextStyle style)
            {
                Font font = FontOf(item.FontName);
                if (font == null) return null;
                string name = font.StandardFontName ?? font.Name;
                int plus = name != null ? name.IndexOf('+') : -1;
                return plus == 6 ? name.Substring(7) : name;
            }

            // Embedded fonts: the word box is (Ascent - Descent) of the font descriptor times the size (measured:
            // recursiveCompositGlyf 800/-200 gives 70 at 70 pt, embedded ArialMT 1040/-325 gives 16 at 12 pt). Fonts
            // that are not embedded keep the standard metrics.
            public double[] VerticalMetrics(TextItem item, TextStyle style)
            {
                TranslatedFont translated;
                if (item.FontName == null || !_objects.Fonts.TryGetValue(item.FontName, out translated)) return null;
                Font font = translated.Font as Font;
                if (font == null || font.IsType3Font) return null;
                if (font.MissingFile)
                {
                    // Not embedded and drawn with a standard font: the reference uses the metrics of that font, not the descriptor
                    // (TimesNewRomanPSMT, descriptor 891/-216, gives 10 at 12 pt = 12 * (683 + 217) / 1000 truncated).
                    FontBasicMetrics basic;
                    if (font.StandardFontName != null && FontMetrics.GetFontBasicMetrics().TryGetValue(font.StandardFontName, out basic))
                    {
                        return new[] { basic.Ascent / 1000.0, basic.Descent / 1000.0 };
                    }
                    return null;
                }
                if (translated.Dict == null) return null;
                Dict descriptor = translated.Dict.Get("FontDescriptor") as Dict;
                if (descriptor == null)
                {
                    List<object> descendants = translated.Dict.Get("DescendantFonts") as List<object>;
                    Dict first = descendants != null && descendants.Count > 0 ? translated.Dict.Xref.FetchIfRef(descendants[0]) as Dict : null;
                    if (first != null) descriptor = first.Get("FontDescriptor") as Dict;
                }
                if (descriptor == null) return null;
                object a = descriptor.Get("Ascent"), d = descriptor.Get("Descent");
                if (!PdfNumber.IsNumber(a) || !PdfNumber.IsNumber(d)) return null;
                double ascent = PdfNumber.ToDouble(a) / 1000.0, descent = -Math.Abs(PdfNumber.ToDouble(d)) / 1000.0;
                if (ascent <= 0 || ascent - descent <= 0) return null;
                return new[] { ascent, descent };
            }

            public double Advance(TextItem item, TextStyle style, string character)
            {
                Dictionary<string, double> map;
                if (!_byFont.TryGetValue(item.FontName ?? string.Empty, out map))
                {
                    map = Build(FontOf(item.FontName));
                    _byFont[item.FontName ?? string.Empty] = map;
                }
                double w;
                if (map != null && map.TryGetValue(character, out w)) return w / 1000.0;
                return TextContentToChars.DefaultAdvance(item, style, character);
            }

            private static Dictionary<string, double> Build(Font font)
            {
                if (font == null || font.IsType3Font) return null;
                Dictionary<string, double> map = new Dictionary<string, double>(StringComparer.Ordinal);
                try
                {
                    List<int> codes = new List<int>();
                    if (font.Composite)
                    {
                        foreach (int code in font.Widths.Keys)
                        {
                            if (code >= 0 && code < 65536) codes.Add(code);
                            if (codes.Count > 20000) break;
                        }
                    }
                    else
                    {
                        for (int code = 0; code < 256; code++) codes.Add(code);
                    }
                    foreach (int code in codes)
                    {
                        string chars = font.Composite
                            ? new string(new[] { (char)(code >> 8), (char)(code & 255) })
                            : ((char)code).ToString();
                        List<Glyph> glyphs = font.CharsToGlyphs(chars);
                        if (glyphs.Count == 0) continue;
                        Glyph g = glyphs[0];
                        if (string.IsNullOrEmpty(g.Unicode) || g.Width <= 0) continue;
                        if (!map.ContainsKey(g.Unicode)) map[g.Unicode] = g.Width;
                    }
                }
                catch (Exception)
                {
                    // A broken font keeps the widths read so far.
                }
                return map;
            }
        }
    }

    /// <summary>The text of a document: pages, export and search.</summary>
    public sealed class DocumentText
    {
        private readonly PdfFile _file;
        private readonly PageText[] _pages;
        private readonly object _lock = new object();

        public DocumentText(PdfFile file)
        {
            if (file == null) throw new ArgumentNullException("file");
            _file = file;
            _pages = new PageText[file.Catalog.NumPages];
        }

        public int PageCount { get { return _pages.Length; } }

        /// <summary>The text of a page (0-based), extracted on first use.</summary>
        public PageText GetPage(int pageIndex)
        {
            if (pageIndex < 0 || pageIndex >= _pages.Length) throw new ArgumentOutOfRangeException("pageIndex");
            lock (_lock)
            {
                if (_pages[pageIndex] == null) _pages[pageIndex] = PageText.Extract(_file, pageIndex);
                return _pages[pageIndex];
            }
        }

        /// <summary>The text of the whole document (pages separated by form feeds), physical layout or reading order.</summary>
        public string ExportText(bool physicalLayout)
        {
            List<TextPageLayout> layouts = new List<TextPageLayout>();
            for (int i = 0; i < _pages.Length; i++) layouts.Add(GetPage(i).Layout);
            return TextPageLayout.ExportText(layouts, physicalLayout);
        }

        /// <summary>A searcher over all pages (see <see cref="TextSearcher"/>).</summary>
        public TextSearcher CreateSearcher()
        {
            List<TextPageLayout> layouts = new List<TextPageLayout>();
            for (int i = 0; i < _pages.Length; i++) layouts.Add(GetPage(i).Layout);
            return new TextSearcher(layouts);
        }
    }
}
