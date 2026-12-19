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
    /// no "Save Print Output As" dialog opens. It covers <c>IPlatformServices.Print</c>, not the toolbar: the toolbar saves
    /// the PostScript itself for "Print to file", so the PrintToFile branch is reachable only through the API.
    /// On the GTK build the test exercises the layer's print-to-file export (<c>PrintOperationAction.Export</c> to the file name):
    /// the layer ignores <c>PrinterName</c>, so no named printer is reached (gap of Gtk4.Windows.Forms: map the name to the
    /// GtkPrintSettings "printer" and run <c>PrintOperationAction.Print</c>).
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
                        Assert.Equal(source.Width > source.Height, page.Width > page.Height);
#if !GTK
                        // The driver prints on its paper, rotated for a landscape page (engine page sizes are in 1/100 mm, paper sizes in 1/100 inch).
                        var paper = settings.DefaultPageSettings.PaperSize;
                        var paperWidth = paper.Width * 2.54;
                        var paperHeight = paper.Height * 2.54;
                        var expectedWidth = page.Width > page.Height ? paperHeight : paperWidth;
                        var expectedHeight = page.Width > page.Height ? paperWidth : paperHeight;
                        Assert.InRange(page.Width, expectedWidth * 0.99 - 2, expectedWidth * 1.01 + 2);
                        Assert.InRange(page.Height, expectedHeight * 0.99 - 2, expectedHeight * 1.01 + 2);
#endif
                    }
                }
            }
        }

#if !GTK
        /// <summary>A file named in the settings is a GDI job, whatever the printer.</summary>
        [Fact]
        public void UsesGdiPrinting_WithAFileName_IsTrueEvenForAPostScriptPrinter()
        {
            var settings = new PrinterSettings { PrinterName = "PS", PrintToFile = true, PrintFileName = "x.pdf" };
            Assert.True(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(settings, name => true));
        }

        /// <summary>PrintToFile without a file name is decided by the driver.</summary>
        [Fact]
        public void UsesGdiPrinting_PrintToFileWithoutAName_FollowsTheDriver()
        {
            var settings = new PrinterSettings { PrinterName = "P", PrintToFile = true };
            Assert.False(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(settings, name => true));
            Assert.True(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(settings, name => false));
        }

        /// <summary>The decision does not depend on the printer's display name.</summary>
        [Fact]
        public void UsesGdiPrinting_DoesNotDependOnTheName()
        {
            var renamed = new PrinterSettings { PrinterName = "PDF" };
            var microsoft = new PrinterSettings { PrinterName = "Microsoft Print to PDF" };
            Assert.True(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(renamed, name => false));
            Assert.False(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(microsoft, name => true));
        }

        /// <summary>No settings or no printer name keeps the raw path, as before.</summary>
        [Fact]
        public void UsesGdiPrinting_NullSettingsOrNoPrinter_IsFalse()
        {
            Assert.False(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(null, name => false));
            Assert.False(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(new PrinterSettings { PrinterName = "" }, name => false));
        }

        /// <summary>The real printer has a GDI driver, so it takes the GDI path.</summary>
        [MicrosoftPrintToPdfFact]
        public void UsesGdiPrinting_MicrosoftPrintToPdf_IsTrue()
        {
            var settings = new PrinterSettings { PrinterName = MicrosoftPrintToPdfFactAttribute.PrinterName };
            Assert.True(Platform.Windows.WindowsPlatformServices.UsesGdiPrinting(settings));
        }
#endif
    }
}
