using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using PdfViewerLibrary.Platform;
using PdfViewerLibrary.Platform.Gtk;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The layer holds every page of a print job in memory before GTK prints the first one, so the viewer budgets the
    /// resolution of the page bitmaps of a job.
    /// </summary>
    public class PrintMemoryTests
    {
        private static PrinterSettings PrinterAt(int resolution)
        {
            var settings = new PrinterSettings();
            settings.DefaultPageSettings.PrinterResolution = new PrinterResolution { Kind = PrinterResolutionKind.Custom, X = resolution, Y = resolution };
            return settings;
        }

        [Theory]
        [InlineData(1, 300)]
        [InlineData(10, 300)]
        [InlineData(100, 120)]
        [InlineData(100000, 100)]
        public void GetPrintDpi_LowersTheResolutionOfALongDocumentWithinTheBudget(int pages, double expected)
        {
            var dpi = GtkPlatformServices.GetPrintDpi(PrinterAt(300), pages, 612, 792);

            Assert.Equal(expected, dpi, 0);
            if (dpi > GtkPlatformServices.MinBudgetDpi)
            {
                var bytes = pages * (612 / 72.0 * dpi) * (792 / 72.0 * dpi) * 4;
                Assert.True(bytes <= GtkPlatformServices.PrintMemoryBudget * 1.01, "the pages of the job exceed the budget");
            }
        }

        [Fact]
        public void GetPrintDpi_WithoutAPageSize_KeepsThePrinterResolution()
        {
            Assert.Equal(300, GtkPlatformServices.GetPrintDpi(PrinterAt(300), 500, 0, 0));
        }

        [Fact]
        public void Print_ALongDocument_StaysWithinTheMemoryBudget()
        {
            const int pages = 60;
            Ui.Run(() =>
            {
                var directory = Path.Combine(Path.GetTempPath(), "PdfViewerLibraryTests_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directory);
                try
                {
                    var source = Path.Combine(directory, "long.pdf");
                    File.WriteAllBytes(source, BuildPdf(pages));
                    var output = Path.Combine(directory, "printed.pdf");
                    using (var document = TestFiles.Open(source))
                    using (var owner = new Panel())
                    {
                        Assert.Equal(pages, document.PageCount);
                        var settings = PrinterAt(300);
                        settings.PrintToFile = true;
                        settings.PrintFileName = output;
                        var process = Process.GetCurrentProcess();
                        process.Refresh();
                        var before = process.PrivateMemorySize64;
                        long peak = before;
                        var done = false;
                        var sampler = new Thread(() =>
                        {
                            while (!Volatile.Read(ref done))
                            {
                                process.Refresh();
                                peak = Math.Max(peak, process.PrivateMemorySize64);
                                Thread.Sleep(20);
                            }
                        });
                        sampler.Start();
                        bool printed;
                        try
                        {
                            printed = PlatformServices.Current.Print(owner, document, settings);
                        }
                        finally
                        {
                            Volatile.Write(ref done, true);
                            sampler.Join();
                        }

                        Assert.True(printed);
                        var growth = peak - before;
                        Console.WriteLine("print of " + pages + " pages: private memory grew by " + growth / (1024 * 1024) + " MB");
                        // 60 Letter pages at 300 dpi would hold about 2 GB; the budget is 512 MB plus the engine and GTK overhead.
                        Assert.True(growth < 1280L * 1024 * 1024, "the print of " + pages + " pages grew the process by " + growth / (1024 * 1024) + " MB");
                    }

                    using (var printed = TestFiles.Open(output))
                    {
                        Assert.Equal(pages, printed.PageCount);
                    }
                }
                finally
                {
                    try
                    {
                        Directory.Delete(directory, true);
                    }
                    catch (IOException)
                    {
                    }
                }
            });
        }

        private static byte[] BuildPdf(int pages)
        {
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                null,
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
            };
            var kids = new StringBuilder();
            for (var i = 0; i < pages; i++)
            {
                var pageId = 4 + i * 2;
                kids.Append(pageId).Append(" 0 R ");
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents " + (pageId + 1) + " 0 R >>");
                var content = "BT /F1 24 Tf 72 700 Td (Page " + (i + 1) + ") Tj ET 0.2 0.4 0.8 rg 72 100 400 300 re f";
                objects.Add("<< /Length " + content.Length + " >>\nstream\n" + content + "\nendstream");
            }

            objects[1] = "<< /Type /Pages /Kids [" + kids + "] /Count " + pages + " >>";
            var pdf = new StringBuilder("%PDF-1.4\n");
            var offsets = new List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(pdf.Length);
                pdf.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xref = pdf.Length;
            pdf.Append("xref\n0 ").Append(objects.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var offset in offsets)
            {
                pdf.Append(offset.ToString("0000000000")).Append(" 00000 n \n");
            }

            pdf.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
            return Encoding.ASCII.GetBytes(pdf.ToString());
        }
    }
}
