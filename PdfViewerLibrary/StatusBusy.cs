using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
namespace PDFViewer
{
    class StatusBusy: IDisposable
    {
        private string _oldStatus;
//        private DevExpress.XtraBars.BarItemVisibility _oldWbStatus;
        private Cursor _oldCursor;

        

        public StatusBusy(string statusText)
        {
            _oldStatus = PdfViewer.Instance.StatusLabel.Text;
            //_oldWbStatus = FormMainProvider.WorkingBar.Visibility;
            _oldCursor = PdfViewer.Instance.Cursor;

            PdfViewer.Instance.StatusLabel.Text = statusText;
            //FormMainProvider.WorkingBar.Visibility = DevExpress.XtraBars.BarItemVisibility.Always;
            PdfViewer.Instance.Cursor = Cursors.WaitCursor;
            Application.DoEvents();
        }

        #region IDisposable
        // IDisposable
        private bool _disposedValue = false; // Evitar llamadas recursivas

        protected void Dispose(bool disposing)
        {
            if (!_disposedValue)
                if (disposing)
                {
                    PdfViewer.Instance.StatusLabel.Text = _oldStatus;
                    PdfViewer.Instance.Cursor = _oldCursor;
                    //FormMainProvider.WorkingBar.Visibility = _oldWbStatus;
                }
            _disposedValue = true;
        }

        public void Dispose()
        {
            //No cambiar este codigo, limpiar codigo en la funcion protected void Dispose(bool disposin)
            Dispose(true);
            GC.SuppressFinalize(this);
        }
        #endregion
    }
}
