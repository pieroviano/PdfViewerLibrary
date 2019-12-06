using System;
using System.Collections.Generic;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Internals
{
    public class PdfToTextUtilityInternal : IPdfToTextUtility
    {
        private string _output;

        public string[] RecognizeFiles(string[] fileNames)
        {
            var texts = new List<string>();
            foreach (var fileName in fileNames)
            {
                texts.Add(RecognizeFile(fileName));
            }

            return texts.ToArray();
        }

        public string RecognizeFile(string fileName)
        {
            string pdfViewerPageText;
            using (var pdfViewer = PdfViewerUtility.CreateMainForm())
            {
                pdfViewer.PdfFileName = fileName;
                pdfViewer.Load += PdfViewer_Load;
                pdfViewer.ShowDialog();
            }

            return _output;
        }

        private void PdfViewer_Load(object sender, EventArgs e)
        {
            var pdfViewer = (IPdfViewer)sender;
            var pdf = false;
            pdfViewer.PdfLoadCompeted += PdfViewer_PdfLoadCompeted;
            pdfViewer.LoadPdf(pdfViewer.PdfFileName, false, ref pdf);
        }

        private void PdfViewer_PdfLoadCompeted(object sender, EventArgs e)
        {
            var pdfViewer = (IPdfViewer)sender;
            _output = string.Join("\n", pdfViewer.PdfToText());
            pdfViewer.Close();
        }
    }
}