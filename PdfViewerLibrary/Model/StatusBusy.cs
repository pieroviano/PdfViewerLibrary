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


        public StatusBusy(string statusText)
        {
            _oldStatus = PdfViewerControl.Instance.StatusLabel.Text;
            _oldCursor = PdfViewerControl.Instance.Cursor;

            PdfViewerControl.Instance.StatusLabel.Text = statusText;
            PdfViewerControl.Instance.Cursor = Cursors.WaitCursor;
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
                    PdfViewerControl.Instance.StatusLabel.Text = _oldStatus;
                    PdfViewerControl.Instance.Cursor = _oldCursor;
                }
            }

            _disposedValue = true;
        }
    }
}