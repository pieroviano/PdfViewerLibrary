using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PDFViewer
{
    public static class PdfViewerUtility
    {
       
        public static frmPDFViewer CreateMainForm()
        {
            return new frmPDFViewer();
        }
    }
}