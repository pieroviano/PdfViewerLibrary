using System;
using System.Windows.Forms;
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
            _oldStatus = PdfViewer.Instance.StatusLabel.Text;
            _oldCursor = PdfViewer.Instance.Cursor;

            PdfViewer.Instance.StatusLabel.Text = statusText;
            PdfViewer.Instance.Cursor = Cursors.WaitCursor;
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
                    PdfViewer.Instance.StatusLabel.Text = _oldStatus;
                    PdfViewer.Instance.Cursor = _oldCursor;
                }
            }

            _disposedValue = true;
        }
    }
}