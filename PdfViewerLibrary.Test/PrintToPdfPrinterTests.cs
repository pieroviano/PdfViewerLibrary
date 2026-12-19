using System;
using System.Drawing.Printing;
using System.IO;
using System.Runtime.InteropServices;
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
    public class MicrosoftPrintToPdfFactAttribute : FactAttribute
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
    /// On the GTK build a named file is the layer's print-to-file export (<c>PrintOperationAction.Export</c>); the named printer
    /// itself is covered by <c>Print_ThroughGtkToMicrosoftPrintToPdfByName_WritesAPdfWithEveryPage</c>.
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

#if GTK
        /// <summary>
        /// Prints through GTK to the printer by name (no file in the settings), so the layer runs a real print job on the
        /// driver. The driver's port (PORTPROMPT:) always asks for the output file in its "Save Print Output As" dialog;
        /// the test answers it like a user. A watchdog closes the dialog if it was not answered, so the test fails instead of hanging.
        /// </summary>
        [PrintByNameFact]
        public void Print_ThroughGtkToMicrosoftPrintToPdfByName_WritesAPdfWithEveryPage()
        {
            using (var files = new TestFiles())
            using (var document = TestFiles.Open(files.PdfPath))
            using (var stop = new CancellationTokenSource(TimeSpan.FromSeconds(40)))
            using (new System.Threading.Timer(_ => DriverDialog.CloseAll(), null, TimeSpan.FromSeconds(45), Timeout.InfiniteTimeSpan))
            {
                var output = files.PathFor("printed-by-name.pdf");
                var settings = new PrinterSettings { PrinterName = MicrosoftPrintToPdfFactAttribute.PrinterName };
                var answered = System.Threading.Tasks.Task.Run(() => DriverDialog.Answer(output, stop.Token));

                var sent = PrintWithTimeout(document, settings);

                Assert.True(sent, "the document was not sent to the printer");
                Assert.True(answered.Wait(5000) && answered.Result, "the driver's Save Print Output As dialog was not answered");
                Assert.True(File.Exists(output), "the PDF printer wrote no file: the printer name was not used");
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(File.ReadAllBytes(output), 0, 5));
                using (var printed = TestFiles.Open(output))
                {
                    Assert.Equal(document.PageCount, printed.PageCount);
                    for (var i = 1; i <= document.PageCount; i++)
                    {
                        Assert.Equal(document.Pages[i].Width > document.Pages[i].Height, printed.Pages[i].Width > printed.Pages[i].Height);
                    }
                }
            }
        }

        /// <summary>
        /// Runs where the PDF printer is installed and its dialog can be answered: an interactive session, not CI, and the
        /// PDF printer is not the default one (otherwise the test could not tell that the name was used).
        /// </summary>
        private sealed class PrintByNameFactAttribute : MicrosoftPrintToPdfFactAttribute
        {
            public PrintByNameFactAttribute()
            {
                if (Skip != null)
                {
                    return;
                }

                if (!Environment.UserInteractive)
                {
                    Skip = "The driver's Save Print Output As dialog needs an interactive session.";
                }
                else if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) ||
                         !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")))
                {
                    Skip = "The driver's Save Print Output As dialog needs a desktop user; not run on CI.";
                }
                else if (DriverDialog.DefaultPrinterIs(PrinterName))
                {
                    Skip = "\"" + PrinterName + "\" is the default printer, so the test could not tell that the name was used.";
                }
            }
        }

        /// <summary>
        /// The driver's file dialog: a common dialog (class #32770) of this process with a Save button (id 1) and an Edit
        /// child. Its title is localized, so it is not used.
        /// </summary>
        private static class DriverDialog
        {
            private const uint WM_CLOSE = 0x0010;
            private const uint WM_SETTEXT = 0x000C;
            private const uint BM_CLICK = 0x00F5;

            private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);

            public static bool DefaultPrinterIs(string name)
            {
                // "Device" is "name,winspool,port".
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Windows"))
                {
                    var device = key?.GetValue("Device") as string;
                    return device != null && device.StartsWith(name + ",", StringComparison.OrdinalIgnoreCase);
                }
            }

            public static bool Answer(string path, CancellationToken token)
            {
                while (!token.IsCancellationRequested)
                {
                    var dialog = Find();
                    if (dialog != IntPtr.Zero)
                    {
                        var edit = IntPtr.Zero;
                        EnumChildWindows(dialog, (child, _) =>
                        {
                            if (ClassName(child) == "Edit" && IsWindowVisible(child))
                            {
                                edit = child;
                                return false;
                            }

                            return true;
                        }, IntPtr.Zero);
                        var save = GetDlgItem(dialog, 1);
                        if (edit != IntPtr.Zero && save != IntPtr.Zero)
                        {
                            SendMessage(edit, WM_SETTEXT, IntPtr.Zero, path);
                            SendMessage(save, BM_CLICK, IntPtr.Zero, null);
                            return true;
                        }
                    }

                    Thread.Sleep(100);
                }

                return false;
            }

            public static void CloseAll()
            {
                for (var dialog = Find(); dialog != IntPtr.Zero; dialog = Find())
                {
                    SendMessage(dialog, WM_CLOSE, IntPtr.Zero, null);
                    Thread.Sleep(200);
                    if (IsWindowVisible(dialog))
                    {
                        break;
                    }
                }
            }

            private static IntPtr Find()
            {
                var pid = (uint) Environment.ProcessId;
                var found = IntPtr.Zero;
                EnumWindows((hwnd, _) =>
                {
                    uint owner;
                    GetWindowThreadProcessId(hwnd, out owner);
                    if (owner == pid && IsWindowVisible(hwnd) && ClassName(hwnd) == "#32770" && GetDlgItem(hwnd, 1) != IntPtr.Zero)
                    {
                        found = hwnd;
                        return false;
                    }

                    return true;
                }, IntPtr.Zero);
                return found;
            }

            private static string ClassName(IntPtr hwnd)
            {
                var text = new StringBuilder(256);
                GetClassName(hwnd, text, text.Capacity);
                return text.ToString();
            }

            [DllImport("user32.dll")]
            private static extern bool EnumWindows(EnumProc callback, IntPtr lParam);

            [DllImport("user32.dll")]
            private static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr lParam);

            [DllImport("user32.dll")]
            private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

            [DllImport("user32.dll")]
            private static extern bool IsWindowVisible(IntPtr hwnd);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);

            [DllImport("user32.dll")]
            private static extern IntPtr GetDlgItem(IntPtr hwnd, int id);

            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, string lParam);
        }
#endif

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
