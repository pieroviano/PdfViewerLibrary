using System;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PdfViewerLibrary.UserActivityMonitor;

namespace PdfViewerLibrary.Platform.Windows
{
    /// <summary>
    /// <see cref="IPlatformServices" /> for Windows: low level mouse hooks, <c>GetForegroundWindow</c>, GDI and the
    /// spooler of <c>winspool.drv</c>.
    /// </summary>
    internal sealed class WindowsPlatformServices : IPlatformServices
    {
        [DllImport("user32.dll")]
        private static extern int GetForegroundWindow();

        private readonly RubberFrameOverlay _overlay = new RubberFrameOverlay();

        /// <inheritdoc />
        public bool SupportsWindowHandles
        {
            get { return Environment.OSVersion.Platform == PlatformID.Win32NT; }
        }

        /// <inheritdoc />
        public IntPtr Hinstance
        {
            get { return HookManager.Hinstance; }
            set { HookManager.Hinstance = value; }
        }

        /// <inheritdoc />
        public Assembly EntryAssembly
        {
            get { return HookManager.EntryAssembly; }
            set { HookManager.EntryAssembly = value; }
        }

        /// <inheritdoc />
        public void SubscribeMouseEvents(Control owner, MouseEventHandler mouseDown, MouseEventHandler mouseUp, MouseEventHandler mouseMove)
        {
            HookManager.MouseDown += mouseDown;
            HookManager.MouseUp += mouseUp;
            HookManager.MouseMove += mouseMove;
        }

        /// <inheritdoc />
        public void UnsubscribeMouseEvents(Control owner, MouseEventHandler mouseDown, MouseEventHandler mouseUp, MouseEventHandler mouseMove)
        {
            HookManager.MouseDown -= mouseDown;
            HookManager.MouseUp -= mouseUp;
            HookManager.MouseMove -= mouseMove;
        }

        /// <inheritdoc />
        public bool IsActive(Control control)
        {
            return GetForegroundWindow() == control.Handle.ToInt32();
        }

        /// <inheritdoc />
        public void DrawRubberLine(Control control, Color color, Point start, Point end)
        {
            _overlay.Set(control, color, start, end);
        }

        /// <inheritdoc />
        public void PaintOverlay(Control control, Graphics graphics)
        {
            _overlay.Paint(control, graphics);
        }

        /// <inheritdoc />
        public void EndRubberLine(Control control)
        {
            _overlay.Clear(control);
        }

        /// <inheritdoc />
        public bool Print(Control owner, IPdfWrapper document, PrinterSettings settings)
        {
            if (UsesGdiPrinting(settings))
            {
                return PrintWithGdi(document, settings);
            }

            var fileName = Path.GetTempPath() + Guid.NewGuid() + ".ps";
            try
            {
                document.PrintToFile(fileName, 1, document.PageCount);
                return RawPrinterHelper.SendFileToPrinter(settings.PrinterName, fileName);
            }
            finally
            {
                try
                {
                    File.Delete(fileName);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        /// <summary>
        /// The raw PostScript path suits PostScript printers only: GDI/XPS drivers (the "Microsoft Print to PDF" and "Microsoft XPS
        /// Document Writer" printers, most consumer printers) silently discard it. So GDI is the default and the raw path is kept
        /// for drivers that accept PostScript passthrough. A file named in the settings is an output of the GDI job
        /// (<c>lpszOutput</c>), so it always goes through <see cref="PrintDocument" />.
        /// </summary>
        internal static bool UsesGdiPrinting(PrinterSettings settings)
        {
            return UsesGdiPrinting(settings, SupportsPostScriptPassthrough);
        }

        /// <summary>Decides the print path; <paramref name="supportsPostScript" /> tells whether a printer accepts raw PostScript.</summary>
        internal static bool UsesGdiPrinting(PrinterSettings settings, Func<string, bool> supportsPostScript)
        {
            if (settings == null)
            {
                return false;
            }

            if (settings.PrintToFile && !string.IsNullOrEmpty(settings.PrintFileName))
            {
                return true;
            }

            if (string.IsNullOrEmpty(settings.PrinterName))
            {
                return false;
            }

            return !supportsPostScript(settings.PrinterName);
        }

        private const int QueryEscapeSupport = 8;
        private const int PostScriptPassthrough = 4115;

        [DllImport("gdi32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CreateDC(string driver, string device, string output, IntPtr initData);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int ExtEscape(IntPtr hdc, int escape, int inputSize, ref int input, int outputSize, IntPtr output);

        /// <summary>Whether the driver of the printer supports the <c>POSTSCRIPT_PASSTHROUGH</c> escape. False when it cannot be determined.</summary>
        private static bool SupportsPostScriptPassthrough(string printerName)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                return false;
            }

            IntPtr hdc;
            try
            {
                hdc = CreateDC("WINSPOOL", printerName, null, IntPtr.Zero);
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }

            if (hdc == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                var code = PostScriptPassthrough;
                return ExtEscape(hdc, QueryEscapeSupport, sizeof(int), ref code, 0, IntPtr.Zero) > 0;
            }
            finally
            {
                DeleteDC(hdc);
            }
        }

        private const double PrintUnitsPerInch = 100;
        private const double MinPrintDpi = 150;
        private const double MaxPrintDpi = 300;

        private static bool PrintWithGdi(IPdfWrapper document, PrinterSettings settings)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            var pageCount = document.PageCount;
            if (pageCount < 1)
            {
                return false;
            }

            var dpi = 300.0;
            try
            {
                var resolution = settings.DefaultPageSettings.PrinterResolution;
                if (resolution != null && resolution.X > 0)
                {
                    dpi = Math.Min(MaxPrintDpi, Math.Max(MinPrintDpi, resolution.X));
                }
            }
            catch (InvalidPrinterException)
            {
            }

            var page = 1;
            var queried = 1;
            using (var printDocument = new PrintDocument())
            {
                printDocument.PrinterSettings = settings;
                printDocument.QueryPageSettings += (sender, e) =>
                {
                    IPdfPage queryPage;
                    if (document.Pages.TryGetValue(queried, out queryPage))
                    {
                        e.PageSettings.Landscape = queryPage.Width > queryPage.Height;
                    }

                    queried++;
                };
                printDocument.PrintPage += (sender, e) =>
                {
                    PrintPage(document, page, dpi, e);
                    page++;
                    e.HasMorePages = page <= pageCount;
                };
                printDocument.Print();
            }

            return true;
        }

        private static void PrintPage(IPdfWrapper document, int pageNumber, double dpi, PrintPageEventArgs e)
        {
            IPdfPage pdfPage;
            if (!document.Pages.TryGetValue(pageNumber, out pdfPage))
            {
                return;
            }

            using (var bitmap = pdfPage.GetBitmap(dpi))
            {
                if (bitmap == null)
                {
                    return;
                }

                // The page at its physical size at the page origin, shrunk to fit the paper only when larger.
                var w = (int)Math.Round(pdfPage.Width * PrintUnitsPerInch / 72);
                var h = (int)Math.Round(pdfPage.Height * PrintUnitsPerInch / 72);
                var x = (int)Math.Round(-e.PageSettings.HardMarginX);
                var y = (int)Math.Round(-e.PageSettings.HardMarginY);
                var bounds = e.PageBounds;
                if (w > 0 && h > 0 && bounds.Width > 0 && bounds.Height > 0 && (w > bounds.Width || h > bounds.Height))
                {
                    var scale = Math.Min((double)bounds.Width / w, (double)bounds.Height / h);
                    w = Math.Max(1, (int)Math.Round(w * scale));
                    h = Math.Max(1, (int)Math.Round(h * scale));
                }

                e.Graphics.DrawImage(bitmap, new Rectangle(x, y, w, h));
            }
        }

        /// <inheritdoc />
        public void MaskPassword(TextBox box)
        {
            box.UseSystemPasswordChar = true;
        }

        /// <inheritdoc />
        public void AcceptReturnInMultiline(TextBox box)
        {
            box.AcceptsReturn = true;
        }

        /// <inheritdoc />
        public void SubscribeSelectionCommitted(ComboBox combo, EventHandler handler)
        {
            combo.SelectionChangeCommitted += handler;
        }

        /// <inheritdoc />
        public bool IsDroppedDown(ComboBox combo)
        {
            return combo.DroppedDown;
        }

        /// <inheritdoc />
        public Control GetResizeSource(Control viewer, Control pageView)
        {
            return viewer;
        }

        /// <inheritdoc />
        public bool CanShowFormsOnWorkerThreads
        {
            get { return true; }
        }

        /// <inheritdoc />
        public void DrawImageSection(Graphics graphics, Image image, Rectangle destination, Rectangle source)
        {
            graphics.DrawImage(image, destination, source, GraphicsUnit.Pixel);
        }
    }
}
