using PDFViewer;
using System;
using System.Windows.Forms;

namespace PdfViewer
{
    static class Program
    { /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(PdfViewerUtility.CreateMainForm());
        }
    }
}
