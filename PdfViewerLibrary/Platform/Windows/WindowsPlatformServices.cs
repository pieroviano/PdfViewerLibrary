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
