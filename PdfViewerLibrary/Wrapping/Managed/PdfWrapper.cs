using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Engine.Core;
using DocumentInfo = PdfViewerLibrary.Engine.Document.DocumentInfo;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// <see cref="IPdfWrapper" /> backed by the managed PDF engine. Loading, metadata, page sizes, outline,
    /// links and named destinations are implemented; rendering, text, search, export and printing throw
    /// <see cref="NotSupportedException" /> until the engine can do them. The view bookkeeping (current page,
    /// zoom, client bounds) works as in the native wrapper.
    /// </summary>
    public class PdfWrapper : IPdfWrapper
    {
        private const string NotSupported = "Not yet supported by the managed engine";
        private const double DefaultZoom = 72;
        private const double ZoomStep = 10;
        private const double MinimumZoom = 10;
        private const double MaximumZoom = 1000;

        private ManagedDocument _document;
        private DocumentInfo _info;
        private int _currentPage;
        private double _zoom = DefaultZoom;
        private string _userPassword;
        private string _ownerPassword;
        private bool _disposed;

        public event EventHandler ExportJpgFinished
        {
            add { }
            remove { }
        }

        public event EventHandler<ExportJpgProgressArgs> ExportJpgProgress
        {
            add { }
            remove { }
        }

        public event EventHandler<RenderNotifyFinishedArgs> RenderNotifyFinished
        {
            add { }
            remove { }
        }

        public event EventHandler RenderFinished
        {
            add { }
            remove { }
        }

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

        public List<IPdfSearchResult> SearchResults => new List<IPdfSearchResult>();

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

        public bool IsBusy => false;

        public bool IsJpgBusy => false;

        public Dictionary<int, IPdfPage> Pages
        {
            get
            {
                var pages = new Dictionary<int, IPdfPage>();
                for (var number = 1; number <= PageCount; number++)
                {
                    pages.Add(number, new PdfPage(_document, number));
                }

                return pages;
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
            _zoom = Math.Min(MaximumZoom, _zoom + ZoomStep);
        }

        public void ZoomOut()
        {
            _zoom = Math.Max(MinimumZoom, _zoom - ZoomStep);
        }

        public void Dispose()
        {
            _disposed = true;
            _document = null;
            _info = null;
        }

        public void CancelJpgExport()
        {
        }

        public bool DrawPageHdc(IntPtr hdc)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int ExportHtml(string fileName, int firstPage, int lastPage, IExportHtmlParams @params)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality, int waitProc)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int ExportJpg(string fileName, int quality)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int ExportText(string fileName, int firstPage, int lastPage, bool physLayout, bool rawOrder)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int FindFirst(string sText, PdfSearchOrder searchOrder, bool backward, bool bWholeWord)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int FindNext(string sText)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int FindPrevious(string sText)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord, bool stopOnFirstPageResults)
        {
            throw new NotSupportedException(NotSupported);
        }

        public void FitToHeight(IntPtr handler)
        {
            throw new NotSupportedException(NotSupported);
        }

        public void FitToWidth(IntPtr handler)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int PerfomLinkAction(IntPtr linkPtr)
        {
            throw new NotSupportedException(NotSupported);
        }

        public PointF PointDevToUser(PointF point)
        {
            throw new NotSupportedException(NotSupported);
        }

        public PointF PointUserToDev(PointF point)
        {
            throw new NotSupportedException(NotSupported);
        }

        public int PrintToFile(string fileName, int fromPage, int toPage)
        {
            throw new NotSupportedException(NotSupported);
        }

        public bool RenderPage(IntPtr handler, bool bForce, bool bEnableThread)
        {
            throw new NotSupportedException(NotSupported);
        }

        public bool RenderPage(IntPtr handler, bool bForce)
        {
            throw new NotSupportedException(NotSupported);
        }

        public bool RenderPage(IntPtr handler)
        {
            throw new NotSupportedException(NotSupported);
        }

        public bool RenderPageThread(IntPtr hwndHandle, bool bForce)
        {
            throw new NotSupportedException(NotSupported);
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
            _document = null;
            _info = null;
            _document = Open(data);
            _currentPage = _document.PageCount > 0 ? 1 : 0;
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

            return (int) Math.Round(points(new PdfPage(_document, _currentPage)) * _zoom / 72.0);
        }
    }
}
