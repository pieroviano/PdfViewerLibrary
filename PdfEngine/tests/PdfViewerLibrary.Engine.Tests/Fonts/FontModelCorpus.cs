// Helpers of the font model corpus tests: loads the fonts of the first pages of a corpus PDF through FontLoader and
// extracts the text of the page's text-showing operators through the fonts (no content stream interpreter needed).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    internal sealed class ShownString
    {
        public string FontResource;
        public TranslatedFont Font;
        public string Chars;
    }

    internal sealed class PageFonts
    {
        public string File;
        public int PageIndex;
        public Dictionary<string, TranslatedFont> Fonts = new Dictionary<string, TranslatedFont>();
        public List<ShownString> Shown = new List<ShownString>();
    }

    internal static class FontModelCorpus
    {
        public static PageFonts Load(string fileName, int pageIndex, FontLoader loader = null)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(fileName), null);
            return Load(file, fileName, pageIndex, loader);
        }

        public static PageFonts Load(PdfFile file, string fileName, int pageIndex, FontLoader loader = null)
        {
            if (loader == null) loader = new FontLoader(file.Xref);
            var result = new PageFonts { File = fileName, PageIndex = pageIndex };
            Page page = file.Catalog.GetPage(pageIndex);
            Dict resources = page.Resources;
            Dict fonts = resources.Get("Font") as Dict;
            if (fonts != null)
            {
                foreach (string key in fonts.GetKeys())
                {
                    result.Fonts[key] = loader.LoadFont(key, null, resources);
                }
            }
            ScanText(file, page, result);
            return result;
        }

        private static byte[] ContentBytes(Page page)
        {
            var ms = new MemoryStream();
            var stream = page.Content as BaseStream;
            var list = page.Content as List<object>;
            if (stream != null) Append(ms, stream);
            else if (list != null)
            {
                foreach (object o in list)
                {
                    var s = o as BaseStream;
                    if (s != null) Append(ms, s);
                }
            }
            return ms.ToArray();
        }

        private static void Append(MemoryStream ms, BaseStream s)
        {
            s.Reset();
            byte[] b = s.GetBytes();
            ms.Write(b, 0, b.Length);
            ms.WriteByte((byte)'\n');
        }

        private static void ScanText(PdfFile file, Page page, PageFonts result)
        {
            byte[] content = ContentBytes(page);
            var parser = new PdfViewerLibrary.Engine.Core.Parser(new Lexer(new PdfViewerLibrary.Engine.Core.Stream(content)), file.Xref);
            var args = new List<object>();
            string current = null;
            bool inInline = false;
            for (int guard = 0; guard < 2000000; guard++)
            {
                object obj;
                try { obj = parser.GetObj(); }
                catch (Exception) { break; }
                if (ReferenceEquals(obj, Primitives.EOF)) break;
                var cmd = obj as Cmd;
                if (cmd == null)
                {
                    args.Add(obj);
                    if (args.Count > 64) args.RemoveAt(0);
                    continue;
                }
                string op = cmd.Value;
                if (inInline)
                {
                    if (op == "EI") inInline = false;
                    args.Clear();
                    continue;
                }
                switch (op)
                {
                    case "BI":
                        inInline = true;
                        break;
                    case "Tf":
                        if (args.Count >= 2 && args[args.Count - 2] is Name) current = ((Name)args[args.Count - 2]).Value;
                        break;
                    case "Tj":
                    case "'":
                        if (args.Count >= 1 && args[args.Count - 1] is string) Show(result, current, (string)args[args.Count - 1]);
                        break;
                    case "\"":
                        if (args.Count >= 1 && args[args.Count - 1] is string) Show(result, current, (string)args[args.Count - 1]);
                        break;
                    case "TJ":
                        if (args.Count >= 1 && args[args.Count - 1] is List<object>)
                        {
                            foreach (object item in (List<object>)args[args.Count - 1])
                            {
                                if (item is string) Show(result, current, (string)item);
                            }
                        }
                        break;
                }
                args.Clear();
            }
        }

        private static void Show(PageFonts result, string fontResource, string chars)
        {
            TranslatedFont font;
            if (fontResource == null || !result.Fonts.TryGetValue(fontResource, out font)) return;
            result.Shown.Add(new ShownString { FontResource = fontResource, Font = font, Chars = chars });
        }

        /// <summary>The Unicode of every shown string, in content order.</summary>
        public static string ExtractText(PageFonts page)
        {
            var sb = new StringBuilder();
            foreach (ShownString s in page.Shown)
            {
                var font = s.Font.Font as Font;
                if (font == null) continue;
                foreach (Glyph g in font.CharsToGlyphs(s.Chars)) sb.Append(g.Unicode);
            }
            return sb.ToString();
        }
    }
}
