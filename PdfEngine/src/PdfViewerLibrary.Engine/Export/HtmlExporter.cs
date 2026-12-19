// Original code for PdfViewerLibrary.Engine, the C# PDF engine: the HTML export. It reproduces the file layout of the replaced
// engine's ExportHtml (an index file, one file per page, PNG background images, JPEG extracted images, absolutely positioned
// text lines) that was observed as a black box; see Export/EXPORTS.md for the layout and for every difference. The text comes
// from the managed text layout (PageText), the images from the managed renderer and the operator list.
using System;
using System.Collections.Generic;
#if !ENGINE_NO_GDI
using System.Drawing;
using System.Drawing.Imaging;
#endif
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Canvas;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Text;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>An entry of the document outline for the HTML export: its title and the 1-based page it leads to (0 when unknown).</summary>
    public sealed class HtmlOutlineEntry
    {
        public HtmlOutlineEntry()
        {
            Items = new List<HtmlOutlineEntry>();
        }

        public string Title { get; set; }

        public int Page { get; set; }

        public List<HtmlOutlineEntry> Items { get; private set; }
    }

    /// <summary>The options of the HTML export (the members of <c>IExportHtmlParams</c>, with the defaults of the replaced engine).</summary>
    public sealed class HtmlExportOptions
    {
        public HtmlExportOptions()
        {
            ImageExtension = "png";
            EncodeName = "UTF-8";
            HtmlLinks = true;
            ComplexMode = true;
            Zoom = 1.5;
            JpegQuality = 85;
        }

        /// <summary>The format of the extracted images: "jpg" (or "jpeg") or "png". The page background is always PNG.</summary>
        public string ImageExtension { get; set; }

        /// <summary>The character set of the files (an Encoding name, also written in the meta element).</summary>
        public string EncodeName { get; set; }

        /// <summary>Also write the text that is hidden (smaller than 2 points).</summary>
        public bool OutputHiddenText { get; set; }

        /// <summary>Do not extract the images in simple mode and do not show the background image in complex mode.</summary>
        public bool IgnoreImages { get; set; }

        /// <summary>Wrap the words of a link annotation with an anchor (URI links; pages without rotation).</summary>
        public bool HtmlLinks { get; set; }

        /// <summary>Complex mode: a background image and absolutely positioned text per page; otherwise simple flowing text.</summary>
        public bool ComplexMode { get; set; }

        /// <summary>Write one file instead of a frameset, an index and one file per page.</summary>
        public bool NoFrames { get; set; }

        /// <summary>The scale of complex mode (1 = one CSS pixel per point).</summary>
        public double Zoom { get; set; }

        /// <summary>The quality of the extracted JPEG images, 1 to 100.</summary>
        public int JpegQuality { get; set; }

        /// <summary>The outline of the document, written when not null and not empty.</summary>
        public List<HtmlOutlineEntry> Outline { get; set; }
    }

    /// <summary>Writes pages of a document as HTML.</summary>
    public static class HtmlExporter
    {
        /// <summary>
        /// Exports pages <paramref name="firstPage"/> to <paramref name="lastPage"/> (1-based, clamped to the document). The output file
        /// is <paramref name="fileName"/>; the others are named after it without its extension. Returns the files written.
        /// </summary>
        /// <exception cref="ArgumentException">The encoding is unknown.</exception>
        public static List<string> Export(PdfFile file, string fileName, int firstPage, int lastPage, HtmlExportOptions options)
        {
            if (file == null) throw new ArgumentNullException("file");
            if (fileName == null) throw new ArgumentNullException("fileName");
            if (options == null) options = new HtmlExportOptions();
            Encoding encoding = Encoding.GetEncoding(options.EncodeName ?? "UTF-8");
            Session session = new Session(file, fileName, options, encoding);
            int count = file.Catalog.NumPages;
            session.First = Math.Max(1, firstPage);
            session.Last = Math.Min(count, lastPage);
            session.Run();
            return session.Files;
        }

        private sealed class Session
        {
            private readonly PdfFile _file;
            private readonly HtmlExportOptions _options;
            private readonly Encoding _encoding;
            private readonly string _directory;
            private readonly string _basePath;
            private readonly string _baseName;
            private readonly string _imageExtension;
            private readonly Dictionary<char, string> _escapes = new Dictionary<char, string>();
            private readonly CultureInfo _inv = CultureInfo.InvariantCulture;
            private readonly List<string> _styles = new List<string>();
            private readonly Dictionary<string, int> _styleIds = new Dictionary<string, int>();

            public Session(PdfFile file, string fileName, HtmlExportOptions options, Encoding encoding)
            {
                _file = file;
                _options = options;
                _encoding = Encoding.GetEncoding(encoding.WebName, new EncoderExceptionFallback(), new DecoderReplacementFallback("?"));
                string full = Path.GetFullPath(fileName);
                _directory = Path.GetDirectoryName(full);
                _basePath = Path.Combine(_directory, Path.GetFileNameWithoutExtension(full));
                _baseName = Path.GetFileNameWithoutExtension(full);
                string ext = (options.ImageExtension ?? "png").Trim().TrimStart('.').ToLowerInvariant();
                _imageExtension = ext == "png" ? "png" : "jpg";
                Files = new List<string>();
                OutputFile = full;
            }

            public int First, Last;

            public List<string> Files { get; private set; }

            public string OutputFile { get; private set; }

            private bool Complex { get { return _options.ComplexMode; } }

            private bool HasOutline { get { return _options.Outline != null && _options.Outline.Count > 0; } }

            public void Run()
            {
                if (_options.NoFrames)
                {
                    StringBuilder all = new StringBuilder();
                    Doctype(all, false);
                    all.Append("<html>\n<head>\n");
                    Head(all, TitleText());
                    all.Append("</head>\n<body bgcolor=\"#A0A0A0\" vlink=\"blue\" link=\"blue\">\n");
                    for (int page = First; page <= Last; page++)
                    {
                        if (Complex) ComplexPage(all, page, true);
                        else SimplePage(all, page);
                    }
                    if (!Complex && HasOutline) Outline(all);
                    all.Append("</body>\n</html>\n");
                    WriteText(OutputFile, all.ToString());
                    return;
                }

                StringBuilder frames = new StringBuilder();
                frames.Append("<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.01 Frameset//EN\"\n\"http://www.w3.org/TR/html4/frameset.dtd\">\n");
                frames.Append("<html>\n<head>\n");
                Head(frames, TitleText());
                frames.Append("</head>\n<frameset cols=\"100,*\">\n");
                frames.Append("<FRAME name=\"links\" src=\"").Append(Escape(_baseName)).Append("_ind.html\">\n");
                string contents = Complex ? _baseName + "-" + First.ToString(_inv) + ".html" : _baseName + "s.html";
                frames.Append("<frame name=\"contents\" src=\"").Append(Escape(contents)).Append("\">\n");
                frames.Append("</frameset>\n</html>\n");
                WriteText(OutputFile, frames.ToString());

                StringBuilder index = new StringBuilder();
                Doctype(index, false);
                index.Append("<html>\n<head>\n<title></title>\n</head>\n<body>\n");
                if (HasOutline)
                {
                    string href = Complex ? _baseName + "-outline.html" : _baseName + "s.html#outline";
                    index.Append("<a href=\"").Append(Escape(href)).Append("\" target=\"contents\">Outline</a><br>");
                }
                for (int page = First; page <= Last; page++)
                {
                    string n = page.ToString(_inv);
                    string href = Complex ? _baseName + "-" + n + ".html" : _baseName + "s.html#" + n;
                    index.Append("<a href=\"").Append(Escape(href)).Append("\" target=\"contents\" >Page ").Append(n).Append("</a><br>\n");
                }
                index.Append("</body>\n</html>\n");
                WriteText(_basePath + "_ind.html", index.ToString());

                if (Complex)
                {
                    for (int page = First; page <= Last; page++)
                    {
                        StringBuilder sb = new StringBuilder();
                        Doctype(sb, false);
                        sb.Append("<html>\n<head>\n");
                        Head(sb, "Page " + page.ToString(_inv));
                        sb.Append("</head>\n<body bgcolor=\"#FFFFFF\" vlink=\"blue\" link=\"blue\">\n");
                        ComplexPage(sb, page, false);
                        sb.Append("</body>\n</html>\n");
                        WriteText(_basePath + "-" + page.ToString(_inv) + ".html", sb.ToString());
                    }
                    if (HasOutline)
                    {
                        StringBuilder sb = new StringBuilder();
                        Doctype(sb, false);
                        sb.Append("<html>\n<head>\n<title>Document Outline</title>\n</head>\n<body>\n");
                        Outline(sb);
                        sb.Append("</body>\n</html>\n");
                        WriteText(_basePath + "-outline.html", sb.ToString());
                    }
                }
                else
                {
                    StringBuilder sb = new StringBuilder();
                    Doctype(sb, true);
                    sb.Append("<html>\n<head>\n<title>").Append(Escape(DocumentTitle())).Append("</title>\n</head>\n<body>\n");
                    for (int page = First; page <= Last; page++) SimplePage(sb, page);
                    if (HasOutline) Outline(sb);
                    sb.Append("</body>\n</html>\n");
                    WriteText(_basePath + "s.html", sb.ToString());
                }
            }

            private static void Doctype(StringBuilder sb, bool sameLineHtml)
            {
                sb.Append("<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.01 Transitional//EN\">");
                if (!sameLineHtml) sb.Append('\n');
            }

            private string DocumentTitle()
            {
                DocumentInfo info = _file.DocumentInfo;
                return info != null && !string.IsNullOrEmpty(info.Title) ? info.Title : string.Empty;
            }

            /// <summary>The document title, or without one the output path without its extension (as the replaced engine did).</summary>
            private string TitleText()
            {
                string title = DocumentTitle();
                return title.Length != 0 ? title : _basePath;
            }

            private void Head(StringBuilder sb, string title)
            {
                sb.Append("<title>").Append(Escape(title)).Append("</title>\n");
                sb.Append("<meta http-equiv=\"Content-Type\" content=\"text/html; charset=").Append(_options.EncodeName ?? "UTF-8").Append("\">\n");
                DocumentInfo info = _file.DocumentInfo;
                if (info == null) return;
                sb.Append("<meta name=\"generator\" content=\"PdfViewerLibrary\">\n");
                if (!string.IsNullOrEmpty(info.Author)) sb.Append("<meta name=\"author\" content=\"").Append(Escape(info.Author)).Append("\">\n");
                string date = IsoDate(info.CreationDate);
                if (date != null) sb.Append("<meta name=\"date\" content=\"").Append(date).Append("\">\n");
                if (!string.IsNullOrEmpty(info.Subject)) sb.Append("<meta name=\"subject\" content=\"").Append(Escape(info.Subject)).Append("\">\n");
            }

            /// <summary>"D:20111028134714-07'00'" as "2011-10-28T13:47:14+00:00": the local time as written, with a zero offset.</summary>
            private static string IsoDate(string pdfDate)
            {
                if (string.IsNullOrEmpty(pdfDate)) return null;
                Match m = Regex.Match(pdfDate, @"^D:(\d{4})(\d{2})?(\d{2})?(\d{2})?(\d{2})?(\d{2})?");
                if (!m.Success) return null;
                Func<int, string, string> g = (i, d) => m.Groups[i].Success ? m.Groups[i].Value : d;
                return g(1, "0000") + "-" + g(2, "01") + "-" + g(3, "01") + "T" + g(4, "00") + ":" + g(5, "00") + ":" + g(6, "00") + "+00:00";
            }

            // ---- Complex mode ----

            private sealed class Span
            {
                public string Text;
                public double Size;
                public string Family;
                public int Color;
                public bool Bold, Italic;
                public double Spacing;
            }

            private sealed class Line
            {
                public double X, Y;
                public List<Span> Spans = new List<Span>();
            }

            private void ComplexPage(StringBuilder sb, int pageNumber, bool singleFile)
            {
                Page page = _file.Catalog.GetPage(pageNumber - 1);
                double zoom = _options.Zoom > 0 ? _options.Zoom : 1;
                double[] view = page.View;
                double w = view[2] - view[0], h = view[3] - view[1];
                if (page.Rotate == 90 || page.Rotate == 270)
                {
                    double t = w;
                    w = h;
                    h = t;
                }
                int width = (int)(w * zoom), height = (int)(h * zoom);

                // A corrupt page loses its text or its background, not the whole export.
                List<Line> lines;
                try
                {
                    lines = BuildLines(PageText.Extract(page, null), zoom, page);
                }
                catch (Exception ex)
                {
                    if (!IsRecoverable(ex)) throw;
                    lines = new List<Line>();
                }
                string pngName = _baseName + pageNumber.ToString("000", _inv) + ".png";
                bool background = true;
                try
                {
                    WriteBackground(page, zoom, _basePath + pageNumber.ToString("000", _inv) + ".png", false);
                }
                catch (Exception ex)
                {
                    if (!IsRecoverable(ex)) throw;
                    background = false;
                }

                // Classes by first use. In one file (NoFrames) the class ids are unique over the document, because CSS class
                // rules are global; page files each start from ft0.
                if (!singleFile)
                {
                    _styles.Clear();
                    _styleIds.Clear();
                }
                int firstNewStyle = _styles.Count;
                List<string> styles = _styles;
                Dictionary<string, int> styleIds = _styleIds;
                StringBuilder body = new StringBuilder();
                foreach (Line line in lines)
                {
                    body.Append("<div style=\"position:absolute;top:").Append(((int)Math.Round(line.Y)).ToString(_inv)).Append(";left:")
                        .Append(((int)Math.Round(line.X)).ToString(_inv)).Append("\"><nobr>");
                    foreach (Span span in line.Spans)
                    {
                        string css = "vertical-align:top;font-size:" + ((int)Math.Max(1, Math.Round(span.Size * zoom, MidpointRounding.AwayFromZero))).ToString(_inv)
                            + "px;font-family:" + span.Family + ";color:#" + (span.Color & 0xFFFFFF).ToString("x6", _inv) + ";"
                            + (span.Bold ? "font-weight:bold;" : string.Empty) + (span.Italic ? "font-style:italic;" : string.Empty)
                            + "letter-spacing:" + (span.Spacing * zoom).ToString("0.00000", _inv) + "px;";
                        int id;
                        if (!styleIds.TryGetValue(css, out id))
                        {
                            id = styles.Count;
                            styles.Add(css);
                            styleIds[css] = id;
                        }
                        body.Append("<span class=\"ft").Append(id.ToString(_inv)).Append("\">").Append(span.Text).Append("</span>");
                    }
                    body.Append("</nobr></div>\n");
                }

                sb.Append("<!-- Page ").Append(pageNumber.ToString(_inv)).Append(" -->\n");
                sb.Append("<a name=\"").Append(pageNumber.ToString(_inv)).Append("\"></a>\n");
                sb.Append("<div style=\"position:relative;width:").Append(width.ToString(_inv)).Append(";height:").Append(height.ToString(_inv)).Append(";\">\n");
                if (styles.Count > firstNewStyle)
                {
                    sb.Append("<style type=\"text/css\">\n<!--\n");
                    for (int i = firstNewStyle; i < styles.Count; i++) sb.Append("\t.ft").Append(i.ToString(_inv)).Append('{').Append(styles[i]).Append("}\n");
                    sb.Append("-->\n</style>\n");
                }
                if (!_options.IgnoreImages && background)
                {
                    sb.Append("<img width=\"").Append(width.ToString(_inv)).Append("\" height=\"").Append(height.ToString(_inv)).Append("\" src=\"")
                        .Append(Escape(pngName)).Append("\" alt=\"background image\">\n");
                }
                sb.Append(body);
                sb.Append("</div>\n");
            }

            private List<Line> BuildLines(PageText text, double zoom, Page page)
            {
                List<Line> lines = new List<Line>();
                List<TextWord> words = new List<TextWord>();
                foreach (TextWord word in text.Words)
                {
                    if (word == null || string.IsNullOrEmpty(word.Text) || string.IsNullOrWhiteSpace(word.Text)) continue;
                    if (!_options.OutputHiddenText && word.FontSize < 2) continue;
                    words.Add(word);
                }
                List<LinkAnnotation> links = _options.HtmlLinks && page.Rotate == 0 ? SafeLinks(page) : new List<LinkAnnotation>();
                double[] view = page.View;

                Line current = null;
                TextWord previous = null;
                foreach (TextWord word in words)
                {
                    bool join = current != null && previous != null && previous.Rotation == word.Rotation
                        && Math.Abs(previous.Baseline - word.Baseline) <= 0.3 * Math.Min(previous.FontSize, word.FontSize)
                        && word.X >= previous.Right - 0.1 * word.FontSize && word.X - previous.Right <= 0.75 * word.FontSize;
                    if (!join)
                    {
                        current = new Line { X = word.X * zoom, Y = word.Y * zoom };
                        lines.Add(current);
                    }
                    string family = Family(word.FontName);
                    bool bold = word.FontName != null && Regex.IsMatch(word.FontName, "bold|black|heavy|semibold|demi", RegexOptions.IgnoreCase);
                    bool italic = word.FontName != null && Regex.IsMatch(word.FontName, "italic|oblique", RegexOptions.IgnoreCase);
                    string escaped = Escape(word.Text);
                    string href = LinkFor(links, view, word);
                    if (href != null) escaped = "<a href=\"" + Escape(href) + "\">" + escaped + "</a>";
                    double avg = family == "Courier" ? 0.6 : family == "Times" ? 0.45 : 0.5428;
                    double spacing = word.Text.Length > 0 ? (word.Width - word.Text.Length * avg * word.FontSize) / word.Text.Length : 0;
                    spacing = Math.Max(-word.FontSize, Math.Min(word.FontSize, spacing));

                    Span last = current.Spans.Count > 0 ? current.Spans[current.Spans.Count - 1] : null;
                    bool sameStyle = last != null && last.Family == family && last.Bold == bold && last.Italic == italic
                        && last.Color == word.Color && Math.Abs(last.Size - word.FontSize) < 0.01;
                    if (sameStyle)
                    {
                        // Words of one style share a span and its letter spacing (the mean over them).
                        last.Text += " " + escaped;
                        last.Spacing = (last.Spacing + spacing) / 2;
                    }
                    else
                    {
                        current.Spans.Add(new Span { Text = (last != null ? " " : string.Empty) + escaped, Size = word.FontSize, Family = family,
                            Color = word.Color, Bold = bold, Italic = italic, Spacing = spacing });
                    }
                    previous = word;
                }
                return lines;
            }

            private static List<LinkAnnotation> SafeLinks(Page page)
            {
                try
                {
                    List<LinkAnnotation> all = page.GetLinks();
                    List<LinkAnnotation> uris = new List<LinkAnnotation>();
                    foreach (LinkAnnotation l in all)
                    {
                        if (l.Target != null && !string.IsNullOrEmpty(l.Target.Url) && l.Rect != null && l.Rect.Length >= 4) uris.Add(l);
                    }
                    return uris;
                }
                catch (Exception)
                {
                    return new List<LinkAnnotation>();
                }
            }

            private static string LinkFor(List<LinkAnnotation> links, double[] view, TextWord word)
            {
                if (links.Count == 0) return null;
                double cx = word.X + word.Width / 2 + view[0];
                double cy = view[3] - (word.Y + word.Height / 2);
                foreach (LinkAnnotation link in links)
                {
                    double[] r = link.Rect;
                    if (cx >= Math.Min(r[0], r[2]) && cx <= Math.Max(r[0], r[2]) && cy >= Math.Min(r[1], r[3]) && cy <= Math.Max(r[1], r[3]))
                    {
                        return link.Target.Url;
                    }
                }
                return null;
            }

            private static string Family(string fontName)
            {
                if (fontName == null) return "Times";
                if (Regex.IsMatch(fontName, "courier|mono|consolas|typewriter|cmtt|fixed|lucidaconsole", RegexOptions.IgnoreCase)) return "Courier";
                if (Regex.IsMatch(fontName, "sans|arial|helvetica|verdana|tahoma|calibri|gothic|segoe|cmss", RegexOptions.IgnoreCase)) return "Helvetica";
                return "Times";
            }

            /// <summary>Writes the page as the background image: no text; in simple mode (with images extracted) no images either.</summary>
            private void WriteBackground(Page page, double zoom, string path, bool stripImages)
            {
                try
                {
                    OperatorList list = page.GetOperatorList(RenderingIntent.Display, true);
                    OperatorList filtered = new OperatorList(false);
                    int count = Math.Min(list.FnArray.Count, list.ArgsArray.Count);
                    int annotDepth = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int fn = list.FnArray[i];
                        if (fn == Ops.BeginAnnotation) annotDepth++;
                        else if (fn == Ops.EndAnnotation && annotDepth > 0) annotDepth--;
                        if (fn == Ops.ShowText && annotDepth == 0) continue;
                        if (stripImages && IsImageOp(fn)) continue;
                        filtered.AddOp(fn, list.ArgsArray[i]);
                    }
                    PageRenderOptions render = new PageRenderOptions();
                    render.Dpi = 72 * zoom;
                    CanvasRenderServices services = PageRenderer.CreateServices(page);
#if ENGINE_NO_GDI
                    DibBitmap dib = OperatorListRenderer.Render(filtered, page, render, services);
                    byte[] bgra = dib.ToBgraBytes();
                    File.WriteAllBytes(path, PngEncoder.EncodeBgra(bgra, dib.Width, dib.Height, dib.Width * 4));
#else
                    using (Bitmap bitmap = OperatorListRenderer.ToBitmap(OperatorListRenderer.Render(filtered, page, render, services)))
                    {
                        bitmap.Save(path, ImageFormat.Png);
                    }
#endif
                    Files.Add(path);
                }
                finally
                {
                    page.CleanupObjects();
                }
            }

            private static bool IsRecoverable(Exception ex)
            {
                return !(ex is OutOfMemoryException || ex is StackOverflowException || ex is System.Threading.ThreadAbortException);
            }

            private static bool IsImageOp(int fn)
            {
                switch (fn)
                {
                    case Ops.PaintImageXObject:
                    case Ops.PaintInlineImageXObject:
                    case Ops.PaintImageMaskXObject:
                    case Ops.PaintImageXObjectRepeat:
                    case Ops.PaintImageMaskXObjectRepeat:
                    case Ops.PaintInlineImageXObjectGroup:
                    case Ops.PaintImageMaskXObjectGroup:
                    case Ops.PaintSolidColorImageMask:
                        return true;
                }
                return false;
            }

            // ---- Simple mode ----

            private void SimplePage(StringBuilder sb, int pageNumber)
            {
                Page page = _file.Catalog.GetPage(pageNumber - 1);
                string n = pageNumber.ToString(_inv);
                sb.Append(_options.NoFrames ? "<a name=\"" + n + "\"></a>\n" : "<a name=" + n + "></a>");

                if (!_options.IgnoreImages)
                {
                    PageImageList images = PageImageList.Load(page);
                    int number = 0;
                    foreach (int index in images.DistinctIndexes())
                    {
#if ENGINE_NO_GDI
                        RawImageData bitmap = images.GetImageData(index);
                        if (bitmap == null) continue;
                        number++;
                        string name = _baseName + "-" + n + "_" + number.ToString(_inv) + "." + _imageExtension;
                        SaveImage(bitmap, Path.Combine(_directory, name));
                        sb.Append("<img src=\"").Append(Escape(name)).Append("\"><br>\n");
#else
                        using (Bitmap bitmap = images.GetImage(index))
                        {
                            if (bitmap == null) continue;
                            number++;
                            string name = _baseName + "-" + n + "_" + number.ToString(_inv) + "." + _imageExtension;
                            SaveImage(bitmap, Path.Combine(_directory, name));
                            sb.Append("<img src=\"").Append(Escape(name)).Append("\"><br>\n");
                        }
#endif
                    }
                }

                PageText text = PageText.Extract(page, null);
                foreach (string line in text.ReadingOrderText.Replace("\f", string.Empty).Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
                {
                    if (line.Trim().Length == 0) continue;
                    sb.Append(Escape(line)).Append("<br>\n");
                }
                sb.Append("<hr>\n");
                page.CleanupObjects();
            }

#if ENGINE_NO_GDI
            private void SaveImage(RawImageData image, string path)
            {
                byte[] data = _imageExtension == "png" ? image.ToPng() : image.ToJpeg(Math.Max(1, Math.Min(100, _options.JpegQuality)));
                File.WriteAllBytes(path, data);
                Files.Add(path);
            }
#else
            private void SaveImage(Bitmap bitmap, string path)
            {
                if (_imageExtension == "png")
                {
                    bitmap.Save(path, ImageFormat.Png);
                }
                else
                {
                    ImageCodecInfo codec = null;
                    foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                    {
                        if (c.FormatID == ImageFormat.Jpeg.Guid) codec = c;
                    }
                    using (EncoderParameters parameters = new EncoderParameters(1))
                    {
                        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,
                            (long)Math.Max(1, Math.Min(100, _options.JpegQuality)));
                        // A JPEG cannot hold an indexed gray bitmap in every GDI+ version: save a 24 bit copy.
                        using (Bitmap rgb = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format24bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(rgb)) g.DrawImage(bitmap, 0, 0, bitmap.Width, bitmap.Height);
                            rgb.Save(path, codec, parameters);
                        }
                    }
                }
                Files.Add(path);
            }
#endif

            private void Outline(StringBuilder sb)
            {
                sb.Append("<A name=\"outline\"></a><h1>Document Outline</h1>\n");
                OutlineLevel(sb, _options.Outline);
                sb.Append("<hr>\n");
            }

            private void OutlineLevel(StringBuilder sb, List<HtmlOutlineEntry> items)
            {
                sb.Append("<ul>");
                foreach (HtmlOutlineEntry item in items)
                {
                    int page = Math.Max(1, Math.Min(_file.Catalog.NumPages, item.Page));
                    string n = page.ToString(_inv);
                    string href = Complex ? _baseName + "-" + n + ".html" : (_options.NoFrames ? "#" + n : _baseName + "s.html#" + n);
                    sb.Append("<li><a href=\"").Append(Escape(href)).Append("\">").Append(Escape(item.Title ?? string.Empty)).Append("</a>\n");
                    if (item.Items.Count > 0) OutlineLevel(sb, item.Items);
                }
                sb.Append("</ul>");
            }

            // ---- Output ----

            private void WriteText(string path, string text)
            {
                File.WriteAllBytes(path, _encoding.GetBytes(text));
                Files.Add(path);
            }

            /// <summary>HTML escapes; a character the file's encoding cannot hold becomes a numeric entity.</summary>
            private string Escape(string value)
            {
                if (string.IsNullOrEmpty(value)) return string.Empty;
                StringBuilder sb = new StringBuilder(value.Length + 8);
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    switch (c)
                    {
                        case '&': sb.Append("&amp;"); continue;
                        case '<': sb.Append("&lt;"); continue;
                        case '>': sb.Append("&gt;"); continue;
                        case '"': sb.Append("&quot;"); continue;
                    }
                    if (c < 128 && c >= 32) { sb.Append(c); continue; }
                    if (c < 32) { if (c == '\t') sb.Append(' '); continue; }
                    if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                    {
                        string pair = value.Substring(i, 2);
                        if (CanEncode(pair)) sb.Append(pair);
                        else sb.Append("&#").Append(char.ConvertToUtf32(c, value[i + 1]).ToString(_inv)).Append(';');
                        i++;
                        continue;
                    }
                    string escape;
                    if (!_escapes.TryGetValue(c, out escape))
                    {
                        escape = CanEncode(c.ToString()) ? c.ToString() : "&#" + ((int)c).ToString(_inv) + ";";
                        _escapes[c] = escape;
                    }
                    sb.Append(escape);
                }
                return sb.ToString();
            }

            private bool CanEncode(string s)
            {
                try
                {
                    _encoding.GetBytes(s);
                    return true;
                }
                catch (EncoderFallbackException)
                {
                    return false;
                }
            }
        }
    }
}
