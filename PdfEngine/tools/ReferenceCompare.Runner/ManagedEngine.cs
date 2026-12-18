// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Text;

namespace PdfEngine.ReferenceCompare.Runner
{
    /// <summary>
    /// The managed engine as engine under test. Document data comes from <c>PdfFile</c>/<c>Catalog</c>; rendering and
    /// text extraction do not exist yet and report "not supported" so the runner skips them.
    /// </summary>
    public sealed class ManagedEngine : IEngineUnderTest, ITextEngineUnderTest
    {
        PdfFile _file;
        DocumentText _text;
        public double[] Shift;

        /// <summary>Glyph options (see GlyphHintingOptions.Parse); null reads PDFENGINE_GLYPH.</summary>
        public string GlyphSpec;

        public string Name { get { return "managed (PdfViewerLibrary.Engine)"; } }

        public void Load(byte[] pdf, string password)
        {
            _file = PdfFile.Open(pdf, password);
            var unused = _file.Catalog.NumPages;
            _text = new DocumentText(_file);
        }

        public int GetPageCount() { return Require().Catalog.NumPages; }

        public PixelImage RenderPage(int page, int dpi, bool antiAlias)
        {
            var options = new PageRenderOptions { Dpi = dpi, AntiAlias = antiAlias };
            // Measurement aid: PDFENGINE_GLYPH="key=value;..." (see GlyphHintingOptions.Parse), PDFENGINE_TEXTOFFSET="x,y".
            string glyph = GlyphSpec ?? Environment.GetEnvironmentVariable("PDFENGINE_GLYPH");
            if (!string.IsNullOrEmpty(glyph)) options.GlyphHinting = GlyphHintingOptions.Parse(glyph, options.GlyphHinting);
            string toff = Environment.GetEnvironmentVariable("PDFENGINE_TEXTOFFSET");
            if (!string.IsNullOrEmpty(toff))
            {
                string[] xy = toff.Split(',');
                options.TextOffsetX = options.TextOffsetXNoAa = double.Parse(xy[0], CultureInfo.InvariantCulture);
                options.TextOffsetY = double.Parse(xy[1], CultureInfo.InvariantCulture);
            }
            if (Shift != null) { options.TextOffsetX = options.TextOffsetXNoAa = Shift[0]; options.TextOffsetY = Shift[1]; }
            DibBitmap bmp = PageRenderer.Render(Require(), page - 1, options);
            byte[] bgra = bmp.ToBgraBytes();
            var rgb = new byte[bmp.Width * bmp.Height * 3];
            for (int i = 0, o = 0; i < bgra.Length; i += 4, o += 3)
            {
                int a = bgra[i + 3];
                rgb[o] = (byte)((bgra[i + 2] * a + 255 * (255 - a)) / 255);
                rgb[o + 1] = (byte)((bgra[i + 1] * a + 255 * (255 - a)) / 255);
                rgb[o + 2] = (byte)((bgra[i] * a + 255 * (255 - a)) / 255);
            }
            return new PixelImage(bmp.Width, bmp.Height, rgb);
        }

        public string DumpChars(int page)
        {
            var sb = new System.Text.StringBuilder();
            var layout = _text.GetPage(page - 1).Layout;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "pitch={0}", layout.Pitch));
            foreach (TextChar c in layout.Chars)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}|{1:F2}|{2:F2}|{3:F2}|{4:F2}|{5:F2}|{6}|{7:F4}|{8}|{9:F2}", c.Unicode, c.X, c.Y, c.Width, c.Height, c.FontSize, c.FontName, c.FontAverageWidth, c.Rotation, c.Baseline));
            sb.AppendLine("WORDS");
            foreach (TextWord w in layout.Words)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}|{1:F3}|{2:F3}|{3:F3}|{4:F3}|{5}", w.Text, w.X, w.Y, w.Width, w.Height, w.Baseline));
            return sb.ToString();
        }

        public string GetPageText(int page)
        {
            Require();
            return _text.GetPage(page - 1).Text;
        }

        public IList<WordData> GetWords(int page)
        {
            Require();
            var list = new List<WordData>();
            foreach (TextWord w in _text.GetPage(page - 1).Words)
            {
                list.Add(new WordData { Text = w.Text, X = w.BoundsX, Y = w.BoundsY, Width = w.BoundsWidth, Height = w.BoundsHeight, FontName = w.FontName, FontSize = w.FontSize });
            }
            return list;
        }

        public string GetExportText(bool physicalLayout)
        {
            Require();
            return _text.ExportText(physicalLayout);
        }

        public DocumentData GetDocumentData()
        {
            PdfFile file = Require();
            Catalog catalog = file.Catalog;
            var data = new DocumentData { Loaded = true, PageCount = catalog.NumPages };

            DocumentInfo info = file.DocumentInfo;
            if (info != null)
            {
                data.Metadata["title"] = info.Title; data.Metadata["author"] = info.Author;
                data.Metadata["subject"] = info.Subject; data.Metadata["keywords"] = info.Keywords;
                data.Metadata["creator"] = info.Creator; data.Metadata["producer"] = info.Producer;
                data.Metadata["creationDate"] = FormatDate(info.CreationDate);
                data.Metadata["lastModifiedDate"] = FormatDate(info.ModDate);
            }

            for (int i = 0; i < data.PageCount; i++)
            {
                var pd = new PageData { Index = i + 1 };
                try
                {
                    Page page = catalog.GetPage(i);
                    double[] view = page.View;
                    pd.WidthPoints = view[2] - view[0];
                    pd.HeightPoints = view[3] - view[1];
                    pd.Rotation = page.Rotate;
                    foreach (LinkAnnotation l in page.GetLinks())
                    {
                        var ld = new LinkData { Kind = KindOf(l.Target), Url = l.Target.Url };
                        if (l.Rect != null && l.Rect.Length == 4)
                        {
                            ld.HasBounds = true; ld.X = l.Rect[0]; ld.Y = l.Rect[1];
                            ld.Width = l.Rect[2] - l.Rect[0]; ld.Height = l.Rect[3] - l.Rect[1];
                        }
                        pd.Links.Add(ld);
                    }
                }
                catch (Exception ex) { pd.Error = ex.Message; }
                data.Pages.Add(pd);
            }

            List<OutlineItem> outline = catalog.DocumentOutline;
            if (outline != null) data.Outline = ConvertOutline(catalog, outline);
            return data;
        }

        static List<OutlineData> ConvertOutline(Catalog catalog, List<OutlineItem> items)
        {
            var list = new List<OutlineData>();
            foreach (var item in items)
            {
                var o = new OutlineData { Title = item.Title, Kind = KindOf(item), Page = PageOf(catalog, item.Dest) };
                o.Children = ConvertOutline(catalog, item.Items);
                list.Add(o);
            }
            return list;
        }

        static string KindOf(LinkTarget t)
        {
            if (!string.IsNullOrEmpty(t.Url)) return "ActionUri";
            if (t.Dest != null) return "ActionGoTo";
            if (!string.IsNullOrEmpty(t.Action)) return "ActionNamed";
            return "ActionUnknown";
        }

        /// <summary>1-based destination page; 0 when the destination cannot be resolved.</summary>
        static int PageOf(Catalog catalog, object dest)
        {
            try
            {
                var s = dest as string;
                if (s != null) dest = catalog.GetDestination(s);
                var arr = dest as List<object>;
                if (arr == null || arr.Count == 0) return 0;
                var r = arr[0] as Ref;
                if (r != null) return catalog.GetPageIndex(r) + 1;
                if (arr[0] is int) return (int)arr[0] + 1;
            }
            catch (Exception) { }
            return 0;
        }

        /// <summary>PDF date to yyyy-MM-ddTHH:mm:ss as written (time zone ignored, like the reference).</summary>
        public static string FormatDate(string pdfDate)
        {
            if (string.IsNullOrEmpty(pdfDate)) return null;
            Match m = Regex.Match(pdfDate, @"^(?:D:)?(\d{4})(\d{2})?(\d{2})?(\d{2})?(\d{2})?(\d{2})?");
            if (!m.Success) return null;
            Func<int, int, int> g = (i, def) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture) : def;
            return string.Format(CultureInfo.InvariantCulture, "{0:0000}-{1:00}-{2:00}T{3:00}:{4:00}:{5:00}",
                g(1, 0), g(2, 1), g(3, 1), g(4, 0), g(5, 0), g(6, 0));
        }

        PdfFile Require()
        {
            if (_file == null) throw new InvalidOperationException("No document loaded.");
            return _file;
        }

        public void Dispose() { _file = null; }
    }
}
