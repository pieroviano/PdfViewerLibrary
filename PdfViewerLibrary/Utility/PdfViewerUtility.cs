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
            return CreateMainForm(false);
        }

        /// <summary>
        /// Creates the main form.
        /// </summary>
        /// <param name="showHidden">if set to <c>true</c> [show hidden].</param>
        /// <returns></returns>
        public static IPdfViewer CreateMainForm(bool showHidden)
        {
            var pdfViewer = new PdfViewer(showHidden);
            pdfViewer.Width = 1280;
            pdfViewer.Height = 720;
            pdfViewer.StartPosition = FormStartPosition.CenterScreen;
            return pdfViewer;
        }
    }
}