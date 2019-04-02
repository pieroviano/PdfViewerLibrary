using PDFViewer;
using System;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using ConfigurationLibrary.Arguments;

namespace PdfViewer
{
    static class Program
    { /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            var valueFromArguments = ArgumentGetter.Instance.GetValueFromArguments("Culture");
            Thread.CurrentThread.CurrentUICulture = new CultureInfo(valueFromArguments);
            Thread.CurrentThread.CurrentCulture = new CultureInfo(valueFromArguments);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run((Form)PdfViewerUtility.CreateMainForm());
        }
    }
}
