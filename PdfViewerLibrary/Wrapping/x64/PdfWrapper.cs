using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Delegates;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;
using PDFLibNet32;
using ExportJpgFinishedHandler = PdfViewerLibrary.Delegates.ExportJpgFinishedHandler;
using ExportJpgProgressHandler = PdfViewerLibrary.Delegates.ExportJpgProgressHandler;
using RenderFinishedHandler = PdfViewerLibrary.Delegates.RenderFinishedHandler;
using RenderNotifyFinishedHandler = PdfViewerLibrary.Delegates.RenderNotifyFinishedHandler;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class PdfWrapper : IPdfWrapper
    {
        private readonly PDFWrapper _item;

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

        public void Dispose()
        {
            _item.Dispose();
        }

        public event ExportJpgFinishedHandler ExportJpgFinished;
        public event ExportJpgProgressHandler ExportJpgProgress;
        public event RenderNotifyFinishedHandler RenderNotifyFinished;
        public event RenderFinishedHandler RenderFinished;
        public event PdfLoadBeginHandler PdfLoadBegin;
        public event PdfLoadCompletedHandler PdfLoadCompeted;

        public string OwnerPassword
        {
            set => _item.OwnerPassword = value;
        }

        public string UserPassword
        {
            set => _item.UserPassword = value;
        }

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

        public Rectangle ClientBounds
        {
            get => _item.ClientBounds;
            set => _item.ClientBounds = value;
        }

        public int CurrentPage
        {
            get => _item.CurrentPage;
            set => _item.CurrentPage = value;
        }

        public int PageCount => _item.PageCount;

        public int CurrentY
        {
            get => _item.CurrentY;
            set => _item.CurrentY = value;
        }

        public int CurrentX
        {
            get => _item.CurrentX;
            set => _item.CurrentX = value;
        }

        public int PageHeight => _item.PageHeight;
        public int PageWidth => _item.PageWidth;

        public double Zoom
        {
            get => _item.Zoom;
            set => _item.Zoom = value;
        }

        public DateTime LastModifiedDate => _item.LastModifiedDate;
        public DateTime CreationDate => _item.CreationDate;
        public string Producer => _item.Producer;
        public string Creator => _item.Creator;
        public string Keywords => _item.Keywords;
        public string Subject => _item.Subject;
        public string Title => _item.Title;
        public string Author => _item.Author;

        public double RenderDpi
        {
            get => _item.RenderDPI;
            set => _item.RenderDPI = value;
        }

        public bool SearchCaseSensitive
        {
            get => _item.SearchCaseSensitive;
            set => _item.SearchCaseSensitive = value;
        }

        public Rectangle SliceBox
        {
            get => _item.SliceBox;
            set => _item.SliceBox = value;
        }

        public bool IsBusy => _item.IsBusy;
        public bool IsJpgBusy => _item.IsJpgBusy;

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

        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDPI, int quality, int waitProc)
        {
            return _item.ExportJpg(fileName, fromPage, toPage, renderDPI, quality, waitProc);
        }

        public int ExportJpg(string fileName, int fromPage, int toPage, double renderDPI, int quality)
        {
            return _item.ExportJpg(fileName, fromPage, toPage, renderDPI, quality);
        }

        public int ExportJpg(string fileName, int quality)
        {
            return _item.ExportJpg(fileName, quality);
        }

        public void CancelJpgExport()
        {
            _item.CancelJpgExport();
        }

        public int ExportText(string fileName, int firstPage, int lastPage, bool physLayout, bool rawOrder)
        {
            return _item.ExportText(fileName, firstPage, lastPage, physLayout, rawOrder);
        }

        public int ExportHtml(string fileName, int firstPage, int lastPage, IExportHtmlParams @params)
        {
            return _item.ExportHtml(fileName, firstPage, lastPage, ((ExportHtmlParams) @params).Item);
        }

        public int PerfomLinkAction(int linkPtr)
        {
            return _item.PerfomLinkAction(linkPtr);
        }

        public bool LoadPdf(Stream stream)
        {
            return _item.LoadPDF(stream);
        }

        public bool LoadPdf(string fileName)
        {
            return _item.LoadPDF(fileName);
        }

        public bool RenderPageThread(IntPtr hwndHandle, bool bForce)
        {
            return _item.RenderPageThread(hwndHandle, bForce);
        }

        public bool RenderPage(IntPtr handler, bool bForce, bool bEnableThread)
        {
            return _item.RenderPage(handler, bForce, bEnableThread);
        }

        public bool RenderPage(IntPtr handler, bool bForce)
        {
            return _item.RenderPage(handler, bForce);
        }

        public bool RenderPage(IntPtr handler)
        {
            return _item.RenderPage(handler);
        }

        public bool DrawPageHdc(IntPtr hdc)
        {
            return _item.DrawPageHDC(hdc);
        }

        public void FitToWidth(IntPtr handler)
        {
            _item.FitToWidth(handler);
        }

        public void FitToHeight(IntPtr handler)
        {
            _item.FitToHeight(handler);
        }

        public void ZoomIn()
        {
            _item.ZoomIN();
        }

        public void ZoomOut()
        {
            _item.ZoomOut();
        }

        public void NextPage()
        {
            _item.NextPage();
        }

        public void PreviousPage()
        {
            _item.PreviousPage();
        }

        public ILinkDest FindDestination(string destName)
        {
            return new LinkDest(_item.FindDestination(destName));
        }

        public int FindText(string sText, int iPage, PdfSearchOrder SearchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll,
            bool bWholeDoc)
        {
            return _item.FindText(sText, iPage, (PDFSearchOrder) (int) SearchOrder, bCaseSensitive, bBackward, bMarkAll,
                bWholeDoc);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder SearchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll,
            bool bWholeDoc, bool bWholeWord)
        {
            return _item.FindText(sText, iPage, (PDFSearchOrder) (int) SearchOrder, bCaseSensitive, bBackward, bMarkAll,
                bWholeDoc, bWholeWord);
        }

        public int FindText(string sText, int iPage, PdfSearchOrder SearchOrder, bool bCaseSensitive, bool bBackward,
            bool bMarkAll,
            bool bWholeDoc, bool bWholeWord, bool stopOnFirstPageResults)
        {
            return _item.FindText(sText, iPage, (PDFSearchOrder) (int) SearchOrder, bCaseSensitive, bBackward, bMarkAll,
                bWholeDoc, bWholeWord, stopOnFirstPageResults);
        }

        public int FindFirst(string sText, PdfSearchOrder SearchOrder, bool Backward, bool bWholeWord)
        {
            return _item.FindFirst(sText, (PDFSearchOrder) (int) SearchOrder, Backward, bWholeWord);
        }

        public int FindNext(string sText)
        {
            return _item.FindNext(sText);
        }

        public int FindPrevious(string sText)
        {
            return _item.FindPrevious(sText);
        }

        public int PrintToFile(string fileName, int fromPage, int toPage)
        {
            return _item.PrintToFile(fileName, fromPage, toPage);
        }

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

        public PointF PointUserToDev(PointF point)
        {
            return _item.PointUserToDev(point);
        }

        public PointF PointDevToUser(PointF point)
        {
            return _item.PointDevToUser(point);
        }

        private void PdfWrapper_PDFLoadCompeted()
        {
            PdfLoadCompeted?.Invoke();
        }

        private void PdfWrapper_PDFLoadBegin()
        {
            PdfLoadBegin?.Invoke();
        }

        private void PdfWrapper_RenderFinished()
        {
            RenderFinished?.Invoke();
        }

        private void PdfWrapper_RenderNotifyFinished(int page, bool bSuccesss)
        {
            RenderNotifyFinished?.Invoke(page, bSuccesss);
        }

        private bool PdfWrapper_ExportJpgProgress(int pageCount, int currentPage)
        {
            return ExportJpgProgress?.Invoke(pageCount, currentPage) ?? false;
        }

        private void PdfWrapper_ExportJpgFinished()
        {
            ExportJpgFinished?.Invoke();
        }
    }
}