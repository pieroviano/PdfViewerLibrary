using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Model.Enums;
using PdfViewerLibrary.Model.EventArgs;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPdfWrapper interface
    /// </summary>
    public interface IPdfWrapper: IDisposable
    {
        /// <summary>
        ///     Sets the owner password.
        /// </summary>
        /// <value>
        ///     The owner password.
        /// </value>
        string OwnerPassword { set; }

        /// <summary>
        ///     Sets the user password.
        /// </summary>
        /// <value>
        ///     The user password.
        /// </value>
        string UserPassword { set; }

        /// <summary>
        ///     Gets the search results.
        /// </summary>
        /// <value>
        ///     The search results.
        /// </value>
        List<IPdfSearchResult> SearchResults { get; }

        /// <summary>
        ///     Gets the outline.
        /// </summary>
        /// <value>
        ///     The outline.
        /// </value>
        List<IOutlineItem> Outline { get; }

        /// <summary>
        ///     Gets or sets the client bounds.
        /// </summary>
        /// <value>
        ///     The client bounds.
        /// </value>
        Rectangle ClientBounds { get; set; }

        /// <summary>
        ///     Gets or sets the current page.
        /// </summary>
        /// <value>
        ///     The current page.
        /// </value>
        int CurrentPage { get; set; }

        /// <summary>
        ///     Gets the page count.
        /// </summary>
        /// <value>
        ///     The page count.
        /// </value>
        int PageCount { get; }

        /// <summary>
        ///     Gets or sets the current y.
        /// </summary>
        /// <value>
        ///     The current y.
        /// </value>
        int CurrentY { get; set; }

        /// <summary>
        ///     Gets or sets the current x.
        /// </summary>
        /// <value>
        ///     The current x.
        /// </value>
        int CurrentX { get; set; }

        /// <summary>
        ///     Gets the height of the page.
        /// </summary>
        /// <value>
        ///     The height of the page.
        /// </value>
        int PageHeight { get; }

        /// <summary>
        ///     Gets the width of the page.
        /// </summary>
        /// <value>
        ///     The width of the page.
        /// </value>
        int PageWidth { get; }

        /// <summary>
        ///     Gets or sets the zoom.
        /// </summary>
        /// <value>
        ///     The zoom.
        /// </value>
        double Zoom { get; set; }

        /// <summary>
        ///     Gets the last modified date.
        /// </summary>
        /// <value>
        ///     The last modified date.
        /// </value>
        DateTime LastModifiedDate { get; }

        /// <summary>
        ///     Gets the creation date.
        /// </summary>
        /// <value>
        ///     The creation date.
        /// </value>
        DateTime CreationDate { get; }

        /// <summary>
        ///     Gets the producer.
        /// </summary>
        /// <value>
        ///     The producer.
        /// </value>
        string Producer { get; }

        /// <summary>
        ///     Gets the creator.
        /// </summary>
        /// <value>
        ///     The creator.
        /// </value>
        string Creator { get; }

        /// <summary>
        ///     Gets the keywords.
        /// </summary>
        /// <value>
        ///     The keywords.
        /// </value>
        string Keywords { get; }

        /// <summary>
        ///     Gets the subject.
        /// </summary>
        /// <value>
        ///     The subject.
        /// </value>
        string Subject { get; }

        /// <summary>
        ///     Gets the title.
        /// </summary>
        /// <value>
        ///     The title.
        /// </value>
        string Title { get; }

        /// <summary>
        ///     Gets the author.
        /// </summary>
        /// <value>
        ///     The author.
        /// </value>
        string Author { get; }

        /// <summary>
        ///     Gets or sets the render dpi.
        /// </summary>
        /// <value>
        ///     The render dpi.
        /// </value>
        double RenderDpi { get; set; }

        /// <summary>
        ///     Gets or sets a value indicating whether [search case sensitive].
        /// </summary>
        /// <value>
        ///     <c>true</c> if [search case sensitive]; otherwise, <c>false</c>.
        /// </value>
        bool SearchCaseSensitive { get; set; }

        /// <summary>
        ///     Gets or sets the slice box.
        /// </summary>
        /// <value>
        ///     The slice box.
        /// </value>
        Rectangle SliceBox { get; set; }

        /// <summary>
        ///     Gets a value indicating whether this instance is busy.
        /// </summary>
        /// <value>
        ///     <c>true</c> if this instance is busy; otherwise, <c>false</c>.
        /// </value>
        bool IsBusy { get; }

        /// <summary>
        ///     Gets a value indicating whether this instance is JPG busy.
        /// </summary>
        /// <value>
        ///     <c>true</c> if this instance is JPG busy; otherwise, <c>false</c>.
        /// </value>
        bool IsJpgBusy { get; }

        /// <summary>
        ///     Gets the pages.
        /// </summary>
        /// <value>
        ///     The pages.
        /// </value>
        Dictionary<int, IPdfPage> Pages { get; }

        /// <summary>
        ///     Cancels the JPG export.
        /// </summary>
        void CancelJpgExport();

        /// <summary>
        ///     Releases unmanaged and - optionally - managed resources.
        /// </summary>
        void Dispose();

        /// <summary>
        ///     Draws the page HDC.
        /// </summary>
        /// <param name="hdc">The HDC.</param>
        /// <returns></returns>
        bool DrawPageHdc(IntPtr hdc);

        /// <summary>
        ///     Exports the HTML.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="firstPage">The first page.</param>
        /// <param name="lastPage">The last page.</param>
        /// <param name="params">The parameters.</param>
        /// <returns></returns>
        int ExportHtml(string fileName, int firstPage, int lastPage, IExportHtmlParams @params);

        /// <summary>
        ///     Exports the JPG.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="fromPage">From page.</param>
        /// <param name="toPage">To page.</param>
        /// <param name="renderDpi">The render dpi.</param>
        /// <param name="quality">The quality.</param>
        /// <param name="waitProc">The wait proc.</param>
        /// <returns></returns>
        int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality, int waitProc);

        /// <summary>
        ///     Exports the JPG.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="fromPage">From page.</param>
        /// <param name="toPage">To page.</param>
        /// <param name="renderDpi">The render dpi.</param>
        /// <param name="quality">The quality.</param>
        /// <returns></returns>
        int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality);

        /// <summary>
        ///     Exports the JPG.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="quality">The quality.</param>
        /// <returns></returns>
        int ExportJpg(string fileName, int quality);

        /// <summary>
        ///     Occurs when [export JPG finished].
        /// </summary>
        event EventHandler ExportJpgFinished;

        /// <summary>
        ///     Occurs when [export JPG progress].
        /// </summary>
        event EventHandler<ExportJpgProgressArgs> ExportJpgProgress;

        /// <summary>
        ///     Exports the text.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="firstPage">The first page.</param>
        /// <param name="lastPage">The last page.</param>
        /// <param name="physLayout">if set to <c>true</c> [physical layout].</param>
        /// <param name="rawOrder">if set to <c>true</c> [raw order].</param>
        /// <returns></returns>
        int ExportText(string fileName, int firstPage, int lastPage, bool physLayout, bool rawOrder);

        /// <summary>
        ///     Finds the destination.
        /// </summary>
        /// <param name="destName">Name of the dest.</param>
        /// <returns></returns>
        ILinkDest FindDestination(string destName);

        /// <summary>
        ///     Finds the first.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="searchOrder">The search order.</param>
        /// <param name="backward">if set to <c>true</c> [backward].</param>
        /// <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        /// <returns></returns>
        int FindFirst(string sText, PdfSearchOrder searchOrder, bool backward, bool bWholeWord);

        /// <summary>
        ///     Finds the next.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <returns></returns>
        int FindNext(string sText);

        /// <summary>
        ///     Finds the previous.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <returns></returns>
        int FindPrevious(string sText);

        /// <summary>
        ///     Finds the text.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="iPage">The i page.</param>
        /// <param name="searchOrder">The search order.</param>
        /// <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        /// <param name="bBackward">if set to <c>true</c> [b backward].</param>
        /// <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        /// <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        /// <returns></returns>
        int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc);

        /// <summary>
        ///     Finds the text.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="iPage">The i page.</param>
        /// <param name="searchOrder">The search order.</param>
        /// <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        /// <param name="bBackward">if set to <c>true</c> [b backward].</param>
        /// <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        /// <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        /// <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        /// <returns></returns>
        int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord);

        /// <summary>
        ///     Finds the text.
        /// </summary>
        /// <param name="sText">The s text.</param>
        /// <param name="iPage">The i page.</param>
        /// <param name="searchOrder">The search order.</param>
        /// <param name="bCaseSensitive">if set to <c>true</c> [b case sensitive].</param>
        /// <param name="bBackward">if set to <c>true</c> [b backward].</param>
        /// <param name="bMarkAll">if set to <c>true</c> [b mark all].</param>
        /// <param name="bWholeDoc">if set to <c>true</c> [b whole document].</param>
        /// <param name="bWholeWord">if set to <c>true</c> [b whole word].</param>
        /// <param name="stopOnFirstPageResults">if set to <c>true</c> [stop on first page results].</param>
        /// <returns></returns>
        int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord, bool stopOnFirstPageResults);

        /// <summary>
        ///     Fits to height.
        /// </summary>
        /// <param name="handler">The handler.</param>
        void FitToHeight(IntPtr handler);

        /// <summary>
        ///     Fits to width.
        /// </summary>
        /// <param name="handler">The handler.</param>
        void FitToWidth(IntPtr handler);

        /// <summary>
        ///     Gets the links.
        /// </summary>
        /// <param name="iPage">The i page.</param>
        /// <returns></returns>
        List<IPageLink> GetLinks(int iPage);

        /// <summary>
        ///     Loads the PDF.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <returns></returns>
        bool LoadPdf(Stream stream);

        /// <summary>
        ///     Loads the PDF.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns></returns>
        bool LoadPdf(string fileName);

        /// <summary>
        ///     Next page.
        /// </summary>
        void NextPage();

        /// <summary>
        ///     Occurs when [PDF load begin].
        /// </summary>
        event EventHandler PdfLoadBegin;

        /// <summary>
        ///     Occurs when [PDF load competed].
        /// </summary>
        event EventHandler PdfLoadCompeted;

        /// <summary>
        ///     Perfoms the link action.
        /// </summary>
        /// <param name="linkPtr">The link PTR.</param>
        /// <returns></returns>
        int PerfomLinkAction(IntPtr linkPtr);

        /// <summary>
        ///     Points the dev to user.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns></returns>
        PointF PointDevToUser(PointF point);

        /// <summary>
        ///     Points the user to dev.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns></returns>
        PointF PointUserToDev(PointF point);

        /// <summary>
        ///     Previous page.
        /// </summary>
        void PreviousPage();

        /// <summary>
        ///     Prints to file.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="fromPage">From page.</param>
        /// <param name="toPage">To page.</param>
        /// <returns></returns>
        int PrintToFile(string fileName, int fromPage, int toPage);

        /// <summary>
        ///     Occurs when [render finished].
        /// </summary>
        event EventHandler RenderFinished;

        /// <summary>
        ///     Occurs when [render notify finished].
        /// </summary>
        event EventHandler<RenderNotifyFinishedArgs> RenderNotifyFinished;

        /// <summary>
        ///     Renders the page.
        /// </summary>
        /// <param name="handler">The handler.</param>
        /// <param name="bForce">if set to <c>true</c> [b force].</param>
        /// <param name="bEnableThread">if set to <c>true</c> [b enable thread].</param>
        /// <returns></returns>
        bool RenderPage(IntPtr handler, bool bForce, bool bEnableThread);

        /// <summary>
        ///     Renders the page.
        /// </summary>
        /// <param name="handler">The handler.</param>
        /// <param name="bForce">if set to <c>true</c> [b force].</param>
        /// <returns></returns>
        bool RenderPage(IntPtr handler, bool bForce);

        /// <summary>
        ///     Renders the page.
        /// </summary>
        /// <param name="handler">The handler.</param>
        /// <returns></returns>
        bool RenderPage(IntPtr handler);

        /// <summary>
        ///     Renders the page thread.
        /// </summary>
        /// <param name="hwndHandle">The HWND handle.</param>
        /// <param name="bForce">if set to <c>true</c> [b force].</param>
        /// <returns></returns>
        bool RenderPageThread(IntPtr hwndHandle, bool bForce);

        /// <summary>
        ///     Zooms the in.
        /// </summary>
        void ZoomIn();

        /// <summary>
        ///     Zooms the out.
        /// </summary>
        void ZoomOut();
    }
}