using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;

namespace PdfViewerLibrary.Platform.Gtk
{
    /// <summary>
    /// <see cref="IPlatformServices" /> for the GTK build: no window handles, no global hooks (the mouse events of the page
    /// viewer are used instead), the rubber band is an overlay of the page viewer paint, and printing goes through
    /// <see cref="PrintDocument" />.
    /// </summary>
    internal sealed class GtkPlatformServices : IPlatformServices
    {
        private const double MinPrintDpi = 150;
        private const double MaxPrintDpi = 300;
        private const double DefaultPrintDpi = 300;

        /// <summary>
        /// The layer records every page of a print job (a Cairo snapshot of the bitmap each page draws) before GTK prints the
        /// first one, so a job holds all of its page bitmaps at once. The resolution is lowered, down to
        /// <see cref="MinBudgetDpi" />, until they fit in this many bytes.
        /// </summary>
        internal const long PrintMemoryBudget = 512L * 1024 * 1024;

        internal const double MinBudgetDpi = 100;

        private readonly object _lock = new object();
        private readonly List<MouseSubscription> _subscriptions = new List<MouseSubscription>();
        private readonly ConditionalWeakTable<Control, RubberLine> _lines = new ConditionalWeakTable<Control, RubberLine>();
        private readonly ConditionalWeakTable<ComboBox, StrongBox<bool>> _droppedDown = new ConditionalWeakTable<ComboBox, StrongBox<bool>>();

        /// <inheritdoc />
        public bool SupportsWindowHandles => false;

        /// <inheritdoc />
        public IntPtr Hinstance { get; set; }

        /// <inheritdoc />
        public Assembly EntryAssembly { get; set; }

        /// <inheritdoc />
        public void SubscribeMouseEvents(Control owner, MouseEventHandler mouseDown, MouseEventHandler mouseUp, MouseEventHandler mouseMove)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            lock (_lock)
            {
                foreach (var viewer in FindViewers(owner))
                {
                    if (_subscriptions.Exists(s => s.Matches(viewer, mouseDown, mouseUp, mouseMove)))
                    {
                        continue;
                    }

                    var subscription = new MouseSubscription(viewer, mouseDown, mouseUp, mouseMove);
                    _subscriptions.Add(subscription);
                    subscription.Attach();
                }
            }
        }

        /// <inheritdoc />
        public void UnsubscribeMouseEvents(Control owner, MouseEventHandler mouseDown, MouseEventHandler mouseUp, MouseEventHandler mouseMove)
        {
            lock (_lock)
            {
                for (var i = _subscriptions.Count - 1; i >= 0; i--)
                {
                    var subscription = _subscriptions[i];
                    if (subscription.Handlers(mouseDown, mouseUp, mouseMove) && (owner == null || subscription.IsWithin(owner)))
                    {
                        subscription.Detach();
                        _subscriptions.RemoveAt(i);
                    }
                }
            }
        }

        /// <inheritdoc />
        public bool IsActive(Control control)
        {
            if (control == null)
            {
                return false;
            }

            var form = control.FindForm();
            return control.ContainsFocus || (form != null && ReferenceEquals(Form.ActiveForm, form));
        }

        /// <inheritdoc />
        public void DrawRubberLine(Control control, Color color, Point start, Point end)
        {
            _lines.Remove(control);
            _lines.Add(control, new RubberLine(color, start, end));
            control.Invalidate();
        }

        /// <inheritdoc />
        public void PaintOverlay(Control control, Graphics graphics)
        {
            RubberLine line;
            if (_lines.TryGetValue(control, out line))
            {
                using (var pen = new Pen(line.Color, 2))
                {
                    graphics.DrawLine(pen, line.Start, line.End);
                }
            }
        }

        /// <inheritdoc />
        public void EndRubberLine(Control control)
        {
            RubberLine line;
            if (_lines.TryGetValue(control, out line))
            {
                _lines.Remove(control);
                control.Invalidate();
            }
        }

        /// <inheritdoc />
        public bool Print(Control owner, IPdfWrapper document, PrinterSettings settings)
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

            double firstWidth = 0, firstHeight = 0;
            IPdfPage first;
            if (document.Pages.TryGetValue(1, out first))
            {
                firstWidth = first.Width;
                firstHeight = first.Height;
            }

            var dpi = GetPrintDpi(settings, pageCount, firstWidth, firstHeight);
            var page = 1;
            var queried = 1;
            using (var printDocument = new PrintDocument())
            {
                if (settings != null)
                {
                    printDocument.PrinterSettings = settings;
                }

                printDocument.QueryPageSettings += (sender, e) =>
                {
                    IPdfPage queryPage;
                    if (document.Pages.TryGetValue(queried, out queryPage))
                    {
                        e.PageSettings.Landscape = IsLandscape(queryPage.Width, queryPage.Height);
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

        /// <inheritdoc />
        public void MaskPassword(TextBox box)
        {
            box.PasswordChar = '\u25CF';
        }

        /// <inheritdoc />
        public void AcceptReturnInMultiline(TextBox box)
        {
            // GTK's multi-line text view always takes Enter.
        }

        /// <inheritdoc />
        public void SubscribeSelectionCommitted(ComboBox combo, EventHandler handler)
        {
            var state = _droppedDown.GetValue(combo, c => new StrongBox<bool>());
            // The GTK layer has no SelectionChangeCommitted: the handler is attached after the initial selection, so
            // SelectedIndexChanged only reports the user's choices; DroppedDown is tracked through the drop-down events.
            combo.DropDown += (s, e) => state.Value = true;
            combo.DropDownClosed += (s, e) => state.Value = false;
            combo.SelectedIndexChanged += handler;
        }

        /// <inheritdoc />
        public bool IsDroppedDown(ComboBox combo)
        {
            StrongBox<bool> state;
            return _droppedDown.TryGetValue(combo, out state) && state.Value;
        }

        /// <inheritdoc />
        public Control GetResizeSource(Control viewer, Control pageView)
        {
            // GTK allocates nested controls over several frames, so the viewer's own Resize can be raised
            // before the page view has its new size; the page view's Resize is the one that carries it.
            return pageView;
        }

        /// <inheritdoc />
        public bool CanShowFormsOnWorkerThreads => false;

        /// <inheritdoc />
        public void DrawImageSection(Graphics graphics, Image image, Rectangle destination, Rectangle source)
        {
            // Paint only the visible slice of the page: the GTK graphics has no device clip that discards the rest.
            var visible = Rectangle.Intersect(destination, Rectangle.Truncate(graphics.VisibleClipBounds));
            if (visible.IsEmpty)
            {
                return;
            }

            source = new Rectangle(source.X + visible.X - destination.X, source.Y + visible.Y - destination.Y, visible.Width, visible.Height);
            graphics.DrawImage(image, visible, source, GraphicsUnit.Pixel);
        }

        /// <summary>The resolution the engine renders the pages at: the printer's, kept within a range that is both sharp and affordable.</summary>
        internal static double GetPrintDpi(PrinterSettings settings)
        {
            return GetPrintDpi(settings, 1, 0, 0);
        }

        /// <summary>
        /// As <see cref="GetPrintDpi(PrinterSettings)" />, lowered so that <paramref name="pageCount" /> pages of the given size
        /// in points (estimated from the first page), at 4 bytes per pixel, fit in <see cref="PrintMemoryBudget" />; never below
        /// <see cref="MinBudgetDpi" />.
        /// </summary>
        internal static double GetPrintDpi(PrinterSettings settings, int pageCount, double widthPoints, double heightPoints)
        {
            var dpi = GetPrinterDpi(settings);
            if (pageCount < 1 || widthPoints <= 0 || heightPoints <= 0)
            {
                return dpi;
            }

            // pages * (w / 72 * d) * (h / 72 * d) * 4 <= budget
            var budgetDpi = Math.Sqrt((double)PrintMemoryBudget * 72 * 72 / (4.0 * pageCount * widthPoints * heightPoints));
            return Math.Min(dpi, Math.Max(MinBudgetDpi, budgetDpi));
        }

        private static double GetPrinterDpi(PrinterSettings settings)
        {
            double dpi = 0;
            try
            {
                var resolution = settings?.DefaultPageSettings?.PrinterResolution;
                if (resolution != null)
                {
                    dpi = resolution.X;
                }
            }
            catch (InvalidPrinterException)
            {
            }

            return dpi <= 0 ? DefaultPrintDpi : Math.Min(MaxPrintDpi, Math.Max(MinPrintDpi, dpi));
        }

        /// <summary>The rectangle of the given aspect ratio that fits in <paramref name="bounds" />, centered.</summary>
        internal static Rectangle FitRectangle(Rectangle bounds, int width, int height)
        {
            if (width <= 0 || height <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
            {
                return bounds;
            }

            var scale = Math.Min((double)bounds.Width / width, (double)bounds.Height / height);
            var w = Math.Max(1, (int)Math.Round(width * scale));
            var h = Math.Max(1, (int)Math.Round(height * scale));
            return new Rectangle(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h);
        }

        internal static bool IsLandscape(double width, double height)
        {
            return width > height;
        }

        /// <summary>
        /// Units per inch of the print graphics. Gtk.Drawing's print layer currently reports 96-dpi pixels, not the hundredths
        /// of an inch of Windows (to be settled in Gtk4.Windows.Forms, Phase 4), so a page prints at its physical size only
        /// where the layer matches this value.
        /// </summary>
        internal const double PrintUnitsPerInch = 100;

        /// <summary>
        /// Where a page of the given size in points is drawn: its physical size at the page origin (the corner of the printable
        /// area is the hard margin in from it), shrunk to fit the paper only when it is larger.
        /// </summary>
        internal static Rectangle GetPrintRectangle(double widthPoints, double heightPoints, Rectangle pageBounds, float hardMarginX, float hardMarginY)
        {
            var w = (int)Math.Round(widthPoints * PrintUnitsPerInch / 72);
            var h = (int)Math.Round(heightPoints * PrintUnitsPerInch / 72);
            if (w <= 0 || h <= 0)
            {
                return pageBounds;
            }

            var x = (int)Math.Round(-hardMarginX);
            var y = (int)Math.Round(-hardMarginY);
            if (pageBounds.Width <= 0 || pageBounds.Height <= 0 || (w <= pageBounds.Width && h <= pageBounds.Height))
            {
                return new Rectangle(x, y, w, h);
            }

            return FitRectangle(new Rectangle(x, y, pageBounds.Width, pageBounds.Height), w, h);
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
                if (bitmap != null)
                {
                    var pageSettings = e.PageSettings;
                    var rectangle = GetPrintRectangle(pdfPage.Width, pdfPage.Height, e.PageBounds, pageSettings == null ? 0 : pageSettings.HardMarginX, pageSettings == null ? 0 : pageSettings.HardMarginY);
                    e.Graphics.DrawImage(bitmap, rectangle);
                }
            }
        }

        private static IEnumerable<PageViewer> FindViewers(Control owner)
        {
            if (owner is PageViewer)
            {
                yield return (PageViewer)owner;
                yield break;
            }

            var children = new List<Control>();
            foreach (Control child in owner.Controls)
            {
                children.Add(child);
            }

            // On GTK the controls of a split container live in its panels, not in its own collection.
            // (The page viewer of the PdfViewerControl is in a tab page of a tab control of a split panel.)
            if (owner is SplitContainer split)
            {
                foreach (var panel in new Control[] { split.Panel1, split.Panel2 })
                {
                    if (panel != null && !children.Contains(panel))
                    {
                        children.Add(panel);
                    }
                }
            }

            // Likewise the tab pages of a tab control.
            if (owner is TabControl tabs)
            {
                foreach (TabPage page in tabs.TabPages)
                {
                    if (!children.Contains(page))
                    {
                        children.Add(page);
                    }
                }
            }

            foreach (var child in children)
            {
                foreach (var viewer in FindViewers(child))
                {
                    yield return viewer;
                }
            }
        }

        private sealed class RubberLine
        {
            public RubberLine(Color color, Point start, Point end)
            {
                Color = color;
                Start = start;
                End = end;
            }

            public Color Color { get; }

            public Point Start { get; }

            public Point End { get; }
        }

        /// <summary>
        /// Forwards the mouse events of one page viewer to handlers that expect the screen coordinates of a global hook.
        /// </summary>
        private sealed class MouseSubscription
        {
            private readonly PageViewer _viewer;
            private readonly MouseEventHandler _down;
            private readonly MouseEventHandler _up;
            private readonly MouseEventHandler _move;
            private readonly MouseEventHandler _forwardDown;
            private readonly MouseEventHandler _forwardUp;
            private readonly MouseEventHandler _forwardMove;

            public MouseSubscription(PageViewer viewer, MouseEventHandler down, MouseEventHandler up, MouseEventHandler move)
            {
                _viewer = viewer;
                _down = down;
                _up = up;
                _move = move;
                _forwardDown = (sender, e) => Forward(_down, e);
                _forwardUp = (sender, e) => Forward(_up, e);
                _forwardMove = (sender, e) => Forward(_move, e);
            }

            public bool Matches(PageViewer viewer, MouseEventHandler down, MouseEventHandler up, MouseEventHandler move)
            {
                return ReferenceEquals(_viewer, viewer) && Handlers(down, up, move);
            }

            public bool Handlers(MouseEventHandler down, MouseEventHandler up, MouseEventHandler move)
            {
                return _down == down && _up == up && _move == move;
            }

            // The same walk as the subscription: the Parent chain of a page viewer does not always lead through
            // the panels of a split container and the pages of a tab control.
            public bool IsWithin(Control owner)
            {
                foreach (var viewer in FindViewers(owner))
                {
                    if (ReferenceEquals(viewer, _viewer))
                    {
                        return true;
                    }
                }

                return false;
            }

            public void Attach()
            {
                _viewer.PointerDown += _forwardDown;
                _viewer.PointerUp += _forwardUp;
                _viewer.PointerMove += _forwardMove;
            }

            public void Detach()
            {
                _viewer.PointerDown -= _forwardDown;
                _viewer.PointerUp -= _forwardUp;
                _viewer.PointerMove -= _forwardMove;
            }

            private void Forward(MouseEventHandler handler, MouseEventArgs e)
            {
                var screen = _viewer.PointToScreen(e.Location);
                handler?.Invoke(_viewer, new MouseEventArgs(e.Button, e.Clicks, screen.X, screen.Y, e.Delta));
            }
        }
    }
}
