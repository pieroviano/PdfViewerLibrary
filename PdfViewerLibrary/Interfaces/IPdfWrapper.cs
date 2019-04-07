using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Delegates;
using PdfViewerLibrary.Model;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfWrapper
    {
        string OwnerPassword { set; }
        string UserPassword { set; }
        List<IPdfSearchResult> SearchResults { get; }
        List<IOutlineItem> Outline { get; }
        Rectangle ClientBounds { get; set; }
        int CurrentPage { get; set; }
        int PageCount { get; }
        int CurrentY { get; set; }
        int CurrentX { get; set; }
        int PageHeight { get; }
        int PageWidth { get; }
        double Zoom { get; set; }
        DateTime LastModifiedDate { get; }
        DateTime CreationDate { get; }
        string Producer { get; }
        string Creator { get; }
        string Keywords { get; }
        string Subject { get; }
        string Title { get; }
        string Author { get; }
        double RenderDpi { get; set; }
        bool SearchCaseSensitive { get; set; }
        Rectangle SliceBox { get; set; }
        bool IsBusy { get; }
        bool IsJpgBusy { get; }
        Dictionary<int, IPdfPage> Pages { get; }
        int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality, int waitProc);
        int ExportJpg(string fileName, int fromPage, int toPage, double renderDpi, int quality);
        int ExportJpg(string fileName, int quality);
        void CancelJpgExport();
        int ExportText(string fileName, int firstPage, int lastPage, bool physLayout, bool rawOrder);
        int ExportHtml(string fileName, int firstPage, int lastPage, IExportHtmlParams @params);
        int PerfomLinkAction(int linkPtr);
        bool LoadPdf(Stream stream);
        bool LoadPdf(string fileName);
        bool RenderPageThread(IntPtr hwndHandle, bool bForce);
        bool RenderPage(IntPtr handler, bool bForce, bool bEnableThread);
        bool RenderPage(IntPtr handler, bool bForce);
        bool RenderPage(IntPtr handler);
        bool DrawPageHdc(IntPtr hdc);
        void FitToWidth(IntPtr handler);
        void FitToHeight(IntPtr handler);
        void ZoomIn();
        void ZoomOut();
        void NextPage();
        void PreviousPage();
        ILinkDest FindDestination(string destName);

        int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc);

        int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord);

        int FindText(string sText, int iPage, PdfSearchOrder searchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll, bool bWholeDoc, bool bWholeWord, bool stopOnFirstPageResults);

        int FindFirst(string sText, PdfSearchOrder searchOrder, bool backward, bool bWholeWord);
        int FindNext(string sText);
        int FindPrevious(string sText);
        int PrintToFile(string fileName, int fromPage, int toPage);
        List<IPageLink> GetLinks(int iPage);
        PointF PointUserToDev(PointF point);
        PointF PointDevToUser(PointF point);
        void Dispose();
        event ExportJpgFinishedHandler ExportJpgFinished;
        event ExportJpgProgressHandler ExportJpgProgress;
        event RenderNotifyFinishedHandler RenderNotifyFinished;
        event RenderFinishedHandler RenderFinished;
        event PdfLoadBeginHandler PdfLoadBegin;
        event PdfLoadCompletedHandler PdfLoadCompeted;
    }
}