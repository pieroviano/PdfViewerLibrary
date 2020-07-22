using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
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
            var thread =
                new Thread(() =>
                {
                    using (var pdfViewer = PdfViewerUtility.CreateMainForm(true))
                    {
                        pdfViewer.OpenVisible = false;
                        pdfViewer.PdfFileName = fileName;
                        pdfViewer.HandleAvailable += PdfViewer_Load;
                        Application.Run((Form)pdfViewer);
                    }
                });
            thread.Start();
            thread.Join();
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