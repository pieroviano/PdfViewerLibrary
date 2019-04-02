using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PDFViewer
{
    public static class PdfViewerUtility
    {
       
        public static PdfViewer CreateMainForm()
        {
            return new PdfViewer();
        }
    }
}