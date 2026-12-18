using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Text;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// Rendering and text extraction of one loaded document. The engine keeps per-document caches that are not
    /// thread safe, so every call that reads pages (page thread, thumbnail thread, export thread, UI) takes
    /// <see cref="SyncRoot" />.
    /// </summary>
    internal sealed class ManagedPages
    {
        private readonly ManagedDocument _document;
        private readonly Dictionary<int, PageText> _texts = new Dictionary<int, PageText>();

        public ManagedPages(ManagedDocument document)
        {
            _document = document;
        }

        /// <summary>Serialises every use of the engine document.</summary>
        public object SyncRoot { get; } = new object();

        /// <summary>Set when the owning wrapper is disposed or reloaded: background work stops touching the document.</summary>
        public volatile bool Closed;

        /// <summary>The engine page (1-based number); page tree access is serialised with rendering.</summary>
        public PdfViewerLibrary.Engine.Document.Page GetPage(int pageNumber)
        {
            lock (SyncRoot)
            {
                return _document.Catalog.GetPage(pageNumber - 1);
            }
        }

        public PageText GetText(int pageNumber)
        {
            lock (SyncRoot)
            {
                PageText text;
                if (!_texts.TryGetValue(pageNumber, out text))
                {
                    text = PageText.Extract(_document.File, pageNumber - 1);
                    _texts[pageNumber] = text;
                }

                return text;
            }
        }

        public TextSearcher CreateSearcher()
        {
            lock (SyncRoot)
            {
                var layouts = new List<TextPageLayout>();
                for (var page = 1; page <= _document.PageCount; page++)
                {
                    layouts.Add(GetText(page).Layout);
                }

                return new TextSearcher(layouts);
            }
        }

        public Bitmap Render(int pageNumber, double dpi, bool antialias)
        {
            lock (SyncRoot)
            {
                if (Closed)
                {
                    throw new ObjectDisposedException("The document was closed.");
                }

                var options = new PageRenderOptions { Dpi = dpi, AntiAlias = antialias };
                return PageRenderer.RenderToBitmap(_document.File, pageNumber - 1, options);
            }
        }

        public int CountImages(int pageNumber)
        {
            lock (SyncRoot)
            {
                var page = _document.Catalog.GetPage(pageNumber - 1);
                var count = 0;
                try
                {
                    var list = page.GetOperatorList();
                    foreach (var op in list.FnArray)
                    {
                        if (op == PdfViewerLibrary.Engine.Evaluator.Ops.PaintImageXObject || op == PdfViewerLibrary.Engine.Evaluator.Ops.PaintInlineImageXObject
                            || op == PdfViewerLibrary.Engine.Evaluator.Ops.PaintImageMaskXObject || op == PdfViewerLibrary.Engine.Evaluator.Ops.PaintImageXObjectRepeat
                            || op == PdfViewerLibrary.Engine.Evaluator.Ops.PaintImageMaskXObjectRepeat)
                        {
                            count++;
                        }
                    }
                }
                finally
                {
                    page.CleanupObjects();
                }

                return count;
            }
        }

        /// <summary>The text of the words that touch the rectangle (page points, from the top left), line by line.</summary>
        public static string TextInRectangle(PageText text, Rectangle rect)
        {
            var builder = new StringBuilder();
            TextWord previous = null;
            foreach (var word in text.Words)
            {
                if (string.IsNullOrEmpty(word.Text) || !rect.IntersectsWith(new Rectangle(word.BoundsX, word.BoundsY, Math.Max(1, word.BoundsWidth), Math.Max(1, word.BoundsHeight))))
                {
                    continue;
                }

                if (previous != null)
                {
                    builder.Append(Math.Abs(word.Y - previous.Y) > Math.Max(1, previous.Height / 2) ? "\r\n" : " ");
                }

                builder.Append(word.Text);
                previous = word;
            }

            return builder.ToString();
        }

        /// <summary>Scales a rendered page to the requested size.</summary>
        public static Bitmap Fit(Bitmap source, int width, int height)
        {
            if (source.Width == width && source.Height == height)
            {
                return source;
            }

            using (source)
            {
                var result = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppArgb);
                using (var graphics = Graphics.FromImage(result))
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.DrawImage(source, new Rectangle(0, 0, result.Width, result.Height));
                }

                return result;
            }
        }
    }
}
