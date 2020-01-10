using System;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using ConfigurationLibrary.Arguments;
using PdfViewerLibrary.Utility;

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
        private static void Main()
        {
            var valueFromArguments = ArgumentGetter.Instance.GetValueFromArguments("Culture");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo(valueFromArguments);
            Thread.CurrentThread.CurrentCulture = new CultureInfo(valueFromArguments);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var pdfViewer = PdfViewerUtility.CreateMainForm();
            pdfViewer.Text = "Visualizzatore Pdf Cartabianca";
            var viewer = (Form) pdfViewer;
            Application.Run(viewer);
        }
    }
}