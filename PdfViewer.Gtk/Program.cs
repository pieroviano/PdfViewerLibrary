using System;
using System.IO;
using System.Windows.Forms;
using PdfViewerLibrary;

namespace PdfViewer
{
    /// <summary>
    /// Cross-platform (GTK 4) sample: opens the PDF viewer form, on the file given on the command line if any.
    /// Usage: PdfViewer.Gtk [file.pdf]
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string fileName = args.Length > 0 ? args[0] : null;
            if (fileName != null && !File.Exists(fileName))
            {
                Console.Error.WriteLine("File not found: " + fileName);
                return 1;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var pdfViewer = PdfViewerUtility.CreateMainForm();
            pdfViewer.Text = "PdfViewer (GTK)";
            var form = (Form)pdfViewer;
            if (fileName != null)
            {
                var fullPath = Path.GetFullPath(fileName);
                form.Shown += (sender, e) =>
                {
                    var result = false;
                    pdfViewer.LoadPdf(ref result, fullPath);
                };
            }

            Application.Run(form);
            return 0;
        }
    }
}
