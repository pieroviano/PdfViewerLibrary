using System;
using System.Threading;
using System.Windows.Forms;
using CoreLibrary.Logging;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Internals
{
    internal class PdfTryLoader
    {
        public AutoResetEvent AutoEvent { get; } = new AutoResetEvent(false);
        public bool TryLoadPdfOk { get; private set; }

        public void TryLoadPdf(string pdfFileName)
        {
            IPdfWrapper pdfDoc = new PdfWrapperCreator().GetPdfWrapper();
            try
            {
                Control control = new Control();

                pdfDoc.LoadPdf(pdfFileName);
                pdfDoc.RenderPage(control.Handle);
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