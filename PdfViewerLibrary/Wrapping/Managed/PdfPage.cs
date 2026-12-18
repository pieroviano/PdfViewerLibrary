using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Engine.Text;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// A page of the managed engine: size, rotation, paper name, text, words, rendering and thumbnails.
    /// Extracting embedded images (<see cref="GetImage" />) is not supported.
    /// </summary>
    public class PdfPage : IPdfPage
    {

        // 1 point = 1/72 inch = 254/72 tenths of a millimetre.
        private const double TenthsOfMillimetrePerPoint = 254.0 / 72.0;

        private volatile ManagedDocument _document;
        private readonly int _pageNumber;
        private readonly Dictionary<Size, Bitmap> _thumbnails = new Dictionary<Size, Bitmap>();
        private bool _disposed;
        // Incremented when the cached thumbnails are dropped: a render that started before must not store its result.
        private int _thumbnailVersion;
        private readonly HashSet<Size> _pendingThumbnails = new HashSet<Size>();
        private PdfViewerLibrary.Engine.Document.Page _page;

        internal PdfPage(ManagedDocument document, int pageNumber)
        {
            _document = document;
            _pageNumber = pageNumber;
        }

        /// <summary>Raised, from a worker thread, when a thumbnail requested by <see cref="LoadThumbnail" /> is ready.</summary>
        public event EventHandler<RenderNotifyFinishedArgs> RenderThumbnailFinished;

        // A page that cannot be read (broken page tree) reports the engine's default letter size and no rotation.
        private const double FallbackWidthPoints = 612;
        private const double FallbackHeightPoints = 792;

        internal double WidthPoints => Guard(page => page.View[2] - page.View[0], FallbackWidthPoints);

        internal double HeightPoints => Guard(page => page.View[3] - page.View[1], FallbackHeightPoints);

        /// <summary>Width in tenths of a millimetre; the page rotation is not applied.</summary>
        public double Width => WidthPoints * TenthsOfMillimetrePerPoint;

        /// <summary>Height in tenths of a millimetre; the page rotation is not applied.</summary>
        public double Height => HeightPoints * TenthsOfMillimetrePerPoint;

        public int Rotation => Guard(page => page.Rotate, 0);

        public string IsoaName => PaperSizes.GetName(WidthPoints, HeightPoints);

        /// <summary>The page text in physical layout: each line ended by CR LF, the page by a form feed.</summary>
        public string Text => ToCrLf(Extract().Text);

        /// <summary>A writer over a memory stream that already holds <see cref="Text" /> (UTF-8), positioned at its end.</summary>
        public StreamWriter TextStream
        {
            get
            {
                var writer = new StreamWriter(new MemoryStream(), new UTF8Encoding(false));
                writer.Write(Text);
                writer.Flush();
                return writer;
            }
        }

        public IEnumerable<IPdfTextWord> WordList =>
            Extract().Words.Select(word => (IPdfTextWord) new ManagedTextWord(word)).ToList();

        public int ImagesCount => _document.Pages.CountImages(_pageNumber);

        public string ExtractText(Rectangle rect)
        {
            return ManagedPages.TextInRectangle(Extract(), rect);
        }

        public Bitmap GetBitmap(double dpi)
        {
            return GetBitmap(dpi, true);
        }

        public Bitmap GetBitmap(double dpi, bool antialias)
        {
            return _document.Pages.Render(_pageNumber, dpi, antialias);
        }

        public Bitmap GetBitmap(int width, int height)
        {
            return GetBitmap(width, height, true);
        }

        public Bitmap GetBitmap(int width, int height, bool antialias)
        {
            return ManagedPages.Fit(_document.Pages.Render(_pageNumber, DpiForWidth(width), antialias), width, height);
        }

        /// <summary>
        /// The image drawn at the index (drawing order, repeats and form XObjects included, as <c>ImagesCount</c> counts them) at
        /// its own resolution: 8 bit gray for a 1 bit gray image or a stencil mask, otherwise 24 bit RGB. Null past the end.
        /// </summary>
        public Image GetImage(int index)
        {
            return _document.Pages.GetImage(_pageNumber, index);
        }

        public bool HasText(int x, int y)
        {
            var point = new Point(x, y);
            return Extract().Words.Any(word => !string.IsNullOrEmpty(word.Text)
                && new Rectangle(word.BoundsX, word.BoundsY, word.BoundsWidth, word.BoundsHeight).Contains(point));
        }

        /// <summary>
        /// Returns the thumbnail when it was already rendered, otherwise a blank bitmap of the requested size; the
        /// page is then rendered on a worker thread and <see cref="RenderThumbnailFinished" /> is raised.
        /// </summary>
        public Bitmap LoadThumbnail(int width, int height)
        {
            var size = new Size(Math.Max(1, width), Math.Max(1, height));
            lock (_thumbnails)
            {
                Bitmap ready;
                if (_thumbnails.TryGetValue(size, out ready))
                {
                    // As in the native engine, the page owns the cached bitmap: callers must not dispose it.
                    return ready;
                }

                if (_pendingThumbnails.Add(size))
                {
                    ThreadPool.QueueUserWorkItem(state => RenderThumbnail(size));
                }
            }

            var blank = new Bitmap(size.Width, size.Height);
            using (var graphics = Graphics.FromImage(blank))
            {
                graphics.Clear(Color.White);
            }

            return blank;
        }

        /// <summary>
        /// Forgets the cached thumbnails (without disposing them: a caller may still draw the bitmap it got), so the next
        /// <see cref="LoadThumbnail" /> renders them again.
        /// </summary>
        internal void InvalidateThumbnails()
        {
            lock (_thumbnails)
            {
                _thumbnailVersion++;
                _thumbnails.Clear();
            }
        }

        /// <summary>Moves the page to the reloaded document of the same file: the thumbnails and the parsed page are dropped.</summary>
        internal void Rebind(ManagedDocument document)
        {
            lock (_thumbnails)
            {
                _thumbnailVersion++;
                _thumbnails.Clear();
                _document = document;
                _page = null;
            }
        }

        /// <summary>Releases the cached thumbnails.</summary>
        public void Dispose()
        {
            lock (_thumbnails)
            {
                _disposed = true;
                foreach (var bitmap in _thumbnails.Values)
                {
                    bitmap.Dispose();
                }

                _thumbnails.Clear();
            }
        }

        private void RenderThumbnail(Size size)
        {
            var success = false;
            try
            {
                int version;
                lock (_thumbnails)
                {
                    version = _thumbnailVersion;
                }

                if (!_document.Pages.Closed)
                {
                    var bitmap = ManagedPages.Fit(_document.Pages.Render(_pageNumber, DpiForWidth(size.Width), true), size.Width, size.Height);
                    lock (_thumbnails)
                    {
                        if (_disposed || version != _thumbnailVersion)
                        {
                            // Disposed, or a form change made the page stale while it rendered: the next request renders again.
                            bitmap.Dispose();
                        }
                        else
                        {
                            Bitmap old;
                            if (_thumbnails.TryGetValue(size, out old))
                            {
                                old.Dispose();
                            }

                            _thumbnails[size] = bitmap;
                            success = true;
                        }
                    }
                }
            }
            catch (Exception)
            {
                // The notification below reports the failure.
            }
            finally
            {
                lock (_thumbnails)
                {
                    _pendingThumbnails.Remove(size);
                }
            }

            if (!_document.Pages.Closed)
            {
                RenderThumbnailFinished?.Invoke(this, new RenderNotifyFinishedArgs(_pageNumber, success));
            }
        }

        // The size of the displayed page (rotation applied) decides the resolution that gives the requested width.
        private double DpiForWidth(int width)
        {
            var rotated = Rotation % 180 != 0;
            var points = rotated ? HeightPoints : WidthPoints;
            return points <= 0 ? 72 : Math.Max(width, 1) * 72.0 / points;
        }

        private PageText Extract()
        {
            return _document.Pages.GetText(_pageNumber);
        }

        private static string ToCrLf(string text)
        {
            return text == null ? string.Empty : text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        private T Guard<T>(Func<PdfViewerLibrary.Engine.Document.Page, T> read, T fallback)
        {
            try
            {
                return read(Page);
            }
            catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
            {
                return fallback;
            }
        }

        private PdfViewerLibrary.Engine.Document.Page Page =>
            _page ?? (_page = _document.Pages.GetPage(_pageNumber));
    }

    /// <summary>A word of a managed page.</summary>
    internal sealed class ManagedTextWord : IPdfTextWord
    {
        private readonly TextWord _word;

        public ManagedTextWord(TextWord word)
        {
            _word = word;
        }

        public string Word => _word.Text;

        public Color ForeColor => Color.FromArgb(255, (_word.Color >> 16) & 0xFF, (_word.Color >> 8) & 0xFF, _word.Color & 0xFF);

        public Rectangle Bounds => new Rectangle(_word.BoundsX, _word.BoundsY, _word.BoundsWidth, _word.BoundsHeight);

        public double FontSize => _word.FontSize;

        public string FontName => _word.FontName;

        public int Length => _word.Length;
    }

    /// <summary>A hit of a text search.</summary>
    internal sealed class ManagedSearchResult : IPdfSearchResult
    {
        public ManagedSearchResult(TextSearchHit hit)
        {
            Page = hit.Page;
            Position = new Rectangle(hit.X, hit.Y, hit.Width, hit.Height);
        }

        public long Page { get; }

        public Rectangle Position { get; }
    }
}
