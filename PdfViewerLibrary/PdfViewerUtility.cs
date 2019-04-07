using System.Windows.Forms;
using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary
{
    public static class PdfViewerUtility
    {
        public static IPdfViewer CreateMainForm()
        {
            var pdfViewer = new PdfViewer();
            pdfViewer.Width = 1280;
            pdfViewer.Height = 720;
            pdfViewer.StartPosition = FormStartPosition.CenterScreen;
            return pdfViewer;
        }
    }
}