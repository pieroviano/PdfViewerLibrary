using PDFViewer.Interfaces;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PDFViewer
{
    public static class PdfViewerUtility
    {
       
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