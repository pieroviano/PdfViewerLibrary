using System;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using PdfViewerLibrary.Platform;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// A fact that runs only where the "Microsoft Print to PDF" printer is installed (Windows); elsewhere it is skipped with a reason.
    /// </summary>
    public sealed class MicrosoftPrintToPdfFactAttribute : FactAttribute
    {
        /// <summary>The name of the printer.</summary>
        public const string PrinterName = "Microsoft Print to PDF";

        /// <summary>Skips the test when the printer is not installed.</summary>
        public MicrosoftPrintToPdfFactAttribute()
        {
            if (!IsInstalled())
            {
                Skip = "The printer \"" + PrinterName + "\" is not installed (it is a Windows feature).";
            }
        }

        /// <summary>Whether the printer is installed.</summary>
        public static bool IsInstalled()
        {
            if (!OperatingSystem.IsWindows())
            {
                return false;
            }

            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Print\Printers\" + PrinterName))
            {
                return key != null;
            }
        }
    }

    /// <summary>
    /// End-to-end printing through the real "Microsoft Print to PDF" printer, to a file named in the print settings so that
    /// no "Save Print Output As" dialog opens.
    /// </summary>
    public class PrintToPdfPrinterTests
    {
        private static readonly TimeSpan PrintTimeout = TimeSpan.FromSeconds(60);

        /// <summary>Prints on a worker thread, so that a driver that prompts fails the test instead of hanging it.</summary>
        private static bool PrintWithTimeout(IPdfWrapper document, PrinterSettings settings)
        {
            var result = false;
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var owner = new Panel())
                    {
                        result = PlatformServices.Current.Print(owner, document, settings);
                    }
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(PrintTimeout),
                "Printing did not finish in " + PrintTimeout.TotalSeconds + " s: the driver is probably waiting for a dialog.");
            if (failure != null)
            {
                throw new Exception("Printing failed.", failure);
            }

            return result;
        }

        /// <summary>Prints the test document to the printer and checks the PDF it writes.</summary>
        [MicrosoftPrintToPdfFact]
        public void Print_ToMicrosoftPrintToPdf_WritesAPdfWithEveryPage()
        {
            using (var files = new TestFiles())
            using (var document = TestFiles.Open(files.PdfPath))
            {
                var output = files.PathFor("printed.pdf");
                var settings = new PrinterSettings
                {
                    PrinterName = MicrosoftPrintToPdfFactAttribute.PrinterName,
                    PrintToFile = true,
                    PrintFileName = output
                };
                Assert.True(settings.IsValid);

                var sent = PrintWithTimeout(document, settings);

                Assert.True(sent, "the document was not sent to the printer");
                Assert.True(File.Exists(output), "no output file: " + output);
                var bytes = File.ReadAllBytes(output);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
                using (var printed = TestFiles.Open(output))
                {
                    Assert.Equal(document.PageCount, printed.PageCount);
                    for (var i = 1; i <= document.PageCount; i++)
                    {
                        var source = document.Pages[i];
                        var page = printed.Pages[i];
                        // The driver prints on its paper (A4 or Letter), so compare the orientation, not the size.
                        Assert.Equal(source.Width > source.Height, page.Width > page.Height);
                    }
                }
            }
        }
    }
}
