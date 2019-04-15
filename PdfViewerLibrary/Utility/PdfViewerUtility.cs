using System.Windows.Forms;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    ///     PdfViewerUtility class
    /// </summary>
    public static class PdfViewerUtility
    {
        /// <summary>
        ///     Creates the main form.
        /// </summary>
        /// <returns></returns>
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