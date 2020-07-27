using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Internals
{
    public class PdfToTextUtilityInternal : IPdfToTextUtility
    {
        private string _output;

        public string[] RecognizeFiles(string[] fileNames, int timeOut)
        {
            var texts = new List<string>();
            foreach (var fileName in fileNames)
            {
                texts.Add(RecognizeFile(fileName, timeOut));
            }

            return texts.ToArray();
        }

        public string RecognizeFile(string fileName)
        {
            return RecognizeFile(fileName, 0);
        }

        public string[] RecognizeFiles(string[] fileNames)
        {
            return RecognizeFiles(fileNames, 0);
        }

        public string RecognizeFile(string fileName, int timeOut)
        {
            var thread =
                new Task(() =>
                {
                    using (var pdfViewer = PdfViewerUtility.CreateMainForm(true))
                    {
                        pdfViewer.OpenVisible = false;
                        pdfViewer.PdfFileName = fileName;
                        pdfViewer.HandleAvailable += PdfViewer_Load;
                        Application.Run((Form) pdfViewer);
                    }
                });
            thread.Start();
            if (timeOut >= 0)
            {
                thread.Wait(timeOut);
            }
            else
            {
                thread.Wait();
            }

            return _output;
        }

        private void PdfViewer_Load(object sender, EventArgs e)
        {
            var pdfViewer = (IPdfViewer) sender;
            var pdf = false;
            pdfViewer.PdfLoadCompeted += PdfViewer_PdfLoadCompeted;
            pdfViewer.LoadPdf(pdfViewer.PdfFileName, false, ref pdf);
        }

        private void PdfViewer_PdfLoadCompeted(object sender, EventArgs e)
        {
            var pdfViewer = (IPdfViewer) sender;
            _output = string.Join("\n", pdfViewer.PdfToText());
            pdfViewer.Close();
        }
    }
}