using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Wrapping.Managed;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// The form filling of a <see cref="PdfViewerControl" />: it listens to the control-level mouse, keyboard and paint
    /// events of the <see cref="PageViewer" />, finds the widget under the pointer, and opens the single
    /// <see cref="FormFieldEditor" />, toggles check boxes and radio buttons, activates push buttons, moves through the Tab
    /// order, sets the cursor and tool tip and draws the optional highlight. It uses only the form API of the document.
    /// </summary>
    internal sealed class FormFillController : IDisposable
    {
        private readonly PdfViewerControl _owner;
        private readonly PageViewer _viewer;
        private readonly Action<int> _navigate;
        private readonly FormFieldEditor _editor;
        private readonly ToolTip _tip = new ToolTip();

        private IPdfWrapper _cacheDocument;
        private IPdfForm _cacheForm;
        private int _cachePage;
        private int _cacheGeneration = -1;
        private bool _cacheHasForm;
        private List<FormWidgetInfo> _cacheWidgets = new List<FormWidgetInfo>();

        private IPdfWrapper _editorDocument;
        private int _editorPage;
        private int _editorGeneration;
        private FormWidgetInfo _focus;
        private Point _downPoint;
        private FormWidgetInfo _downWidget;
        private bool _downRecorded;
        private bool _cursorSet;
        private string _tipText;
        private bool _disposed;

        public FormFillController(PdfViewerControl owner, PageViewer viewer, Action<int> navigate)
        {
            _owner = owner;
            _viewer = viewer;
            _navigate = navigate;
            _editor = new FormFieldEditor(viewer);
            _editor.Closed += Editor_Closed;
            _editor.NavigateRequested += Editor_NavigateRequested;
            viewer.MouseDown += Viewer_MouseDown;
            viewer.MouseClick += Viewer_MouseClick;
            viewer.MouseDoubleClick += Viewer_MouseDoubleClick;
            // PointerMove, unlike MouseMove, is raised outside the page area too, so the field cursor is reset there.
            viewer.PointerMove += Viewer_MouseMove;
            viewer.MouseLeave += Viewer_MouseLeave;
            viewer.KeyDown += Viewer_KeyDown;
            viewer.PreviewKeyDown += Viewer_PreviewKeyDown;
            viewer.PaintControl += Viewer_PaintControl;
            viewer.Disposed += (s, e) => Dispose();
        }

        /// <summary>The editor, for tests.</summary>
        internal FormFieldEditor Editor => _editor;

        /// <summary>The widget with the keyboard focus, for tests.</summary>
        internal FormWidgetInfo FocusedWidget => _focus;

        /// <summary>The widgets of the current page, for tests.</summary>
        internal IList<FormWidgetInfo> PageWidgets => Widgets();

        private IPdfWrapper Document => _owner.PdfDocument;

        private float Scale => (float) (Document.Zoom / 72.0);

        // Whether there is a document with a form and form filling is on.
        private bool Ready
        {
            get
            {
                // The fields are not used while a rectangle is being selected to zoom to.
                if (_disposed || !_owner.FormFillingEnabled || _owner.ZoomRectangleMode || Document == null)
                {
                    return false;
                }

                Widgets();
                return _cacheHasForm;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _viewer.MouseDown -= Viewer_MouseDown;
            _viewer.MouseClick -= Viewer_MouseClick;
            _viewer.MouseDoubleClick -= Viewer_MouseDoubleClick;
            _viewer.PointerMove -= Viewer_MouseMove;
            _viewer.MouseLeave -= Viewer_MouseLeave;
            _viewer.KeyDown -= Viewer_KeyDown;
            _viewer.PreviewKeyDown -= Viewer_PreviewKeyDown;
            _viewer.PaintControl -= Viewer_PaintControl;
            _editor.Dispose();
            _tip.Dispose();
        }

        /// <summary>The form filling or highlight setting changed.</summary>
        public void SettingsChanged()
        {
            if (!_owner.FormFillingEnabled)
            {
                _editor.Cancel();
                _focus = null;
                ResetCursor();
            }

            _viewer.Invalidate();
        }

        // ---- widgets of the page ----

        private int Generation()
        {
            var managed = _owner.Form as ManagedForm;
            return managed == null ? 0 : managed.Generation;
        }

        private IList<FormWidgetInfo> Widgets()
        {
            var document = Document;
            if (document == null)
            {
                return new List<FormWidgetInfo>();
            }

            var form = _owner.Form;
            var generation = Generation();
            var page = document.CurrentPage;
            if (ReferenceEquals(document, _cacheDocument) && ReferenceEquals(form, _cacheForm) && page == _cachePage && generation == _cacheGeneration)
            {
                return _cacheWidgets;
            }

            _cacheDocument = document;
            _cacheForm = form;
            _cachePage = page;
            _cacheGeneration = generation;
            _cacheHasForm = form.HasForm;
            _cacheWidgets = _cacheHasForm ? BuildInfos(form, page) : new List<FormWidgetInfo>();
            if (_focus != null && !_cacheWidgets.Any(w => w.Is(_focus.Widget)))
            {
                _focus = null;
            }

            return _cacheWidgets;
        }

        private static List<FormWidgetInfo> BuildInfos(IPdfForm form, int page)
        {
            var result = new List<FormWidgetInfo>();
            foreach (var widget in form.GetWidgets(page))
            {
                try
                {
                    result.Add(new FormWidgetInfo(widget));
                }
                catch (InvalidOperationException)
                {
                    // The widget belongs to a document that was replaced meanwhile.
                }
            }

            return result;
        }

        private FormHitTester Tester()
        {
            var document = Document;
            return new FormHitTester(p => document.PointUserToDev(p));
        }

        private RectangleF ClientRectangle(FormWidgetInfo widget)
        {
            return FormHitTester.DeviceToClient(_viewer, Tester().ToDevice(widget));
        }

        /// <summary>The widget under a point of the page viewer's client area, or <c>null</c>.</summary>
        internal FormWidgetInfo HitTest(Point client)
        {
            if (!Ready)
            {
                return null;
            }

            return Tester().HitTest(Widgets(), FormHitTester.ClientToDevice(_viewer, client));
        }

        // ---- keeping the editor in step with the view ----

        /// <summary>
        /// Closes or repositions the open editor after the document, page, zoom, scroll position or rotation changed:
        /// another document or a reload cancels the edit, another page commits it, anything else moves the editor.
        /// </summary>
        public void Synchronize()
        {
            if (!_editor.IsOpen)
            {
                return;
            }

            var document = Document;
            if (!_owner.FormFillingEnabled || document == null || !ReferenceEquals(document, _editorDocument) || Generation() != _editorGeneration)
            {
                _editor.Cancel();
                return;
            }

            if (document.CurrentPage != _editorPage)
            {
                _editor.Commit();
                return;
            }

            _editor.Reposition(Rectangle.Round(ClientRectangle(_editor.Widget)), Scale);
        }

        private bool OpenEditor(FormWidgetInfo widget)
        {
            if (!_editor.Open(widget, Rectangle.Round(ClientRectangle(widget)), Scale))
            {
                return false;
            }

            _editorDocument = Document;
            _editorPage = Document.CurrentPage;
            _editorGeneration = Generation();
            _focus = widget;
            _viewer.Invalidate();
            return true;
        }

        private void Editor_Closed(FormEditResult result, bool focusLost)
        {
            if (_disposed)
            {
                return;
            }

            _cacheGeneration = -1;
            ResetCursor();
            _viewer.Invalidate();
            if (!focusLost && _viewer.IsHandleCreated)
            {
                _viewer.Focus();
            }
        }

        private void Editor_NavigateRequested(bool backwards)
        {
            MoveFocus(backwards);
        }

        // ---- mouse ----

        private void Viewer_MouseDown(object sender, MouseEventArgs e)
        {
            // The widget is found where the button went down: the page viewer may scroll before the click is raised.
            _downPoint = e.Location;
            _downWidget = e.Button == MouseButtons.Left && !_owner.ZoomRectangleMode ? HitTest(e.Location) : null;
            _downRecorded = e.Button == MouseButtons.Left;
        }

        private void Viewer_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            if (!_downRecorded)
            {
                HandleClick(e.Location);
                return;
            }

            _downRecorded = false;

            // The hand tool pans the page on a drag: only a click that stayed in place is a click on a field.
            if (Math.Abs(e.X - _downPoint.X) <= 4 && Math.Abs(e.Y - _downPoint.Y) <= 4)
            {
                HandleWidgetClick(_downWidget);
            }
        }

        // The second click of a quick double click raises MouseDoubleClick instead of MouseClick: toggles and push buttons count it.
        private void Viewer_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !_downRecorded)
            {
                return;
            }

            _downRecorded = false;
            if (Math.Abs(e.X - _downPoint.X) <= 4 && Math.Abs(e.Y - _downPoint.Y) <= 4
                && _downWidget != null && (_downWidget.IsToggle || _downWidget.IsPushButton))
            {
                HandleWidgetClick(_downWidget);
            }
        }

        /// <summary>Handles a left click at a point of the page viewer's client area. Returns whether a widget used it.</summary>
        internal bool HandleClick(Point client)
        {
            return Ready && HandleWidgetClick(HitTest(client));
        }

        private bool HandleWidgetClick(FormWidgetInfo widget)
        {
            if (!Ready)
            {
                return false;
            }

            if (widget == null || !widget.IsInteractive)
            {
                _editor.Commit();
                _focus = null;
                _viewer.Invalidate();
                return false;
            }

            _viewer.Focus();
            Activate(widget);
            return true;
        }

        private void Viewer_MouseMove(object sender, MouseEventArgs e)
        {
            UpdateCursor(e.Location);
        }

        private void Viewer_MouseLeave(object sender, EventArgs e)
        {
            ResetCursor();
        }

        /// <summary>
        /// Sets the cursor and the tool tip for a point of the page viewer's client area. Returns <c>true</c> when the
        /// point is on a widget that does something, so that the caller keeps its own cursor logic out.
        /// </summary>
        internal bool UpdateCursor(Point client)
        {
            if (_owner.ZoomRectangleMode)
            {
                SetTip(null);
                return false;
            }

            var widget = HitTest(client);
            SetTip(widget == null ? null : widget.AlternateName);
            if (widget != null && widget.IsInteractive)
            {
                _viewer.Cursor = widget.IsEditable ? Cursors.IBeam : Cursors.Hand;
                _cursorSet = true;
                return true;
            }

            ResetCursor();
            return false;
        }

        private void ResetCursor()
        {
            if (_cursorSet)
            {
                _viewer.Cursor = Cursors.Default;
                _cursorSet = false;
            }

            SetTip(null);
        }

        private void SetTip(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                text = null;
            }

            if (text != _tipText)
            {
                _tipText = text;
                _tip.SetToolTip(_viewer, text);
            }
        }

        /// <summary>The tool tip text currently set for the page viewer, for tests.</summary>
        internal string TipText => _tipText;

        // ---- activating widgets ----

        private void Activate(FormWidgetInfo widget)
        {
            _focus = widget;
            if (widget.IsEditable)
            {
                OpenEditor(widget);
            }
            else if (widget.IsToggle)
            {
                Toggle(widget);
            }
            else if (widget.IsPushButton)
            {
                Push(widget);
            }

            _viewer.Invalidate();
        }

        private void Toggle(FormWidgetInfo widget)
        {
            var field = widget.Field;
            var export = widget.Widget.ExportValue;
            try
            {
                if (export == null)
                {
                    field.Checked = !field.Checked;
                    return;
                }

                var on = field.Value == export;
                if (widget.Kind == PdfFormFieldKind.RadioGroup && on && (widget.Flags & PdfFormFieldFlags.NoToggleToOff) != 0)
                {
                    // A selected radio button stays selected when the field forbids switching off.
                    return;
                }

                field.Value = on ? "Off" : export;
            }
            catch (ArgumentException)
            {
                // The form API refused: the field keeps its value.
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void Push(FormWidgetInfo widget)
        {
            try
            {
                _owner.Form.ActivateWidget(widget.Widget);
                _cacheGeneration = -1;
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        // ---- keyboard and Tab order ----

        private void Viewer_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            // Tab is ours only while there is a widget to move to: at either end of the order it leaves the control.
            int page;
            FormWidgetInfo target;
            if (e.KeyCode == Keys.Tab && !_editor.IsOpen && Ready && TryFindTarget(e.Shift, out page, out target))
            {
                e.IsInputKey = true;
            }
        }

        private void Viewer_KeyDown(object sender, KeyEventArgs e)
        {
            if (_editor.IsOpen || !Ready)
            {
                return;
            }

            switch (e.KeyCode)
            {
                case Keys.Tab:
                    if (MoveFocus(e.Shift))
                    {
                        e.Handled = e.SuppressKeyPress = true;
                    }

                    break;
                case Keys.Space:
                    if (_focus != null && (_focus.IsToggle || _focus.IsPushButton))
                    {
                        Activate(_focus);
                        e.Handled = e.SuppressKeyPress = true;
                    }

                    break;
                case Keys.Enter:
                    if (_focus != null && _focus.IsInteractive)
                    {
                        Activate(_focus);
                        e.Handled = e.SuppressKeyPress = true;
                    }

                    break;
                case Keys.Escape:
                    if (_focus != null)
                    {
                        _focus = null;
                        _viewer.Invalidate();
                    }

                    break;
            }
        }

        /// <summary>
        /// The interactive widgets of a page in Tab order: the page's /Tabs entry (R, C), else the /Annots order;
        /// read-only, hidden and signature widgets are skipped.
        /// </summary>
        private IList<FormWidgetInfo> TabList(int page, IList<FormWidgetInfo> infos)
        {
            var managed = _owner.Form as ManagedForm;
            var tabs = managed == null ? null : managed.GetPageTabOrder(page);
            return FormTabOrder.Order(infos, tabs, Tester()).Where(w => w.IsInteractive).ToList();
        }

        private bool TryFindTarget(bool backwards, out int page, out FormWidgetInfo target)
        {
            page = 0;
            target = null;
            var document = Document;
            var current = document.CurrentPage;
            var list = TabList(current, Widgets());
            var index = _focus == null ? -1 : list.ToList().FindIndex(w => w.Is(_focus.Widget));
            var next = backwards ? (index < 0 ? list.Count - 1 : index - 1) : index + 1;
            if (next >= 0 && next < list.Count)
            {
                page = current;
                target = list[next];
                return true;
            }

            var step = backwards ? -1 : 1;
            var form = _owner.Form;
            for (var p = current + step; p >= 1 && p <= document.PageCount; p += step)
            {
                // Only whether the page has a widget to stop at matters here: its order is read once it is displayed.
                if (BuildInfos(form, p).Any(w => w.IsInteractive))
                {
                    page = p;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Moves the focus to the next (or previous) widget in Tab order, across pages, scrolling it into view; a text
        /// or choice field opens its editor. Returns <c>false</c> when there is none.
        /// </summary>
        internal bool MoveFocus(bool backwards)
        {
            if (!Ready)
            {
                return false;
            }

            _editor.Commit();
            int page;
            FormWidgetInfo target;
            if (!TryFindTarget(backwards, out page, out target))
            {
                return false;
            }

            if (page != Document.CurrentPage)
            {
                _focus = null;
                _navigate(page);
                var list = TabList(page, Widgets());
                target = backwards ? list[list.Count - 1] : list[0];
            }

            FocusWidget(target);
            return true;
        }

        private void FocusWidget(FormWidgetInfo widget)
        {
            _focus = widget;
            EnsureVisible(widget);
            if (widget.IsEditable)
            {
                OpenEditor(widget);
            }
            else
            {
                _viewer.Focus();
            }

            _viewer.Invalidate();
        }

        // Scrolls until the widget is in the view. A step of the scroll bar moves the page by one or two pixels depending
        // on the scroll range, so it takes a few rounds of half the distance.
        internal void EnsureVisible(FormWidgetInfo widget)
        {
            for (var i = 0; i < 8; i++)
            {
                var rect = ClientRectangle(widget);
                var view = _viewer.ViewBounds;
                var visible = RectangleF.Intersect(rect, view);
                if (visible.Width >= Math.Min(rect.Width, view.Width) - 1 && visible.Height >= Math.Min(rect.Height, view.Height) - 1)
                {
                    return;
                }

                var dx = view.Left + view.Width / 2f - (rect.Left + rect.Width / 2f);
                var dy = view.Top + view.Height / 2f - (rect.Top + rect.Height / 2f);
                var position = _viewer.ScrollPosition;
                var target = new Point(position.X - (int) Math.Round(dx / 2), position.Y - (int) Math.Round(dy / 2));
                _viewer.ScrollPosition = target;
                if (_viewer.ScrollPosition == position)
                {
                    return;
                }
            }
        }

        // ---- painting ----

        private void Viewer_PaintControl(object sender, PaintArgs e)
        {
            if (_disposed)
            {
                return;
            }

            Synchronize();
            if (!Ready)
            {
                return;
            }

            var highlight = _owner.HighlightFormFields;
            if (!highlight && (_focus == null || _editor.IsOpen))
            {
                return;
            }

            var g = e.G;
            var state = g.Save();
            try
            {
                g.IntersectClip(Rectangle.Intersect(_viewer.PageBounds, _viewer.ViewBounds));
                if (highlight)
                {
                    using (var brush = new SolidBrush(Color.FromArgb(48, 74, 144, 226)))
                    {
                        foreach (var widget in Widgets())
                        {
                            if (widget.IsFillable)
                            {
                                g.FillRectangle(brush, ClientRectangle(widget));
                            }
                        }
                    }
                }

                if (_focus != null && !_editor.IsOpen && _viewer.Focused)
                {
                    ControlPaint.DrawFocusRectangle(g, Rectangle.Round(ClientRectangle(_focus)));
                }
            }
            finally
            {
                g.Restore(state);
            }
        }
    }
}
