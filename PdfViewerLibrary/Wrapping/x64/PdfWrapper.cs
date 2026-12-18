using System;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using CoreLibrary.Logging;
using PDFLibNet64;
using PdfLibNetLibrary;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PdfWrapper class
    /// </summary>
    /// <seealso cref="IPdfWrapper" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class PdfWrapper : IPdfWrapper
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFWrapper _item;
        /// <summary>
        /// The path
        /// </summary>
        private string _path;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfWrapper" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PdfWrapper(PDFWrapper item)
        {
            _item = item;
            _item.ExportJpgFinished += PdfWrapper_ExportJpgFinished;
            _item.ExportJpgProgress += PdfWrapper_ExportJpgProgress;
            _item.RenderNotifyFinished += PdfWrapper_RenderNotifyFinished;
            _item.RenderFinished += PdfWrapper_RenderFinished;
            _item.PDFLoadBegin += PdfWrapper_PDFLoadBegin;
            _item.PDFLoadCompeted += PdfWrapper_PDFLoadCompeted;
        }


        /// <summary>
        /// Moves the file ex.
        /// </summary>
        /// <param name="lpExistingFileName">Name of the lp existing file.</param>
        /// <param name="lpNewFileName">Name of the lp new file.</param>
        /// <param name="dwFlags">The dw flags.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        [System.Runtime.InteropServices.DllImportAttribute("kernel32.dll", EntryPoint = "MoveFileEx")]
        internal static extern bool MoveFileEx(string lpExistingFileName, string lpNewFileName,
            MoveFileFlags dwFlags);

        /// <summary>
        /// Releases unmanaged and - optionally - managed resources.
        /// </summary>
        public void Dispose()
        {
            _item.Dispose();
            try
            {
                if (!string.IsNullOrEmpty(_path))
                {
                    File.Delete(_path);
                }
            }
            catch (Exception e)
            {
                LoggerFactory.Instance.GetLogger().Error(e.ToString());
                MoveFileEx(_path, null, MoveFileFlags.MOVEFILE_DELAY_UNTIL_REBOOT);
            }
        }

        /// <summary>
        /// Occurs when [export JPG finished].
        /// </summary>
        public event EventHandler ExportJpgFinished;

        /// <summary>
        /// Occurs when [export JPG progress].
        /// </summary>
        public event EventHandler<ExportJpgProgressArgs> ExportJpgProgress;

        /// <summary>
        /// Occurs when [render notify finished].
        /// </summary>
        public event EventHandler<RenderNotifyFinishedArgs> RenderNotifyFinished;

        /// <summary>
        /// Occurs when [render finished].
        /// </summary>
        public event EventHandler RenderFinished;

        /// <summary>
        /// Occurs when [PDF load begin].
        /// </summary>
        public event EventHandler PdfLoadBegin;

        /// <summary>
        /// Occurs when [PDF load competed].
        /// </summary>
        public event EventHandler PdfLoadCompeted;

        /// <summary>
        /// Sets the owner password.
        /// </summary>
        /// <value>The owner password.</value>
        public string OwnerPassword
        {
            set => _item.OwnerPassword = value;
        }

        /// <summary>
        /// Sets the user password.
        /// </summary>
        /// <value>The user password.</value>
        public string UserPassword
        {
            set => _item.UserPassword = value;
        }

        /// <summary>
        /// Gets the search results.
        /// </summary>
        /// <value>The search results.</value>
        public List<IPdfSearchResult> SearchResults
        {
            get
            {
                var searchResults = new List<IPdfSearchResult>();
                var pdfSearchResults = _item.SearchResults;
                foreach (var pdfSearchResult in pdfSearchResults)
                {
                    searchResults.Add(new PdfSearchResult(pdfSearchResult));
                }

                return searchResults;
            }
        }

        /// <summary>
        /// Gets the outline.
        /// </summary>
        /// <value>The outline.</value>
        public List<IOutlineItem> Outline
        {
            get
            {
                var outlineItems = _item.Outline;
                var items = new List<IOutlineItem>();
                foreach (var outlineItem in outlineItems)
                {
                    items.Add(new OutlineItem(outlineItem));
                }

                return items;
            }
        }

        /// <summary>
        /// Gets or sets the client bounds.
        /// </summary>
        /// <value>The client bounds.</value>
        public Rectangle ClientBounds
        {
            get => _item.ClientBounds;
            set => _item.ClientBounds = value;
        }

        /// <summary>
        /// Gets or sets the current page.
        /// </summary>
        /// <value>The current page.</value>
        public int CurrentPage
        {
            get => _item.CurrentPage;
            set => _item.CurrentPage = value;
        }

        /// <summary>
        /// Gets the page count.
        /// </summary>
        /// <value>The page count.</value>
        public int PageCount => _item.PageCount;

        /// <summary>
        /// Gets or sets the current y.
        /// </summary>
        /// <value>The current y.</value>
        public int CurrentY
        {
            get => _item.CurrentY;
            set => _item.CurrentY = value;
        }

        /// <summary>
        /// Gets or sets the current x.
        /// </summary>
        /// <value>The current x.</value>
        public int CurrentX
        {
            get => _item.CurrentX;
            set => _item.CurrentX = value;
        }

        /// <summary>
        /// Gets the height of the page.
        /// </summary>
        /// <value>The height of the page.</value>
        public int PageHeight => _item.PageHeight;

        /// <summary>
        /// Gets the width of the page.
        /// </summary>
        /// <value>The width of the page.</value>
        public int PageWidth => _item.PageWidth;

        /// <summary>
        /// Gets or sets the zoom.
        /// </summary>
        /// <value>The zoom.</value>
        public double Zoom
        {
            get => _item.Zoom;
            set => _item.Zoom = value;
        }

        /// <summary>
        /// Gets the last modified date.
        /// </summary>
        /// <value>The last modified date.</value>
        public DateTime LastModifiedDate => _item.LastModifiedDate;

        /// <summary>
        /// Gets the creation date.
        /// </summary>
        /// <value>The creation date.</value>
        public DateTime CreationDate => _item.CreationDate;

        /// <summary>
        /// Gets the producer.
        /// </summary>
        /// <value>The producer.</value>
        public string Producer => _item.Producer;

        /// <summary>
        /// Gets the creator.
        /// </summary>
        /// <value>The creator.</value>
        public string Creator => _item.Creator;

        /// <summary>
        /// Gets the keywords.
        /// </summary>
        /// <value>The keywords.</value>
        public string Keywords => _item.Keywords;

        /// <summary>
        /// Gets the subject.
        /// </summary>
        /// <value>The subject.</value>
        public string Subject => _item.Subject;

        /// <summary>
        /// Gets the title.
        /// </summary>
        /// <value>The title.</value>
        public string Title => _item.Title;

        /// <summary>
        /// Gets the author.
        /// </summary>
        /// <value>The author.</value>
        public string Author => _item.Author;

        /// <summary>
        /// Gets or sets the render dpi.
        /// </summary>
        /// <value>The render dpi.</value>
        public double RenderDpi
        {
            get => _item.RenderDPI;
            set => _item.RenderDPI = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [search case sensitive].
        /// </summary>
        /// <value><c>true</c> if [search case sensitive]; otherwise, <c>false</c>.</value>
        public bool SearchCaseSensitive
        {
            get => _item.SearchCaseSensitive;
            set => _item.SearchCaseSensitive = value;
        }

        /// <summary>
        /// Gets or sets the slice box.
        /// </summary>
        /// <value>The slice box.</value>
        public Rectangle SliceBox
        {
            get => _item.SliceBox;
            set => _item.SliceBox = value;
        }

        /// <summary>
        /// Gets a value indicating whether this instance is busy.
        /// </summary>
        /// <value><c>true</c> if this instance is busy; otherwise, <c>false</c>.</value>
        public bool IsBusy => _item.IsBusy;

        /// <summary>
        /// Gets a value indicating whether this instance is JPG busy.
        /// </summary>
        /// <value><c>true</c> if this instance is JPG busy; otherwise, <c>false</c>.</value>
        public bool IsJpgBusy => _item.IsJpgBusy;

        /// <summary>
        /// Gets the pages.
        /// </summary>
        /// <value>The pages.</value>
        public Dictionary<int, IPdfPage> Pages
        {
            get
            {
                var pdfPages = _item.Pages;
                var dictionary = new Dictionary<int, IPdfPage>();
                foreach (var pdfPage in pdfPages)
                {
                    dictionary.Add(pdfPage.Key, new PdfPage(pdfPage.Value));
                }

                return dictionary;
            }
        }

        /// <summary>
        /// Exports the JPG.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="fromPage">From page.</param>
        /// <param name="toPage">To page.</param>
        /// <param name="renderDPI">The render dpi.</param>
        /// <param name="quality">The quality.</param>
        /// <param name="waitProc">The wait proc.</param>
        /// <returns>System.Int32.</returns>
        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDPI, int quality, int waitProc)
        {
            return _item.ExportJpg(fileName, fromPage, toPage, renderDPI, quality, waitProc);
        }

        /// <summary>
        /// Exports the JPG.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="fromPage">From page.</param>
        /// <param name="toPage">To page.</param>
        /// <param name="renderDPI">The render dpi.</param>
        /// <param name="quality">The quality.</param>
        /// <returns>System.Int32.</returns>
        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDPI, int quality)
        {
            return _item.ExportJpg(fileName, fromPage, toPage, renderDPI, quality);
        }

        /// <summary>
        /// Exports the JPG.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="quality">The quality.</param>
        /// <returns>System.Int32.</returns>
        public int ExportJpg(string fileName, int quality)
        {
            return _item.ExportJpg(fileName, quality);
        }

        /// <summary>
        /// Cancels the JPG export.
        /// </summary>
        public void CancelJpgExport()
        {
            _item.CancelJpgExport();
        }

        /// <summary>
        /// Exports the text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="firstPage">The first page.</param>
        /// <param name="lastPage">The last page.</param>
        /// <param name="physLayout">if set to <c>true</c> [physical layout].</param>
        /// <param name="rawOrder">if set to <c>true</c> [raw order].</param>
        /// <returns>System.Int32.</returns>
        public int ExportText(string fileName, int firstPage, int lastPage, bool physLayout, bool rawOrder)
        {
            return _item.ExportText(fileName, firstPage, lastPage, physLayout, rawOrder);
        }

        /// <summary>
        /// Exports the HTML.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="firstPage">The first page.</param>
        /// <param name="lastPage">The last page.</param>
        /// <param name="params">The parameters.</param>
        /// <returns>System.Int32.</returns>
        public int ExportHtml(string fileName, int firstPage, int lastPage, IExportHtmlParams @params)
        {
            return _item.ExportHtml(fileName, firstPage, lastPage, UnwrapExportHtmlParams(@params));
        }

        private static PdfLibNetLibrary.ExportHtmlParams UnwrapExportHtmlParams(IExportHtmlParams @params)
        {
            switch (@params)
            {
                case ExportHtmlParams wrapper:
                    return wrapper.Item;
                case null:
                    throw new ArgumentNullException(nameof(@params));
                default:
                    // Copy any other implementation into the native parameter type.
                    return new PdfLibNetLibrary.ExportHtmlParams
                    {
                        ImageExtension = @params.ImageExtension,
                        EncodeName = @params.EncodeName,
                        OutputHiddenText = @params.OutputHiddenText,
                        IgnoreImages = @params.IgnoreImages,
                        HtmlLinks = @params.HtmlLinks,
                        ComplexMode = @params.ComplexMode,
                        NoFrames = @params.NoFrames,
                        Zoom = @params.Zoom,
                        JpegQuality = @params.JpegQuality
                    };
            }
        }

        /// <summary>
        /// Perfoms the link action.
        /// </summary>
        /// <param name="linkPtr">The link PTR.</param>
        /// <returns>System.Int32.</returns>
        public unsafe int PerfomLinkAction(IntPtr linkPtr)
        {
            return _item.PerfomLinkAction(linkPtr);
        }

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool LoadPdf(Stream stream)
        {
            var streamLength = stream.Length;
            var bytes = new byte[streamLength];
            stream.Read(bytes, 0, (int) streamLength);
            _path = Path.ChangeExtension(Path.GetTempFileName(), ".pdf");
            File.WriteAllBytes(_path,bytes);
            stream.Close();
            return _item.LoadPDF(_path);
        }

        /// <summary>
        /// Loads the PDF.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool LoadPdf(string fileName)
        {
            return _item.LoadPDF(fileName);
        }

        /// <summary>
        /// Renders the page thread.
        /// </summary>
        /// <param name="hwndHandle">The HWND handle.</param>
        /// <param name="bForce">if set to <c>true</c> [b force].</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool RenderPageThread(IntPtr hwndHandle, bool bForce)
        {
            return _item.RenderPageThread(hwndHandle, bForce);
        }

        /// <summary>
        /// Renders the page.
        /// </summary>
        /// <param name="handler">The handler.</param>
        /// <param name="bForce">if set to <c>true</c> [b force].</param>
        /// <param name="bEnableThread">if set to <c>true</c> [b enable thread].</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool RenderPage(IntPtr handler, bool bForce, bool bEnableThread)
        {
            return _item.RenderPage(handler, bForce, bEnableThread);
        }

        /// <summary>
        /// Renders the page.
        /// </summary>
        /// <param name="handler">The handler.</param>
        /// <param name="bForce">if set to <c>true</c> [b force].</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool RenderPage(IntPtr handler, bool bForce)
        {
            return _item.RenderPage(handler, bForce);
        }

        /// <summary>
        /// Renders the page.
        /// </summary>
        /// <param name="handler">The handler.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool RenderPage(IntPtr handler)
        {
            return _item.RenderPage(handler);
        }

        /// <summary>
        /// Draws the page HDC.
        /// </summary>
        /// <param name="hdc">The HDC.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool DrawPageHdc(IntPtr hdc)
        {
            return _item.DrawPageHDC(hdc);
        }

        /// <summary>
        /// Fits to width.
        /// </summary>
        /// <param name="handler">The handler.</param>
        public void FitToWidth(IntPtr handler)
        {
            _item.FitToWidth(handler);
        }

        /// <summary>
        /// Fits to height.
        /// </summary>
        /// <param name="handler">The handler.</param>
        public void FitToHeight(IntPtr handler)
        {
            _item.FitToHeight(handler);
        }

        /// <summary>
        /// Zooms the in.
        /// </summary>
        public void ZoomIn()
        {
            _item.ZoomIN();
        }

        /// <summary>
        /// Zooms the out.
        /// </summary>
        public void ZoomOut()
        {
            _item.ZoomOut();
        }

        /// <summary>
        /// Next page.
        /// </summary>
        public void NextPage()
        {
            _item.NextPage();
        }

        /// <summary>
        /// Previous page.
        /// </summary>
        public void PreviousPage()
        {
            _item.PreviousPage();
        }

        /// <summary>
        /// Finds the destination.
        /// </summary>
        /// <param name="destName">Name of the dest.</param>
        /// <returns>ILinkDest.</returns>
        public ILinkDest FindDestination(string destName)
        {
            return new LinkDest(_item.FindDestination(destName));
        }

        /// <summary>
        /// Finds the text.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="iPage">The i page.</param>
        /// <param name="SearchOrder">The search order.</param>
        /// <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        /// <param name="bBackward">if set to <c>true</c> [b backward].</param>
        /// <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        /// <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        /// <returns>System.Int32.</returns>
        public int FindText(string sText, int iPage, PdfSearchOrder SearchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll,
            bool bWholeDoc)
        {
            return _item.FindText(sText, iPage, (PDFSearchOrder) (int) SearchOrder, bCaseSensitive, bBackward, bMarkAll,
                bWholeDoc);
        }

        /// <summary>
        /// Finds the text.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="iPage">The i page.</param>
        /// <param name="SearchOrder">The search order.</param>
        /// <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        /// <param name="bBackward">if set to <c>true</c> [b backward].</param>
        /// <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        /// <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        /// <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        /// <returns>System.Int32.</returns>
        public int FindText(string sText, int iPage, PdfSearchOrder SearchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll,
            bool bWholeDoc, bool bWholeWord)
        {
            return _item.FindText(sText, iPage, (PDFSearchOrder) (int) SearchOrder, bCaseSensitive, bBackward, bMarkAll,
                bWholeDoc, bWholeWord);
        }

        /// <summary>
        /// Finds the text.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="iPage">The i page.</param>
        /// <param name="SearchOrder">The search order.</param>
        /// <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        /// <param name="bBackward">if set to <c>true</c> [b backward].</param>
        /// <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        /// <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        /// <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        /// <param name="stopOnFirstPageResults">if set to <c>true</c> [stop on first page results].</param>
        /// <returns>System.Int32.</returns>
        public int FindText(string sText, int iPage, PdfSearchOrder SearchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll,
            bool bWholeDoc, bool bWholeWord, bool stopOnFirstPageResults)
        {
            return _item.FindText(sText, iPage, (PDFSearchOrder) (int) SearchOrder, bCaseSensitive, bBackward, bMarkAll,
                bWholeDoc, bWholeWord, stopOnFirstPageResults);
        }

        /// <summary>
        /// Finds the first.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="SearchOrder">The search order.</param>
        /// <param name="Backward">if set to <c>true</c> [backward].</param>
        /// <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        /// <returns>System.Int32.</returns>
        public int FindFirst(string sText, PdfSearchOrder SearchOrder, bool Backward, bool bWholeWord)
        {
            return _item.FindFirst(sText, (PDFSearchOrder) (int) SearchOrder, Backward, bWholeWord);
        }

        /// <summary>
        /// Finds the next.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <returns>System.Int32.</returns>
        public int FindNext(string sText)
        {
            return _item.FindNext(sText);
        }

        /// <summary>
        /// Finds the previous.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <returns>System.Int32.</returns>
        public int FindPrevious(string sText)
        {
            return _item.FindPrevious(sText);
        }

        /// <summary>
        /// Prints to file.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="fromPage">From page.</param>
        /// <param name="toPage">To page.</param>
        /// <returns>System.Int32.</returns>
        public int PrintToFile(string fileName, int fromPage, int toPage)
        {
            return _item.PrintToFile(fileName, fromPage, toPage);
        }

        /// <summary>
        /// Gets the links.
        /// </summary>
        /// <param name="iPage">The i page.</param>
        /// <returns>List&lt;IPageLink&gt;.</returns>
        public List<IPageLink> GetLinks(int iPage)
        {
            var pageLinks = _item.GetLinks(iPage);
            var links = new List<IPageLink>();
            foreach (var pageLink in pageLinks)
            {
                links.Add(new PageLink(pageLink));
            }

            return links;
        }

        /// <summary>
        /// Points the user to dev.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>PointF.</returns>
        public PointF PointUserToDev(PointF point)
        {
            return _item.PointUserToDev(point);
        }

        /// <summary>
        /// Points the dev to user.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>PointF.</returns>
        public PointF PointDevToUser(PointF point)
        {
            return _item.PointDevToUser(point);
        }

        /// <summary>
        /// PDFs the wrapper export JPG finished.
        /// </summary>
        private void PdfWrapper_ExportJpgFinished()
        {
            ExportJpgFinished?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// PDFs the wrapper export JPG progress.
        /// </summary>
        /// <param name="pageCount">The page count.</param>
        /// <param name="currentPage">The current page.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        private bool PdfWrapper_ExportJpgProgress(int pageCount, int currentPage)
        {
            var pdfWrapperExportJpgProgress = false;
            if (ExportJpgProgress != null)
            {
                var exportJpgProgressArgs = new ExportJpgProgressArgs(pageCount, currentPage);
                ExportJpgProgress.Invoke(this, exportJpgProgressArgs);
                pdfWrapperExportJpgProgress = exportJpgProgressArgs.ReturnValue;
            }

            return  pdfWrapperExportJpgProgress;
        }

        /// <summary>
        /// PDFs the wrapper PDF load begin.
        /// </summary>
        private void PdfWrapper_PDFLoadBegin()
        {
            PdfLoadBegin?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// PDFs the wrapper PDF load competed.
        /// </summary>
        private void PdfWrapper_PDFLoadCompeted()
        {
            PdfLoadCompeted?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// PDFs the wrapper render finished.
        /// </summary>
        private void PdfWrapper_RenderFinished()
        {
            RenderFinished?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// PDFs the wrapper render notify finished.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="bSuccesss">if set to <c>true</c> [b successs].</param>
        private void PdfWrapper_RenderNotifyFinished(int page, bool bSuccesss)
        {
            RenderNotifyFinished?.Invoke(this, new RenderNotifyFinishedArgs(page, bSuccesss));
        }
    }
}