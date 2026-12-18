using System;
using System.Threading;
using CoreLibrary.Logging;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class PdfTryLoader.
    /// </summary>
    internal class PdfTryLoader
    {
        /// <summary>
        /// Gets the automatic event.
        /// </summary>
        /// <value>The automatic event.</value>
        public AutoResetEvent AutoEvent { get; } = new AutoResetEvent(false);
        /// <summary>
        /// Gets a value indicating whether [try load PDF ok].
        /// </summary>
        /// <value><c>true</c> if [try load PDF ok]; otherwise, <c>false</c>.</value>
        public bool TryLoadPdfOk { get; private set; }

        /// <summary>
        /// Tries the load PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        public void TryLoadPdf(string pdfFileName)
        {
            IPdfWrapper pdfDoc = new PdfWrapperCreator().GetPdfWrapper();
            try
            {
                pdfDoc.LoadPdf(pdfFileName);
                pdfDoc.Portable().RenderPage(false, false);
                TryLoadPdfOk = true;
                AutoEvent.Set();
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Error(ex.Message);
            }
            finally
            {
                pdfDoc.Dispose();
            }


        }
    }
}