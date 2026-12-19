using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ConfigurationLibrary.Arguments;
using PdfViewerLibrary;

namespace PdfViewer
{
    /// <summary>
    ///     Program class
    /// </summary>
    internal static class Program
    {
        /// <summary>
        ///     The main entry point for the application.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            // Optional first argument: the PDF to open.
            string fileName = args.Length > 0 && !args[0].StartsWith("-") ? args[0] : null;
            if (fileName != null && !File.Exists(fileName))
            {
                Console.Error.WriteLine("File not found: " + fileName);
                return 1;
            }

            var valueFromArguments = ArgumentGetter.Instance["Culture"];
            Thread.CurrentThread.CurrentUICulture = new CultureInfo(valueFromArguments);
            Thread.CurrentThread.CurrentCulture = new CultureInfo(valueFromArguments);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var pdfViewer = PdfViewerUtility.CreateMainForm();
            pdfViewer.Text = "Visualizzatore Pdf";
            var viewer = (Form) pdfViewer;
            if (fileName != null)
            {
                var fullPath = Path.GetFullPath(fileName);
                viewer.Shown += (sender, e) =>
                {
                    var result = false;
                    pdfViewer.LoadPdf(ref result, fullPath);
                };
            }

            Application.Run(viewer);
            return 0;
        }
    }
}