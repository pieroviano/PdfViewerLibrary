using System;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Forms;

namespace PdfViewerLibrary.Model
{
    internal class StatusBusy : IDisposable
    {
        private readonly Cursor _oldCursor;
        private readonly string _oldStatus;

        private bool _disposedValue;
        private PdfViewerControl _pdfControl;


        public StatusBusy(PdfViewerControl pdfControl, string statusText)
        {
            _pdfControl = pdfControl;
            _oldStatus = _pdfControl.StatusLabel.Text;
            _oldCursor = _pdfControl.Cursor;

            _pdfControl.StatusLabel.Text = statusText;
            _pdfControl.Cursor = Cursors.WaitCursor;
            Application.DoEvents();
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected void Dispose(bool disposing)
        {
            if (!_disposedValue)
            {
                if (disposing)
                {
                    _pdfControl.StatusLabel.Text = _oldStatus;
                    _pdfControl.Cursor = _oldCursor;
                }
            }

            _disposedValue = true;
        }
    }
}