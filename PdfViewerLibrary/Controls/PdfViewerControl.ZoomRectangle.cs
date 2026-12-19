using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using CoreLibrary.Logging;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Resources;

namespace PdfViewerLibrary.Controls
{
    public partial class PdfViewerControl
    {
        // The selection must be at least this many pixels wide and high; a smaller one is a click and does nothing.
        private const int MinZoomRectangleSize = 5;

        // The highest resolution a selection can zoom to (dots per inch).
        private const double MaxZoomRectangleDpi = 600;

        /// <summary>
        /// Gets or sets a value indicating whether the zoom-rectangle mode is on. In this mode the cursor is a cross and
        /// dragging the left button on the page draws a frame; on release the page is zoomed so that the framed area
        /// fills the view, and the mode returns to <c>false</c> (the page can be panned and its fields used again). A
        /// click without a drag (a frame smaller than 5 pixels) does nothing and keeps the mode. Esc, the toolbar's
        /// zoom area button or setting this property to <c>false</c> leave the mode and cancel a drag in progress.
        /// </summary>
        /// <value><c>true</c> if the zoom-rectangle mode is on; otherwise, <c>false</c>.</value>
        [Category("Behavior")]
        [DefaultValue(false)]
        public bool ZoomRectangleMode
        {
            get => _cursorStatus == CursorStatus.Zoom;
            set
            {
                if (ZoomRectangleMode == value)
                {
                    return;
                }

                _cursorStatus = value ? CursorStatus.Zoom : CursorStatus.Move;
                tsbZoomRectangle.Checked = value;
                if (value)
                {
                    // A field being edited keeps its text; the selection starts on the page.
                    _formFill?.Editor.Commit();
                    if (pageViewControl1.IsHandleCreated)
                    {
                        pageViewControl1.Focus();
                    }
                }

                pageViewControl1.CursorStatus = value ? PageViewerCursorStatus.Zoom : PageViewerCursorStatus.Move;
            }
        }

        /// <summary>The toolbar button of the zoom-rectangle mode; for tests.</summary>
        internal ToolStripButton ZoomRectangleButton => tsbZoomRectangle;

        private void InitializeZoomRectangle()
        {
            tsbZoomRectangle.Text = UIStrings.ZoomRectangleButton;
            tsbZoomRectangle.ToolTipText = UIStrings.ZoomRectangleToolTip;
            pageViewControl1.ZoomRectangleSelected += PageViewControl_ZoomRectangleSelected;
            pageViewControl1.KeyDown += PageViewControl_KeyDownZoomRectangle;
        }

        private void tsbZoomRectangle_Click(object sender, EventArgs e)
        {
            ZoomRectangleMode = tsbZoomRectangle.Checked && PdfOK();
            // Without a document there is nothing to zoom: the button does not stay checked.
            tsbZoomRectangle.Checked = ZoomRectangleMode;
        }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Esc leaves the mode whichever child has the focus, and before a form's CancelButton takes it.
            if (keyData == Keys.Escape && ZoomRectangleMode)
            {
                ZoomRectangleMode = false;
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void PageViewControl_KeyDownZoomRectangle(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && ZoomRectangleMode)
            {
                ZoomRectangleMode = false;
                e.Handled = true;
            }
        }

        private void PageViewControl_ZoomRectangleSelected(object sender, ZoomRectangleArgs e)
        {
            if (ZoomRectangleMode && ZoomToClientRectangle(e.Area))
            {
                ZoomRectangleMode = false;
            }
        }

        /// <summary>
        /// Zooms so that a rectangle of the page viewer (client coordinates) fills the view, and scrolls it to the
        /// centre of the view. Returns <c>false</c>, doing nothing, when there is no document or the rectangle is too
        /// small or outside the page.
        /// </summary>
        internal bool ZoomToClientRectangle(Rectangle area)
        {
            var document = PdfDocument;
            var view = pageViewControl1;
            if (document == null || document.PageCount < 1 || area.Width < MinZoomRectangleSize || area.Height < MinZoomRectangleSize)
            {
                return false;
            }

            var topLeft = FormHitTester.ClientToDevice(view, area.Location);
            var bottomRight = FormHitTester.ClientToDevice(view, new Point(area.Right, area.Bottom));
            var selected = RectangleF.Intersect(RectangleF.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y),
                new RectangleF(0, 0, view.PageSize.Width, view.PageSize.Height));
            if (selected.Width < 1 || selected.Height < 1)
            {
                return false;
            }

            // The scroll bars of the zoomed page are counted as present.
            var availableWidth = view.Width - view.Margin.Size.Width - view.ScrollBarSize.Width;
            var availableHeight = view.Height - view.Margin.Size.Height - view.ScrollBarSize.Height;
            if (availableWidth < 1 || availableHeight < 1)
            {
                return false;
            }

            var oldZoom = document.Zoom;
            var newZoom = Math.Min(oldZoom * Math.Min(availableWidth / selected.Width, availableHeight / selected.Height), Math.Max(MaxZoomRectangleDpi, oldZoom));
            var ratio = (float)(newZoom / oldZoom);
            try
            {
                using (var busy = new StatusBusy(this, UIStrings.StatusLoadingPage))
                {
                    document.Zoom = newZoom;
                    document.RenderFinished -= PdfDocument_RenderFinished;
                    document.RenderFinished += PdfDocument_RenderFinished;
                    document.Portable().RenderPage(false, true);
                    Render(null, null);
                    CenterOnDeviceRectangle(new RectangleF(selected.X * ratio, selected.Y * ratio, selected.Width * ratio, selected.Height * ratio));
                }
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Info(ex.Message);
            }

            return true;
        }

        // Scrolls until the centre of a rectangle of the page (device pixels at the current zoom) is the centre of the
        // view. A step of the scroll bar moves the page by one or two pixels, so it takes a few rounds of half the distance.
        private void CenterOnDeviceRectangle(RectangleF device)
        {
            var view = pageViewControl1;
            for (var i = 0; i < 12; i++)
            {
                var rect = FormHitTester.DeviceToClient(view, device);
                var dx = view.ClientBounds.Left + view.ClientBounds.Width / 2f - (rect.Left + rect.Width / 2f);
                var dy = view.ClientBounds.Top + view.ClientBounds.Height / 2f - (rect.Top + rect.Height / 2f);
                if (Math.Abs(dx) < 2 && Math.Abs(dy) < 2)
                {
                    return;
                }

                var position = view.ScrollPosition;
                view.ScrollPosition = new Point(position.X - (int)Math.Round(dx / 2), position.Y - (int)Math.Round(dy / 2));
                if (view.ScrollPosition == position)
                {
                    return;
                }
            }
        }
    }
}
