using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Text;
using PdfViewerLibrary.Engine.Core;
using DocumentInfo = PdfViewerLibrary.Engine.Document.DocumentInfo;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// <see cref="IPdfWrapper" /> backed by the managed PDF engine: loading, metadata, page sizes, outline, links,
    /// named destinations, rendering, text, search and the exports (text, JPEG, PostScript, HTML). The view
    /// bookkeeping (current page, zoom, client bounds) works as in the native wrapper. Differences from the native
    /// wrapper are listed in DIFFERENCES.md.
    /// </summary>
    public class PdfWrapper : IPdfWrapper, IPdfPortableRendering, IPdfFormDocument
    {
        private const double DefaultZoom = 72;
        // Measured on the native engine: each step scales the zoom by 4/3 or 3/4, without limits.
        private const double ZoomFactor = 4.0 / 3.0;

        private ManagedDocument _document;
        private DocumentInfo _info;
        private int _currentPage;
        private double _zoom = DefaultZoom;
        private string _userPassword;
        private string _ownerPassword;
        private bool _disposed;

        private readonly object _stateLock = new object();
        private Bitmap _rendered;
        private int _renderedPage;
        private double _renderedZoom;
        private int _busy;
        private int _jpgBusy;
        private volatile bool _cancelJpg;
        private TextSearcher _searcher;
        private string _searchText;
        private bool _searchWholeWord;
        // Hits of the navigable search (FindFirst/FindNext/FindPrevious): null before any, empty when exhausted.
        private List<TextSearchHit> _hits;
        private int _hitIndex;
        private List<IPdfSearchResult> _results = new List<IPdfSearchResult>();
        private int _renderQueued;
        private int _renderQueuedForce;
        private Dictionary<int, IPdfPage> _pages = new Dictionary<int, IPdfPage>();
        private readonly ManagedForm _form;
        // Incremented when form changes make the rendered page stale; a render that started before it must not be reused.
        private int _renderEpoch;

        /// <summary>Initializes a new instance of the <see cref="PdfWrapper" /> class.</summary>
        public PdfWrapper()
        {
            _form = new ManagedForm(this);
        }

        /// <summary>
        /// The interactive form of the loaded document; never null (see <see cref="IPdfFormDocument" />). The object is the
        /// same for the life of the wrapper.
        /// </summary>
        public IPdfForm Form => _form;

        /// <summary>The page the cached rendering (<see cref="DrawPageHdc" />) shows and that is still current; 0 when it must be rendered again. For tests.</summary>
        internal int RenderedPageNumber
        {
            get
            {
                lock (_stateLock)
                {
                    return _rendered == null ? 0 : _renderedPage;
                }
            }
        }

        public event EventHandler ExportJpgFinished;

        public event EventHandler<ExportJpgProgressArgs> ExportJpgProgress;

        public event EventHandler<RenderNotifyFinishedArgs> RenderNotifyFinished;

        public event EventHandler RenderFinished;

        public event EventHandler PdfLoadBegin;

        public event EventHandler PdfLoadCompeted;

        public string OwnerPassword
        {
            set => _ownerPassword = value;
        }

        public string UserPassword
        {
            set => _userPassword = value;
        }

        public List<IPdfSearchResult> SearchResults
        {
            get
            {
                lock (_stateLock)
                {
                    return new List<IPdfSearchResult>(_results);
                }
            }
        }

        public List<IOutlineItem> Outline => _document == null ? new List<IOutlineItem>() : _document.GetOutline();

        public Rectangle ClientBounds { get; set; }

        public int CurrentPage
        {
            get => _currentPage;
            set => _currentPage = Clamp(value);
        }

        public int PageCount => _document?.PageCount ?? 0;

        public int CurrentY { get; set; }

        public int CurrentX { get; set; }

        /// <summary>Height of the current page in pixels at the current zoom; the rotation is not applied.</summary>
        public int PageHeight => PageSize(page => page.HeightPoints);

        /// <summary>Width of the current page in pixels at the current zoom; the rotation is not applied.</summary>
        public int PageWidth => PageSize(page => page.WidthPoints);

        public double Zoom
        {
            get => _zoom;
            set => _zoom = value;
        }

        /// <summary>The same setting as <see cref="Zoom" />: the engine treats the zoom as dots per inch.</summary>
        public double RenderDpi
        {
            get => _zoom;
            set => _zoom = value;
        }

        public DateTime LastModifiedDate => PdfDates.Parse(Info?.ModDate);

        public DateTime CreationDate => PdfDates.Parse(Info?.CreationDate);

        public string Producer => Info?.Producer ?? "";

        public string Creator => Info?.Creator ?? "";

        public string Keywords => Info?.Keywords ?? "";

        public string Subject => Info?.Subject ?? "";

        public string Title => Info?.Title ?? "";

        public string Author => Info?.Author ?? "";

        public bool SearchCaseSensitive { get; set; }

        public Rectangle SliceBox { get; set; }

        public bool IsBusy => Thread.VolatileRead(ref _busy) != 0;

        public bool IsJpgBusy => Thread.VolatileRead(ref _jpgBusy) != 0;

        /// <summary>The pages by 1-based number; the same page objects are returned every time, so thumbnail events reach the subscribers.</summary>
        public Dictionary<int, IPdfPage> Pages
        {
            get
            {
                lock (_stateLock)
                {
                    if (_pages.Count != PageCount)
                    {
                        _pages = new Dictionary<int, IPdfPage>();
                        for (var number = 1; number <= PageCount; number++)
                        {
                            _pages.Add(number, new PdfPage(_document, number));
                        }
                    }

                    return new Dictionary<int, IPdfPage>(_pages);
                }
            }
        }

        public bool LoadPdf(string fileName)
        {
            return Load(File.ReadAllBytes(fileName));
        }

        public bool LoadPdf(System.IO.Stream stream)
        {
            using (stream)
            {
                var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                return Load(buffer.ToArray());
            }
        }

        public ILinkDest FindDestination(string destName)
        {
            return _document == null ? new LinkDest() : _document.FindDestination(destName);
        }

        public List<IPageLink> GetLinks(int iPage)
        {
            return _document == null ? new List<IPageLink>() : _document.GetLinks(iPage);
        }

        public void NextPage()
        {
            CurrentPage = _currentPage + 1;
        }

        public void PreviousPage()
        {
            CurrentPage = _currentPage - 1;
        }

        public void ZoomIn()
        {
            _zoom *= ZoomFactor;
        }

        public void ZoomOut()
        {
            _zoom /= ZoomFactor;
        }

        public void Dispose()
        {
            _disposed = true;
            Close();
        }

        // Stops the background work on the current document and forgets everything derived from it.
        private void Close()
        {
            _cancelJpg = true;
            var document = _document;
            if (document != null)
            {
                document.Pages.Closed = true;
                // Wait for a render or export that is inside the engine.
                lock (document.Pages.SyncRoot)
                {
                }
            }

            lock (_stateLock)
            {
                _document = null;
                _info = null;
                _searcher = null;
                _hits = null;
                _results = new List<IPdfSearchResult>();
                foreach (var page in _pages.Values)
                {
                    page.Dispose();
                }

                _pages = new Dictionary<int, IPdfPage>();
                if (_rendered != null)
                {
                    _rendered.Dispose();
                    _rendered = null;
                }
            }

            _form.Rebind(null, false);
        }

        /// <summary>
        /// Replaces the loaded document with the saved bytes of the same document (form save): the current page, zoom and
        /// page objects stay, the rendered page and the thumbnails are dropped, the form is rebound.
        /// </summary>
        internal void ReloadSaved(byte[] data)
        {
            var fresh = Open(data);
            ManagedDocument old;
            lock (_stateLock)
            {
                old = _document;
            }

            if (old == null)
            {
                return;
            }

            old.Pages.Closed = true;
            // Wait for a render or export that is inside the engine.
            lock (old.Pages.SyncRoot)
            {
            }

            lock (_stateLock)
            {
                if (_document != old)
                {
                    // Closed or loaded again meanwhile: the reload of the old file must not replace it.
                    return;
                }

                _document = fresh;
                _searcher = null;
                _hits = null;
                _info = null;
                _currentPage = Clamp(_currentPage);
                _renderEpoch++;
                _renderedPage = 0;
                foreach (var page in _pages.Values.OfType<PdfPage>())
                {
                    page.Rebind(fresh);
                }
            }

            _form.Rebind(fresh, true);
        }

        /// <summary>
        /// Drops what was rendered of the pages (1-based numbers) after their form fields changed: the next
        /// <see cref="RenderPage(IntPtr)" /> renders them again, and the thumbnails are rendered again when asked for.
        /// </summary>
        internal void InvalidatePages(IEnumerable<int> pageNumbers)
        {
            var numbers = new HashSet<int>(pageNumbers);
            if (numbers.Count == 0)
            {
                return;
            }

            lock (_stateLock)
            {
                _renderEpoch++;
                if (numbers.Contains(_renderedPage))
                {
                    _renderedPage = 0;
                }

                foreach (var number in numbers)
                {
                    IPdfPage page;
                    if (_pages.TryGetValue(number, out page))
                    {
                        (page as PdfPage)?.InvalidateThumbnails();
                    }
                }
            }
        }

        public void CancelJpgExport()
        {
            _cancelJpg = true;
        }

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
        }

        /// <summary>
        /// Draws the page rendered by the last <see cref="RenderPage(IntPtr)" /> into the device context: the part that
        /// starts at (<see cref="CurrentX" />, <see cref="CurrentY" />) of the page goes to the top left of
        /// <see cref="ClientBounds" />. The clipping of the device context limits what is painted.
        /// </summary>
        public bool DrawPageHdc(IntPtr hdc)
        {
            RequireWindowHandles();
            lock (_stateLock)
            {
                if (_rendered == null)
                {
                    return false;
                }

                if (hdc == IntPtr.Zero)
                {
                    return true;
                }

                using (var graphics = Graphics.FromHdc(hdc))
                {
                    return DrawPage(graphics);
                }
            }
        }

        /// <summary>
        /// Draws the page rendered by the last render on the graphics, exactly as <see cref="DrawPageHdc" /> does on its
        /// device context. Returns <c>false</c> if nothing has been rendered.
        /// </summary>
        public bool DrawPage(Graphics graphics)
        {
            if (graphics == null)
            {
                throw new ArgumentNullException(nameof(graphics));
            }

            lock (_stateLock)
            {
                if (_rendered == null)
                {
                    return false;
                }

                var sourceX = Math.Max(0, CurrentX);
                var sourceY = Math.Max(0, CurrentY);
                var width = _rendered.Width - sourceX;
                var height = _rendered.Height - sourceY;
                if (width <= 0 || height <= 0)
                {
                    return true;
                }

                var destination = new Rectangle(ClientBounds.X, ClientBounds.Y, width, height);
                var source = new Rectangle(sourceX, sourceY, width, height);
#if GTK
                // Paint only the visible slice of the page: the GTK graphics has no device clip that discards the rest.
                var visible = Rectangle.Intersect(destination, Rectangle.Truncate(graphics.VisibleClipBounds));
                if (visible.IsEmpty)
                {
                    return true;
                }

                source = new Rectangle(source.X + visible.X - destination.X, source.Y + visible.Y - destination.Y, visible.Width, visible.Height);
                destination = visible;
#endif
                graphics.DrawImage(_rendered, destination, source, GraphicsUnit.Pixel);
                return true;
            }
        }

        /// <summary>
        /// Writes the pages as HTML: the file name, the <c>name_ind.html</c> index, a file per page and the images, as the native
        /// engine lays them out (see Export/EXPORTS.md of the engine). Returns 0, or -1 without a document or with an unknown
        /// encoding.
        /// </summary>
        public int ExportHtml(string fileName, int firstPage, int lastPage, IExportHtmlParams @params)
        {
            if (@params == null)
            {
                throw new ArgumentNullException(nameof(@params));
            }

            var document = _document;
            if (document == null || string.IsNullOrEmpty(fileName))
            {
                return -1;
            }

            var options = new PdfViewerLibrary.Engine.Export.HtmlExportOptions
            {
                ImageExtension = @params.ImageExtension,
                EncodeName = @params.EncodeName,
                OutputHiddenText = @params.OutputHiddenText,
                IgnoreImages = @params.IgnoreImages,
                HtmlLinks = @params.HtmlLinks,
                ComplexMode = @params.ComplexMode,
                NoFrames = @params.NoFrames,
                Zoom = @params.Zoom,
                JpegQuality = @params.JpegQuality,
            };
            try
            {
                lock (document.Pages.SyncRoot)
                {
                    options.Outline = ToHtmlOutline(Outline);
                    PdfViewerLibrary.Engine.Export.HtmlExporter.Export(document.File, fileName, firstPage, lastPage, options);
                }

                return 0;
            }
            catch (ArgumentException)
            {
                return -1;
            }
            catch (IOException)
            {
                return -1;
            }
            catch (UnauthorizedAccessException)
            {
                return -1;
            }
            catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
            {
                return -1;
            }
        }

        private static List<PdfViewerLibrary.Engine.Export.HtmlOutlineEntry> ToHtmlOutline(IList<IOutlineItem> items)
        {
            var result = new List<PdfViewerLibrary.Engine.Export.HtmlOutlineEntry>();
            foreach (var item in items)
            {
                var entry = new PdfViewerLibrary.Engine.Export.HtmlOutlineEntry { Title = item.Title };
                try
                {
                    entry.Page = item.Destination?.Page ?? 0;
                }
                catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
                {
                    entry.Page = 0;
                }

                if (item.Children != null)
                {
                    entry.Items.AddRange(ToHtmlOutline(item.Children));
                }

                result.Add(entry);
            }

            return result;
        }

        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality, int waitProc)
        {
            return ExportJpg(fileName, fromPage, toPage, renderDpi, quality);
        }

        /// <summary>
        /// Starts exporting the pages as JPEG files on a worker thread: the first page goes to <paramref name="fileName" />,
        /// each following page to <c>name-N.ext</c>. <see cref="ExportJpgProgress" /> is raised before each page (a handler
        /// that leaves its <c>ReturnValue</c> false stops the export) and <see cref="ExportJpgFinished" /> at the end.
        /// </summary>
        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality)
        {
            var document = _document;
            if (document == null || string.IsNullOrEmpty(fileName))
            {
                return -1;
            }

            var first = Math.Max(1, fromPage);
            var last = Math.Min(document.PageCount, toPage);
            if (Interlocked.CompareExchange(ref _jpgBusy, 1, 0) != 0)
            {
                return -1;
            }

            _cancelJpg = false;
            // As the native engine does, an empty range is not an error: nothing is written and the export finishes.
            ThreadPool.QueueUserWorkItem(state => RunJpgExport(document, fileName, first, last, renderDpi, quality));
            return 0;
        }

        public int ExportJpg(string fileName, int quality)
        {
            return ExportJpg(fileName, 1, PageCount, RenderDpi, quality);
        }

        /// <summary>Writes the text of the pages: the physical layout, or else the reading order.</summary>
        public int ExportText(string fileName, int firstPage, int lastPage, bool physLayout, bool rawOrder)
        {
            var document = _document;
            if (document == null)
            {
                return -1;
            }

            var first = Math.Max(1, firstPage);
            var last = Math.Min(document.PageCount, lastPage);
            if (first > last)
            {
                return -1;
            }

            try
            {
                var builder = new StringBuilder();
                for (var page = first; page <= last; page++)
                {
                    // The raw order of the native engine keeps the lines of the physical layout.
                    builder.Append(document.Pages.GetText(page).ExportText(physLayout || rawOrder));
                }

                File.WriteAllText(fileName, builder.ToString(), new UTF8Encoding(false));
                return 0;
            }
            catch (IOException)
            {
                return 2;
            }
            catch (UnauthorizedAccessException)
            {
                return 2;
            }
        }

        /// <summary>
        /// Starts a navigable search. As the native engine does, the direction is ignored: the first hit from the first
        /// page, or from the current page, is the only entry of <see cref="SearchResults" />; the current page does not change.
        /// </summary>
        public int FindFirst(string sText, PdfSearchOrder searchOrder, bool backward, bool bWholeWord)
        {
            var searcher = Searcher();
            if (searcher == null)
            {
                return 0;
            }

            searcher.CaseSensitive = SearchCaseSensitive;
            _searchText = sText;
            _searchWholeWord = bWholeWord;
            var start = ToStart(searchOrder);
            var count = searcher.FindText(sText, start == TextSearchStart.FromBegin ? 1 : Math.Max(1, _currentPage), start,
                SearchCaseSensitive, false, true, true, bWholeWord, false);
            lock (_stateLock)
            {
                _hits = count > 0 ? searcher.Results.ToList() : new List<TextSearchHit>();
                _hitIndex = 0;
                SetCurrentHit();
                return _hits.Count > 0 ? 1 : 0;
            }
        }

        public int FindNext(string sText)
        {
            return Step(sText, 1);
        }

        public int FindPrevious(string sText)
        {
            return Step(sText, -1);
        }

        // Moves to the neighbour hit; there is no wrapping: at the end the results are emptied and the search is over.
        private int Step(string sText, int direction)
        {
            if (Searcher() == null)
            {
                return 0;
            }

            bool restart;
            bool wholeWord;
            lock (_stateLock)
            {
                wholeWord = _searchWholeWord;
                restart = !string.Equals(sText, _searchText, StringComparison.Ordinal) || _hits == null;
                if (!restart)
                {
                    return StepLocked(direction);
                }
            }

            return FindFirst(sText, PdfSearchOrder.PdfSearchFromCurrent, false, wholeWord);
        }

        private int StepLocked(int direction)
        {
            var index = _hitIndex + direction;
            if (_hits.Count == 0 || index < 0 || index >= _hits.Count)
            {
                _hits = new List<TextSearchHit>();
                SetCurrentHit();
                return 0;
            }

            _hitIndex = index;
            SetCurrentHit();
            return 1;
        }

        // Publishes the current hit of the navigable search as the only search result.
        private void SetCurrentHit()
        {
            _results = _hits.Count == 0
                ? new List<IPdfSearchResult>()
                : new List<IPdfSearchResult> { new ManagedSearchResult(_hits[_hitIndex]) };
        }

        public int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc)
        {
            return FindText(sText, iPage, searchOrder, bCaseSensitive, bBackward, bMarkAll, bWholeDoc, false, false);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord)
        {
            return FindText(sText, iPage, searchOrder, bCaseSensitive, bBackward, bMarkAll, bWholeDoc, bWholeWord, false);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord, bool stopOnFirstPageResults)
        {
            var searcher = Searcher();
            if (searcher == null)
            {
                return 0;
            }

            _searchText = sText;
            var found = searcher.FindText(sText, iPage, ToStart(searchOrder), bCaseSensitive, bBackward, bMarkAll, bWholeDoc,
                bWholeWord, stopOnFirstPageResults);
            lock (_stateLock)
            {
                // A backward search lists its hits from the last one, as the native engine does.
                var hits = searcher.Results.ToList();
                if (bBackward)
                {
                    hits.Reverse();
                }

                _results = hits.Select(hit => (IPdfSearchResult) new ManagedSearchResult(hit)).ToList();
                _hits = null;
            }

            return found;
        }

        /// <summary>Sets the zoom so that the displayed page is as high as the client area of the window.</summary>
        public void FitToHeight(IntPtr handler)
        {
            Fit(handler, false);
        }

        /// <summary>Sets the zoom so that the displayed page is as wide as the client area of the window.</summary>
        public void FitToWidth(IntPtr handler)
        {
            Fit(handler, true);
        }

        /// <summary>Sets the zoom so that the displayed page is as high as <paramref name="clientSize" />.</summary>
        public void FitToHeight(Size clientSize)
        {
            Fit(clientSize, false);
        }

        /// <summary>Sets the zoom so that the displayed page is as wide as <paramref name="clientSize" />.</summary>
        public void FitToWidth(Size clientSize)
        {
            Fit(clientSize, true);
        }

        /// <summary>
        /// Renders the current page, on a worker thread if <paramref name="enableThread" />. Same as
        /// <c>RenderPage(IntPtr, bool, bool)</c>, which ignores its window handle.
        /// </summary>
        public bool RenderPage(bool force, bool enableThread)
        {
            return enableThread ? RenderPageThread(IntPtr.Zero, force) : RenderCurrentPage(force);
        }

        /// <summary>
        /// Runs the link action behind a handle from <see cref="GetLinkHandle" />: a GoTo moves to its page. Unknown handles,
        /// including <see cref="IntPtr.Zero" />, and the other kinds do nothing. Always returns 0, like the native engine.
        /// </summary>
        public int PerfomLinkAction(IntPtr linkPtr)
        {
            ManagedLinkTarget target;
            lock (_linkHandles)
            {
                if (!_linkHandles.TryGetValue(linkPtr, out target))
                {
                    return 0;
                }
            }

            if (target.Kind == LinkActionKind.ActionGoTo && _document != null)
            {
                var page = target.Destination.Page;
                if (page >= 1 && page <= PageCount)
                {
                    CurrentPage = page;
                }
            }

            return 0;
        }

        private readonly Dictionary<IntPtr, ManagedLinkTarget> _linkHandles = new Dictionary<IntPtr, ManagedLinkTarget>();

        /// <summary>The handle that <see cref="PerfomLinkAction" /> accepts for the action of a link of this wrapper.</summary>
        internal IntPtr GetLinkHandle(ManagedLinkTarget target)
        {
            lock (_linkHandles)
            {
                foreach (var pair in _linkHandles)
                {
                    if (ReferenceEquals(pair.Value, target))
                    {
                        return pair.Key;
                    }
                }

                var handle = new IntPtr(_linkHandles.Count + 1);
                _linkHandles[handle] = target;
                return handle;
            }
        }

        /// <summary>Converts a position in the device space of the displayed page (pixels at the zoom) to PDF user space.</summary>
        public PointF PointDevToUser(PointF point)
        {
            double width, height, originX, originY;
            int rotation;
            if (!PageGeometry(out width, out height, out originX, out originY, out rotation))
            {
                return point;
            }

            var scale = _zoom / 72.0;
            double dx = point.X / scale, dy = point.Y / scale, px, py;
            switch (rotation)
            {
                case 90:
                    px = dy;
                    py = dx;
                    break;
                case 180:
                    px = width - dx;
                    py = dy;
                    break;
                case 270:
                    px = width - dy;
                    py = height - dx;
                    break;
                default:
                    px = dx;
                    py = height - dy;
                    break;
            }

            return new PointF((float) (px + originX), (float) (py + originY));
        }

        /// <summary>Converts a position in PDF user space to the device space of the displayed page (pixels at the zoom).</summary>
        public PointF PointUserToDev(PointF point)
        {
            double width, height, originX, originY;
            int rotation;
            if (!PageGeometry(out width, out height, out originX, out originY, out rotation))
            {
                return point;
            }

            var scale = _zoom / 72.0;
            double px = point.X - originX, py = point.Y - originY, dx, dy;
            switch (rotation)
            {
                case 90:
                    dx = py;
                    dy = px;
                    break;
                case 180:
                    dx = width - px;
                    dy = py;
                    break;
                case 270:
                    dx = height - py;
                    dy = width - px;
                    break;
                default:
                    dx = px;
                    dy = height - py;
                    break;
            }

            return new PointF((float) (dx * scale), (float) (dy * scale));
        }

        /// <summary>
        /// Writes the pages as PostScript level 2: vector pages, with the pages the PostScript renderer cannot express (transparency,
        /// shadings, patterns, soft masks) as images. Returns 0, or -1 without a document or when the file cannot be written.
        /// </summary>
        public int PrintToFile(string fileName, int fromPage, int toPage)
        {
            var document = _document;
            if (document == null || string.IsNullOrEmpty(fileName))
            {
                return -1;
            }

            try
            {
                lock (document.Pages.SyncRoot)
                using (var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write))
                {
                    PdfViewerLibrary.Engine.Export.PsDocumentWriter.Write(document.File, stream, fromPage, toPage, null);
                }

                return 0;
            }
            catch (IOException)
            {
                return -1;
            }
            catch (UnauthorizedAccessException)
            {
                return -1;
            }
            catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
            {
                return -1;
            }
        }

        /// <summary>
        /// Renders the current page at the zoom into the bitmap that <see cref="DrawPageHdc" /> paints, and raises
        /// <see cref="RenderNotifyFinished" />. A page already rendered at this zoom is kept unless <paramref name="bForce" />.
        /// </summary>
        public bool RenderPage(IntPtr handler, bool bForce, bool bEnableThread)
        {
            return bEnableThread ? RenderPageThread(handler, bForce) : RenderCurrentPage(bForce);
        }

        public bool RenderPage(IntPtr handler, bool bForce)
        {
            return RenderCurrentPage(bForce);
        }

        public bool RenderPage(IntPtr handler)
        {
            return RenderCurrentPage(false);
        }

        /// <summary>
        /// Renders on a worker thread and raises <see cref="RenderNotifyFinished" /> and <see cref="RenderFinished" /> from it.
        /// A request made while an earlier one is still waiting to start joins it: one render of the latest page and zoom.
        /// </summary>
        public bool RenderPageThread(IntPtr hwndHandle, bool bForce)
        {
            if (_document == null || _currentPage < 1)
            {
                return false;
            }

            if (bForce)
            {
                Interlocked.Exchange(ref _renderQueuedForce, 1);
            }

            if (Interlocked.CompareExchange(ref _renderQueued, 1, 0) != 0)
            {
                return true;
            }

            Interlocked.Increment(ref _busy);
            ThreadPool.QueueUserWorkItem(state =>
            {
                // From here on a new request queues a new render, which sees the state set before it.
                Interlocked.Exchange(ref _renderQueued, 0);
                var force = Interlocked.Exchange(ref _renderQueuedForce, 0) != 0;
                try
                {
                    RenderCurrentPage(force, false);
                }
                catch (Exception)
                {
                    // A failed render is reported through RenderNotifyFinished.
                }
                finally
                {
                    // The native engine is idle by the time it raises RenderFinished.
                    Interlocked.Decrement(ref _busy);
                }

                try
                {
                    RenderFinished?.Invoke(this, EventArgs.Empty);
                }
                catch (Exception)
                {
                    // A handler that fails must not end the process from a pool thread.
                }
            });
            return true;
        }

        private bool RenderCurrentPage(bool force, bool countBusy = true)
        {
            var document = _document;
            var pageNumber = _currentPage;
            if (document == null || pageNumber < 1)
            {
                return false;
            }

            if (countBusy)
            {
                Interlocked.Increment(ref _busy);
            }

            var success = false;
            try
            {
                var zoom = _zoom;
                int epoch;
                lock (_stateLock)
                {
                    epoch = _renderEpoch;
                    if (!force && _rendered != null && _renderedPage == pageNumber && _renderedZoom == zoom)
                    {
                        success = true;
                    }
                }

                if (!success && !document.Pages.Closed)
                {
                    var bitmap = document.Pages.Render(pageNumber, zoom, true);
                    lock (_stateLock)
                    {
                        if (_document == document)
                        {
                            if (_rendered != null)
                            {
                                _rendered.Dispose();
                            }

                            _rendered = bitmap;
                            // A form change during the render made it stale: draw it, but render again next time.
                            _renderedPage = epoch == _renderEpoch ? pageNumber : 0;
                            _renderedZoom = zoom;
                            success = true;
                        }
                        else
                        {
                            bitmap.Dispose();
                        }
                    }
                }
            }
            catch (Exception)
            {
                success = false;
            }
            finally
            {
                if (countBusy)
                {
                    Interlocked.Decrement(ref _busy);
                }
            }

            RenderNotifyFinished?.Invoke(this, new RenderNotifyFinishedArgs(pageNumber, success));
            return success;
        }

        private void RunJpgExport(ManagedDocument document, string fileName, int first, int last, double dpi, int quality)
        {
            try
            {
                var codec = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
                using (var parameters = new EncoderParameters(1))
                {
                    parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long) Math.Max(0, Math.Min(100, quality)));
                    for (var page = first; page <= last && !_cancelJpg && !document.Pages.Closed; page++)
                    {
                        var handlers = ExportJpgProgress;
                        if (handlers != null)
                        {
                            var args = new ExportJpgProgressArgs(last - first + 1, page - first + 1);
                            // The native engine ignores the handler's return value; only CancelJpgExport stops the export.
                            handlers(this, args);
                        }

#if GTK
                        // The engine's managed encoder, as the HTML export: the same bytes on every OS, no gdk-pixbuf saver.
                        File.WriteAllBytes(JpgPath(fileName, page), document.Pages.RenderJpeg(page, dpi, quality));
#else
                        using (var bitmap = document.Pages.Render(page, dpi, true))
                        {
                            bitmap.Save(JpgPath(fileName, page), codec, parameters);
                        }
#endif
                    }
                }
            }
            catch (Exception)
            {
                // The export ends; the finished event tells the caller.
            }
            finally
            {
                Interlocked.Exchange(ref _jpgBusy, 0);
            }

            try
            {
                ExportJpgFinished?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception)
            {
                // A handler that fails must not end the process from a pool thread.
            }
        }

        private static string JpgPath(string fileName, int page)
        {
            // printf style: %d and %0Nd are replaced by the page number; without one every page goes to the same file.
            return System.Text.RegularExpressions.Regex.Replace(fileName, "%(0?)(\\d*)d", match =>
            {
                var width = match.Groups[2].Value.Length == 0 ? 0 : int.Parse(match.Groups[2].Value);
                var digits = page.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return match.Groups[1].Length > 0 ? digits.PadLeft(width, '0') : digits.PadLeft(width);
            });
        }

        private TextSearcher Searcher()
        {
            var document = _document;
            if (document == null)
            {
                return null;
            }

            var searcher = _searcher;
            if (searcher == null)
            {
                searcher = document.Pages.CreateSearcher();
                lock (_stateLock)
                {
                    if (_document != document)
                    {
                        return null;
                    }

                    _searcher = _searcher ?? searcher;
                    searcher = _searcher;
                }
            }

            return searcher;
        }

        private static TextSearchStart ToStart(PdfSearchOrder order)
        {
            return order == PdfSearchOrder.PdfSearchFromBegin ? TextSearchStart.FromBegin : TextSearchStart.FromCurrent;
        }

        private static void RequireWindowHandles()
        {
            if (!PdfViewerLibrary.Platform.PlatformServices.Current.SupportsWindowHandles)
            {
                throw new PlatformNotSupportedException("A window handle or device context is only supported on Windows; use IPdfPortableRendering.");
            }
        }

        private void Fit(IntPtr handler, bool byWidth)
        {
            RequireWindowHandles();

            NativeRect rect;
            if (handler == IntPtr.Zero || !GetClientRect(handler, out rect))
            {
                return;
            }

            Fit(new Size(rect.Right - rect.Left, rect.Bottom - rect.Top), byWidth);
        }

        private void Fit(Size clientSize, bool byWidth)
        {
            double width, height, originX, originY;
            int rotation;
            if (!PageGeometry(out width, out height, out originX, out originY, out rotation))
            {
                return;
            }

            var swap = rotation % 180 != 0;
            var pageSize = byWidth ? (swap ? height : width) : (swap ? width : height);
            var client = byWidth ? clientSize.Width : clientSize.Height;
            if (pageSize > 0 && client > 0)
            {
                _zoom = client * 72.0 / pageSize;
            }
        }

        // The size, lower left corner and /Rotate of the current page, in points.
        private bool PageGeometry(out double width, out double height, out double originX, out double originY, out int rotation)
        {
            width = height = originX = originY = 0;
            rotation = 0;
            var document = _document;
            if (document == null || _currentPage < 1)
            {
                return false;
            }

            try
            {
                var page = document.Pages.GetPage(_currentPage);
                var view = page.View;
                width = view[2] - view[0];
                height = view[3] - view[1];
                originX = view[0];
                originY = view[1];
                rotation = ((page.Rotate % 360) + 360) % 360;
                return true;
            }
            catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
            {
                return false;
            }
        }
        private DocumentInfo Info
        {
            get
            {
                if (_document == null)
                {
                    return null;
                }

                return _info ?? (_info = _document.File.DocumentInfo);
            }
        }

        private bool Load(byte[] data)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PdfWrapper));
            }

            PdfLoadBegin?.Invoke(this, EventArgs.Empty);
            Close();
            _document = Open(data);
            _currentPage = _document.PageCount > 0 ? 1 : 0;
            _form.Rebind(_document, false);
            PdfLoadCompeted?.Invoke(this, EventArgs.Empty);
            return true;
        }

        /// <summary>
        /// Opens the document with the user password, then with the owner password. As the native wrapper does,
        /// a missing or wrong password is a <see cref="SecurityException" /> and a damaged file an
        /// <see cref="InvalidDataException" />.
        /// </summary>
        private ManagedDocument Open(byte[] data)
        {
            try
            {
                PasswordException failure = null;
                foreach (var password in new[] { _userPassword, _ownerPassword })
                {
                    if (failure != null && string.IsNullOrEmpty(password))
                    {
                        continue;
                    }

                    try
                    {
                        return new ManagedDocument(PdfFile.Open(data, string.IsNullOrEmpty(password) ? null : password));
                    }
                    catch (PasswordException ex)
                    {
                        if (failure == null || ex.Reason == PasswordReason.IncorrectPassword)
                        {
                            failure = ex;
                        }
                    }
                }

                throw new SecurityException(failure.Message, failure);
            }
            catch (SecurityException)
            {
                throw;
            }
            catch (Exception ex) when (!(ex is IOException) && !(ex is OutOfMemoryException))
            {
                throw new InvalidDataException(ex.Message, ex);
            }
        }

        private int Clamp(int page)
        {
            var count = PageCount;
            if (count == 0)
            {
                return 0;
            }

            return Math.Max(1, Math.Min(count, page));
        }

        private int PageSize(Func<PdfPage, double> points)
        {
            if (_document == null || _currentPage < 1)
            {
                return 0;
            }

            // The native engine truncates the size in pixels.
            return (int) (points(new PdfPage(_document, _currentPage)) * _zoom / 72.0);
        }
    }
}
