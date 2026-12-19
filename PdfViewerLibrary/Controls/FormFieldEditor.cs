using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Controls
{
    /// <summary>How an editing session of <see cref="FormFieldEditor" /> ended.</summary>
    internal enum FormEditResult
    {
        /// <summary>The value was applied to the field.</summary>
        Committed,

        /// <summary>The user cancelled, or nothing changed.</summary>
        Cancelled,

        /// <summary>The form API refused the value: the field keeps its old value.</summary>
        Rejected
    }

    /// <summary>
    /// The one floating editor that the viewer shows over the active widget: a <see cref="TextBox" />, a
    /// <see cref="ComboBox" /> or a <see cref="ListBox" /> from the standard controls, sized to the widget's rectangle.
    /// Enter (single line) and focus loss commit, Esc cancels; Tab commits and asks the owner to move on.
    /// </summary>
    internal sealed class FormFieldEditor : IDisposable
    {
        private const char Cr = '\r';

        private readonly Control _host;
        private Control _control;
        private Font _font;
        private FormWidgetInfo _widget;
        private string _initial;

#if GTK
        private bool _comboDroppedDown;
#endif
        private bool _closing;
        private readonly List<KeyValuePair<Control, Font>> _pending = new List<KeyValuePair<Control, Font>>();

        public FormFieldEditor(Control host)
        {
            _host = host;
        }

        /// <summary>Raised after the editor closed. The flag tells whether the editor closed because it lost the focus.</summary>
        public event Action<FormEditResult, bool> Closed;

        /// <summary>Raised after a Tab (<c>false</c>) or Shift+Tab (<c>true</c>) committed the value and closed the editor.</summary>
        public event Action<bool> NavigateRequested;

        public bool IsOpen => _control != null;

        public FormWidgetInfo Widget => _widget;

        /// <summary>The standard control that edits the value, or <c>null</c> when closed.</summary>
        public Control EditControl => _control;

        /// <summary>Whether the widget opens an editor: a visible, writable text, combo box or list box.</summary>
        public static bool CanEdit(FormWidgetInfo widget)
        {
            return widget != null && widget.IsEditable;
        }

        /// <summary>Opens the editor over <paramref name="clientBounds" /> (client space of the host); any open editor commits first.</summary>
        /// <param name="widget">The widget to edit.</param>
        /// <param name="clientBounds">The widget rectangle in the host's client space.</param>
        /// <param name="scale">The zoom as a factor of 72 dpi, for the font size.</param>
        public bool Open(FormWidgetInfo widget, Rectangle clientBounds, float scale)
        {
            Commit();
            if (!CanEdit(widget))
            {
                return false;
            }

            Control control;
            try
            {
                control = Create(widget, clientBounds, scale);
            }
            catch (InvalidOperationException)
            {
                // The field went away (the document was reloaded).
                return false;
            }

            _widget = widget;
            _control = control;
#if GTK
            _comboDroppedDown = false;
#endif
            _closing = false;
            control.KeyDown += Control_KeyDown;
            control.PreviewKeyDown += Control_PreviewKeyDown;
            control.LostFocus += Control_LostFocus;
            _host.Controls.Add(control);
            control.BringToFront();
            Place(clientBounds);
            control.Visible = true;
            control.Focus();
            return true;
        }

        /// <summary>Moves and resizes the open editor, for a changed zoom, scroll position or rotation.</summary>
        public void Reposition(Rectangle clientBounds, float scale)
        {
            if (_control == null)
            {
                return;
            }

            var size = FontSize(_widget, clientBounds, scale);
            if (_font != null && Math.Abs(_font.Size - size) > 0.01f)
            {
                var old = _font;
                _font = new Font(old.FontFamily, size, GraphicsUnit.Pixel);
                _control.Font = _font;
                old.Dispose();
            }

            Place(clientBounds);
        }

        /// <summary>Applies the value and closes. Returns <c>false</c> when the form API refused the value.</summary>
        public bool Commit()
        {
            return Close(true, false) != FormEditResult.Rejected;
        }

        /// <summary>Closes without applying the value.</summary>
        public void Cancel()
        {
            Close(false, false);
        }

        public void Dispose()
        {
            Cancel();
            DisposePending();
        }

        // ---- creation ----

        private Control Create(FormWidgetInfo widget, Rectangle bounds, float scale)
        {
            var field = widget.Field;
            var size = FontSize(widget, bounds, scale);
            _font = new Font(_host.Font.FontFamily, size, GraphicsUnit.Pixel);
            Control control;
            switch (widget.Kind)
            {
                case PdfFormFieldKind.ComboBox:
                    control = CreateCombo(field, widget.Flags);
                    break;
                case PdfFormFieldKind.ListBox:
                    control = CreateList(field, widget.Flags);
                    break;
                default:
                    control = CreateText(field, widget.Flags);
                    break;
            }

            control.Font = _font;
            control.Visible = false;
            return control;
        }

        private Control CreateText(IPdfFormField field, PdfFormFieldFlags flags)
        {
            var multiline = (flags & PdfFormFieldFlags.Multiline) != 0;
            var password = (flags & PdfFormFieldFlags.Password) != 0;
            var box = new TextBox
            {
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                ForeColor = Color.Black,
                AutoSize = false
            };
            if (field.MaxLength > 0)
            {
                box.MaxLength = field.MaxLength;
            }

            if (password)
            {
#if GTK
                box.PasswordChar = '\u25CF';
#else
                box.UseSystemPasswordChar = true;
#endif
            }
            else if (multiline)
            {
                box.Multiline = true;
#if !GTK
                // GTK's multi-line text view always takes Enter.
                box.AcceptsReturn = true;
#endif
                box.ScrollBars = ScrollBars.Vertical;
            }

            var text = field.Value ?? string.Empty;
            _initial = Normalize(text);
            box.Text = box.Multiline ? ToControlNewLines(text) : text;
            box.SelectionStart = box.TextLength;
            return box;
        }

        private Control CreateCombo(IPdfFormField field, PdfFormFieldFlags flags)
        {
            var combo = new ComboBox
            {
                DropDownStyle = (flags & PdfFormFieldFlags.Edit) != 0 ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            foreach (var option in field.Options)
            {
                combo.Items.Add(option);
            }

            var value = field.Value ?? string.Empty;
            _initial = value;
            var index = IndexOf(field.Options, value);
            if (index >= 0)
            {
                combo.SelectedIndex = index;
            }
            else if (combo.DropDownStyle == ComboBoxStyle.DropDown)
            {
                combo.Text = value;
            }

#if GTK
            // The GTK layer has no SelectionChangeCommitted: the handler is attached after the initial selection, so
            // SelectedIndexChanged only reports the user's choices; DroppedDown is tracked through the drop-down events.
            combo.DropDown += (s, e) => _comboDroppedDown = true;
            combo.DropDownClosed += (s, e) => _comboDroppedDown = false;
            combo.SelectedIndexChanged += (s, e) =>
#else
            combo.SelectionChangeCommitted += (s, e) =>
#endif
            {
                if ((flags & PdfFormFieldFlags.CommitOnSelChange) != 0)
                {
                    Close(true, false);
                }
            };
            return combo;
        }

        private Control CreateList(IPdfFormField field, PdfFormFieldFlags flags)
        {
            var multi = (flags & PdfFormFieldFlags.MultiSelect) != 0;
            var list = new ListBox
            {
                SelectionMode = multi ? SelectionMode.MultiExtended : SelectionMode.One,
                IntegralHeight = false,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            foreach (var option in field.Options)
            {
                list.Items.Add(option);
            }

            var values = field.Values ?? new List<string>();
            _initial = string.Join("\n", values.ToArray());
            for (var i = 0; i < field.Options.Count; i++)
            {
                if (values.Contains(field.Options[i].ExportValue))
                {
                    list.SetSelected(i, true);
                }
            }

            return list;
        }

        private static int IndexOf(IList<PdfFormOption> options, string exportValue)
        {
            for (var i = 0; i < options.Count; i++)
            {
                if (options[i].ExportValue == exportValue)
                {
                    return i;
                }
            }

            return -1;
        }

        // ---- layout ----

        private static float FontSize(FormWidgetInfo widget, Rectangle bounds, float scale)
        {
            var size = 12f * scale;
            var multi = widget.Kind == PdfFormFieldKind.ListBox || (widget.Flags & PdfFormFieldFlags.Multiline) != 0;
            if (!multi)
            {
                size = Math.Min(size, Math.Max(1, bounds.Height - 6));
            }

            return Math.Max(8f, size);
        }

        private void Place(Rectangle bounds)
        {
            var control = _control;
            var top = bounds.Top;
            control.SetBounds(bounds.Left, bounds.Top, Math.Max(8, bounds.Width), Math.Max(8, bounds.Height));
            if (control.Height != bounds.Height && control is ComboBox)
            {
                // A combo box has a fixed height: centre it on the widget.
                control.Top = top + (bounds.Height - control.Height) / 2;
            }
        }

        // ---- closing ----

        private FormEditResult Close(bool commit, bool focusLost)
        {
            var control = _control;
            if (control == null || _closing)
            {
                return FormEditResult.Cancelled;
            }

            _closing = true;
            var result = FormEditResult.Cancelled;
            if (commit)
            {
                result = Apply(control);
            }

            control.KeyDown -= Control_KeyDown;
            control.PreviewKeyDown -= Control_PreviewKeyDown;
            control.LostFocus -= Control_LostFocus;
            _control = null;
            _widget = null;
            _host.Controls.Remove(control);
            var font = _font;
            _font = null;
            Release(control, font);
            _closing = false;
            Closed?.Invoke(result, focusLost);
            return result;
        }

        // The control may be inside one of its own events: dispose it afterwards. A pair still pending when the host goes
        // away is disposed by Dispose.
        private void Release(Control control, Font font)
        {
            lock (_pending)
            {
                _pending.Add(new KeyValuePair<Control, Font>(control, font));
            }

            if (_host.IsHandleCreated && !_host.IsDisposed)
            {
                try
                {
                    _host.BeginInvoke(new Action(DisposePending));
                    return;
                }
                catch (InvalidOperationException)
                {
                    // The handle went away meanwhile.
                }
            }

            DisposePending();
        }

        private void DisposePending()
        {
            KeyValuePair<Control, Font>[] items;
            lock (_pending)
            {
                items = _pending.ToArray();
                _pending.Clear();
            }

            foreach (var item in items)
            {
                item.Key.Dispose();
                if (item.Value != null)
                {
                    item.Value.Dispose();
                }
            }
        }

        /// <summary>The number of controls waiting to be disposed, for tests.</summary>
        internal int PendingCount
        {
            get { lock (_pending) { return _pending.Count; } }
        }

        private FormEditResult Apply(Control control)
        {
            var field = _widget.Field;
            try
            {
                var text = control as TextBox;
                if (text != null)
                {
                    var value = Normalize(text.Text);
                    if (value != _initial)
                    {
                        field.Value = value;
                    }

                    return FormEditResult.Committed;
                }

                var combo = control as ComboBox;
                if (combo != null)
                {
                    var value = ComboValue(combo, field, _initial);
                    if (value != _initial)
                    {
                        field.Value = value;
                    }

                    return FormEditResult.Committed;
                }

                var list = (ListBox) control;
                // GetSelected, not SelectedItems: the GTK layer's SelectedItems getter recurses while an item is selected.
                var values = new List<string>();
                for (var i = 0; i < list.Items.Count; i++)
                {
                    if (list.GetSelected(i))
                    {
                        values.Add(((PdfFormOption) list.Items[i]).ExportValue);
                    }
                }

                if (string.Join("\n", values.ToArray()) != _initial)
                {
                    field.Values = values;
                }

                return FormEditResult.Committed;
            }
            catch (ArgumentException)
            {
                return FormEditResult.Rejected;
            }
            catch (InvalidOperationException)
            {
                return FormEditResult.Rejected;
            }
        }

        private static string ComboValue(ComboBox combo, IPdfFormField field, string initial)
        {
            var option = combo.SelectedItem as PdfFormOption;
            if (option != null && (combo.DropDownStyle == ComboBoxStyle.DropDownList || combo.Text == option.DisplayText))
            {
                return option.ExportValue;
            }

            if (combo.DropDownStyle == ComboBoxStyle.DropDownList)
            {
                // Nothing selected: the current value is not one of the options, keep it.
                return initial;
            }

            // An editable combo box: typed text that is the display text of an option stands for that option.
            var match = field.Options.FirstOrDefault(o => o.DisplayText == combo.Text);
            return match != null ? match.ExportValue : combo.Text;
        }

        // ---- text ----

        // The control uses CR LF; the value keeps one LF per line break.
        private static string Normalize(string text)
        {
            return text.Replace("\r\n", "\n").Replace(Cr, '\n');
        }

        private static string ToControlNewLines(string text)
        {
            return Normalize(text).Replace("\n", "\r\n");
        }

        // ---- events ----

        private void Control_PreviewKeyDown(object sender, PreviewKeyDownEventArgs e)
        {
            if (e.KeyCode == Keys.Tab)
            {
                e.IsInputKey = true;
            }
        }

        private void Control_KeyDown(object sender, KeyEventArgs e)
        {
            var multiline = (_control as TextBox)?.Multiline == true;
            switch (e.KeyCode)
            {
                case Keys.Escape:
                    e.Handled = e.SuppressKeyPress = true;
                    Close(false, false);
                    break;
                case Keys.Enter:
                    if (!multiline || e.Control)
                    {
                        e.Handled = e.SuppressKeyPress = true;
                        Close(true, false);
                    }

                    break;
                case Keys.Tab:
                    e.Handled = e.SuppressKeyPress = true;
                    Close(true, false);
                    NavigateRequested?.Invoke(e.Shift);
                    break;
            }
        }

        private void Control_LostFocus(object sender, EventArgs e)
        {
            var combo = _control as ComboBox;
#if GTK
            if (combo != null && _comboDroppedDown)
#else
            if (combo != null && combo.DroppedDown)
#endif
            {
                return;
            }

            Close(true, true);
        }
    }
}
