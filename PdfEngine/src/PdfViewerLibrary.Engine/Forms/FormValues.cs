// Design after the annotation storage of pdf.js (src/display/annotation_storage.js: setValue, getValue, modified) and
// the form fields' use of it in src/core/annotation.js; the reset follows the ResetForm action of PDF 32000-1 12.7.5.3.
// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code; Apache-2.0 pdf.js is the model, no pdf.js code is copied.
//
// What it does: the values a caller sets through <see cref="AcroForm.SetValue(string, object)"/> live here, next to the
// document, not in the file: the widgets read them to draw their generated appearance (WidgetAppearance*.cs) and
// <see cref="AcroForm.CreateChangeSet"/> writes them (FormSaver.cs). A value equal to the one in the file is not kept, so
// <see cref="AcroForm.IsModified"/> is true only for fields that really differ.
//
// Values: text and combo box fields take a string; list boxes a string, or a string[] when MultiSelect is set; check boxes the
// export value of one of their widgets or "Off"; radio buttons the button value of one of their widgets or "Off".
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Forms
{
    public sealed partial class AcroForm
    {
        private readonly object _valuesLock = new object();
        private readonly Dictionary<string, FormValueEntry> _values = new Dictionary<string, FormValueEntry>();

        internal FormValueEntry GetEntry(string widgetId)
        {
            lock (_valuesLock)
            {
                FormValueEntry entry;
                return widgetId != null && _values.TryGetValue(widgetId, out entry) ? entry : null;
            }
        }

        internal void SetEntry(string widgetId, FormValueEntry entry)
        {
            lock (_valuesLock)
            {
                if (entry == null) _values.Remove(widgetId);
                else _values[widgetId] = entry;
            }
        }

        internal List<KeyValuePair<string, FormValueEntry>> Entries()
        {
            lock (_valuesLock) return new List<KeyValuePair<string, FormValueEntry>>(_values);
        }

        /// <summary>True when a value was changed through the API and differs from the one in the document.</summary>
        public bool IsModified
        {
            get { lock (_valuesLock) return _values.Count > 0; }
        }

        /// <summary>True when a value of one of the fields named <paramref name="fieldFullName"/> was changed.</summary>
        public bool IsFieldModified(string fieldFullName)
        {
            foreach (AcroFormField field in Fields)
            {
                if (field.FullName != fieldFullName) continue;
                foreach (FieldWidget w in field.Widgets)
                {
                    WidgetAnnotation a = w.Annotation;
                    if (a != null && GetEntry(a.Id) != null) return true;
                }
            }
            return false;
        }

        /// <summary>Forgets every value set through the API (the document is as it was loaded).</summary>
        public void ClearValues()
        {
            lock (_valuesLock) _values.Clear();
        }

        // ---- setting ----

        /// <summary>
        /// Sets the value of the field(s) named <paramref name="fieldFullName"/> (see the class remarks for the value types).
        /// </summary>
        /// <exception cref="ArgumentException">There is no such field, or the value has the wrong type, is not one of the
        /// options of a choice or one of the states of a button, or is longer than /MaxLen.</exception>
        /// <exception cref="InvalidOperationException">The field is read-only, or has no value (push button, signature).</exception>
        public void SetValue(string fieldFullName, object value)
        {
            if (fieldFullName == null) throw new ArgumentException("The field name is missing.", "fieldFullName");
            var matches = new List<AcroFormField>();
            foreach (AcroFormField f in Fields) if (f.FullName == fieldFullName) matches.Add(f);
            if (matches.Count == 0) throw new ArgumentException("There is no field named \"" + fieldFullName + "\".", "fieldFullName");
            var plans = new List<List<KeyValuePair<WidgetAnnotation, FormValueEntry>>>();
            foreach (AcroFormField f in matches) plans.Add(PlanSet(FieldInfo.Of(f), null, value));
            foreach (var plan in plans) Commit(plan);
        }

        /// <summary>Sets the value of a field (see <see cref="SetValue(string, object)"/>).</summary>
        public void SetValue(AcroFormField field, object value)
        {
            if (field == null) throw new ArgumentNullException("field");
            Commit(PlanSet(FieldInfo.Of(field), null, value));
        }

        /// <summary>
        /// Sets the value through one widget: for a check box the state of that widget, for the other kinds the value of its
        /// field (a radio button selects it and clears the others).
        /// </summary>
        public void SetValue(WidgetAnnotation widget, object value)
        {
            if (widget == null) throw new ArgumentNullException("widget");
            Commit(PlanSet(FieldInfo.Of(this, widget), widget, value));
        }

        private sealed class FieldInfo
        {
            public string Name;
            public AcroFormFieldKind Kind;
            public bool ReadOnly;
            public int Flags;
            public List<WidgetAnnotation> Widgets = new List<WidgetAnnotation>();

            public static FieldInfo Of(AcroFormField field)
            {
                var info = new FieldInfo { Name = field.FullName, Kind = field.Kind, ReadOnly = field.ReadOnly, Flags = field.Flags };
                foreach (FieldWidget w in field.Widgets)
                {
                    WidgetAnnotation a = w.Annotation;
                    // A widget whose own type disagrees with the field's (a damaged /FT) has no value of this kind.
                    if (a != null && Matches(info.Kind, a)) info.Widgets.Add(a);
                }
                return info;
            }

            public static bool Matches(AcroFormFieldKind kind, WidgetAnnotation widget)
            {
                switch (kind)
                {
                    case AcroFormFieldKind.Text: return widget is TextWidgetAnnotation;
                    case AcroFormFieldKind.ComboBox:
                    case AcroFormFieldKind.ListBox: return widget is ChoiceWidgetAnnotation;
                    case AcroFormFieldKind.CheckBox:
                    case AcroFormFieldKind.RadioButton: return widget is ButtonWidgetAnnotation;
                    default: return true;
                }
            }

            public static FieldInfo Of(AcroForm form, WidgetAnnotation widget)
            {
                foreach (AcroFormField field in form.Fields)
                {
                    foreach (FieldWidget w in field.Widgets)
                    {
                        bool same = (w.Ref != null && widget.Ref != null && Primitives.IsRefsEqual(w.Ref, widget.Ref)) || ReferenceEquals(w.Dict, widget.Dict);
                        if (same) return Of(field);
                    }
                }
                return new FieldInfo
                {
                    Name = widget.FieldName,
                    Kind = widget.Kind,
                    ReadOnly = widget.ReadOnly,
                    Flags = widget.FieldFlags,
                    Widgets = new List<WidgetAnnotation> { widget },
                };
            }
        }

        private static string FieldLabel(FieldInfo info)
        {
            return "\"" + info.Name + "\"";
        }

        // Validates the value and returns the entries to store; nothing is stored here.
        private List<KeyValuePair<WidgetAnnotation, FormValueEntry>> PlanSet(FieldInfo info, WidgetAnnotation through, object value)
        {
            if (info.Widgets.Count == 0) throw new InvalidOperationException("The field " + FieldLabel(info) + " has no widget.");
            switch (info.Kind)
            {
                case AcroFormFieldKind.Text:
                case AcroFormFieldKind.ComboBox:
                case AcroFormFieldKind.ListBox:
                case AcroFormFieldKind.CheckBox:
                case AcroFormFieldKind.RadioButton:
                    break;
                default:
                    throw new InvalidOperationException("The field " + FieldLabel(info) + " (" + info.Kind + ") has no value to set.");
            }
            if (info.ReadOnly) throw new InvalidOperationException("The field " + FieldLabel(info) + " is read-only.");
            if (through != null && !FieldInfo.Matches(info.Kind, through)) throw new InvalidOperationException("The widget is not a " + info.Kind + " widget.");

            var plan = new List<KeyValuePair<WidgetAnnotation, FormValueEntry>>();
            switch (info.Kind)
            {
                case AcroFormFieldKind.Text:
                    {
                        string text = value as string;
                        if (text == null) throw new ArgumentException("A text field takes a string, not " + TypeName(value) + ".", "value");
                        var first = (TextWidgetAnnotation)info.Widgets[0];
                        if (first.MaxLen > 0 && text.Length > first.MaxLen)
                        {
                            throw new ArgumentException("The value of " + FieldLabel(info) + " has " + text.Length + " characters, the maximum is " + first.MaxLen + ".", "value");
                        }
                        foreach (WidgetAnnotation w in info.Widgets) plan.Add(Pair(w, new FormValueEntry { Value = text }));
                        break;
                    }
                case AcroFormFieldKind.ComboBox:
                case AcroFormFieldKind.ListBox:
                    {
                        var first = (ChoiceWidgetAnnotation)info.Widgets[0];
                        bool multi = first.MultiSelect && !first.Combo;
                        List<string> values = ChoiceValues(value, info);
                        if (!multi && values.Count > 1) throw new ArgumentException("The field " + FieldLabel(info) + " does not allow multiple selections.", "value");
                        if (!(first.Combo && first.Editable))
                        {
                            foreach (string v in values)
                            {
                                if (v.Length == 0 && !multi) continue;
                                if (!HasOption(first, v)) throw new ArgumentException("\"" + v + "\" is not one of the options of " + FieldLabel(info) + ".", "value");
                            }
                        }
                        object stored = multi ? (object)values.ToArray() : (values.Count > 0 ? values[0] : string.Empty);
                        foreach (WidgetAnnotation w in info.Widgets) plan.Add(Pair(w, new FormValueEntry { Value = stored }));
                        break;
                    }
                case AcroFormFieldKind.CheckBox:
                    {
                        string state = ButtonState(value, info, through);
                        var buttons = new List<ButtonWidgetAnnotation>();
                        foreach (WidgetAnnotation w in info.Widgets) buttons.Add((ButtonWidgetAnnotation)w);
                        if (state != "Off")
                        {
                            bool found = false;
                            foreach (ButtonWidgetAnnotation b in buttons)
                            {
                                if (b.ExportValue == state && (through == null || ReferenceEquals(through, b))) found = true;
                            }
                            if (!found) throw new ArgumentException("\"" + state + "\" is not an export value of " + FieldLabel(info) + " (or \"Off\").", "value");
                        }
                        foreach (ButtonWidgetAnnotation b in buttons)
                        {
                            if (through != null && !ReferenceEquals(through, b)) continue;
                            plan.Add(Pair(b, new FormValueEntry { Value = state != "Off" && b.ExportValue == state }));
                        }
                        break;
                    }
                case AcroFormFieldKind.RadioButton:
                    {
                        string state = ButtonState(value, info, through);
                        var buttons = new List<ButtonWidgetAnnotation>();
                        foreach (WidgetAnnotation w in info.Widgets) buttons.Add((ButtonWidgetAnnotation)w);
                        if (through != null && value is bool)
                        {
                            // One widget of a group: it goes on (the widgets with another button value go off) or off, nothing else changes.
                            var me = (ButtonWidgetAnnotation)through;
                            bool on = (bool)value;
                            if (on && me.ButtonValue == null) throw new ArgumentException("The widget has no button value to select.", "value");
                            foreach (ButtonWidgetAnnotation b in buttons)
                            {
                                if (ReferenceEquals(b, me)) plan.Add(Pair(b, new FormValueEntry { Value = on }));
                                else if (on && b.ButtonValue != me.ButtonValue) plan.Add(Pair(b, new FormValueEntry { Value = false }));
                            }
                            break;
                        }
                        bool found = state == "Off";
                        foreach (ButtonWidgetAnnotation b in buttons)
                        {
                            if (b.ButtonValue != null && b.ButtonValue == state && (through == null || ReferenceEquals(through, b))) found = true;
                        }
                        if (!found) throw new ArgumentException("\"" + state + "\" is not a button value of " + FieldLabel(info) + " (or \"Off\").", "value");
                        bool unison = (info.Flags & AnnotationFieldFlag.RadiosInUnison) != 0;
                        bool selected = false;
                        foreach (ButtonWidgetAnnotation b in buttons)
                        {
                            // Without RadiosInUnison one button is on: the one the value was set through, else the first with that value.
                            bool on = state != "Off" && b.ButtonValue == state && (unison || (through != null ? ReferenceEquals(through, b) : !selected));
                            if (on) selected = true;
                            plan.Add(Pair(b, new FormValueEntry { Value = on }));
                        }
                        break;
                    }
            }
            return plan;
        }

        private static KeyValuePair<WidgetAnnotation, FormValueEntry> Pair(WidgetAnnotation w, FormValueEntry e)
        {
            return new KeyValuePair<WidgetAnnotation, FormValueEntry>(w, e);
        }

        private static string TypeName(object value)
        {
            return value == null ? "null" : value.GetType().Name;
        }

        private static List<string> ChoiceValues(object value, FieldInfo info)
        {
            var s = value as string;
            if (s != null) return new List<string> { s };
            var strings = value as IEnumerable<string>;
            if (strings != null) return new List<string>(strings);
            throw new ArgumentException("A choice field takes a string or a string[], not " + TypeName(value) + ".", "value");
        }

        private static bool HasOption(ChoiceWidgetAnnotation choice, string exportValue)
        {
            foreach (FieldOption o in choice.Options) if (o.ExportValue == exportValue) return true;
            return false;
        }

        private static string ButtonState(object value, FieldInfo info, WidgetAnnotation through)
        {
            var s = value as string;
            if (s != null) return s;
            if (value is bool)
            {
                if (!(bool)value) return "Off";
                var own = through as ButtonWidgetAnnotation;
                if (own != null) return (own.CheckBox ? own.ExportValue : own.ButtonValue) ?? "Off";
                foreach (WidgetAnnotation w in info.Widgets)
                {
                    var b = (ButtonWidgetAnnotation)w;
                    string on = b.CheckBox ? b.ExportValue : b.ButtonValue;
                    if (on != null) return on;
                }
                return "Off";
            }
            throw new ArgumentException("A button field takes a string (a state or \"Off\"), not " + TypeName(value) + ".", "value");
        }

        // Stores the entries that differ from the file, drops those that do not.
        private void Commit(List<KeyValuePair<WidgetAnnotation, FormValueEntry>> plan)
        {
            lock (_valuesLock)
            {
                foreach (var pair in plan)
                {
                    if (MatchesDocument(pair.Key, pair.Value)) _values.Remove(pair.Key.Id);
                    else _values[pair.Key.Id] = pair.Value;
                }
            }
        }

        // Whether the entry says what the file already says.
        internal static bool MatchesDocument(WidgetAnnotation w, FormValueEntry e)
        {
            if (e.Rotation.HasValue && e.Rotation.Value != w.Rotation) return false;
            var button = w as ButtonWidgetAnnotation;
            if (button != null) return e.Value is bool && (bool)e.Value == button.IsChecked;
            var choice = w as ChoiceWidgetAnnotation;
            if (choice != null)
            {
                List<string> values = WidgetAnnotation.ValuesOf(e.Value);
                List<string> original = WidgetAnnotation.ValuesOf(choice.FieldValue);
                if (values.Count != original.Count) return false;
                for (int i = 0; i < values.Count; i++) if (values[i] != original[i]) return false;
                IList<int> indices = ChoiceWidgetAnnotation.GetOptionIndices(choice.Options, values, e.Indices);
                if (indices.Count != choice.SelectedIndices.Count) return false;
                for (int i = 0; i < indices.Count; i++) if (indices[i] != choice.SelectedIndices[i]) return false;
                return true;
            }
            return e.Value is string && (string)e.Value == (w.FieldValue as string ?? string.Empty);
        }

        // ---- reading ----

        /// <summary>The value of the (first) field named <paramref name="fieldFullName"/>; see <see cref="GetValue(AcroFormField)"/>.</summary>
        public object GetValue(string fieldFullName)
        {
            AcroFormField field = FindField(fieldFullName);
            if (field == null) throw new ArgumentException("There is no field named \"" + fieldFullName + "\".", "fieldFullName");
            return GetValue(field);
        }

        /// <summary>
        /// The current value (a changed one when set through the API): a string for text, combo boxes and single selection list
        /// boxes ("" when nothing is selected), a string[] for multiple selection list boxes, the on state (export or button value) or
        /// "Off" for check boxes and radio buttons. Null for fields without a value.
        /// </summary>
        public object GetValue(AcroFormField field)
        {
            if (field == null) throw new ArgumentNullException("field");
            return ValueOf(FieldInfo.Of(field));
        }

        /// <summary>The value of the field of a widget (see <see cref="GetValue(AcroFormField)"/>).</summary>
        public object GetValue(WidgetAnnotation widget)
        {
            if (widget == null) throw new ArgumentNullException("widget");
            return ValueOf(FieldInfo.Of(this, widget));
        }

        // Whether some button of the field of the widget is on (a changed state or else the one in the document).
        internal bool IsAnyButtonOn(WidgetAnnotation widget)
        {
            foreach (WidgetAnnotation w in FieldInfo.Of(this, widget).Widgets)
            {
                var b = w as ButtonWidgetAnnotation;
                if (b == null) continue;
                FormValueEntry e = GetEntry(b.Id);
                if (e != null && e.Value is bool ? (bool)e.Value : b.IsChecked) return true;
            }
            return false;
        }

        private object ValueOf(FieldInfo info)
        {
            if (info.Widgets.Count == 0) return null;
            switch (info.Kind)
            {
                case AcroFormFieldKind.Text:
                    {
                        FormValueEntry e = GetEntry(info.Widgets[0].Id);
                        return e != null ? (string)e.Value : ((TextWidgetAnnotation)info.Widgets[0]).Value;
                    }
                case AcroFormFieldKind.ComboBox:
                case AcroFormFieldKind.ListBox:
                    {
                        var first = (ChoiceWidgetAnnotation)info.Widgets[0];
                        FormValueEntry e = GetEntry(first.Id);
                        List<string> values = e != null ? WidgetAnnotation.ValuesOf(e.Value) : new List<string>(first.SelectedValues);
                        if (first.MultiSelect && !first.Combo) return values.ToArray();
                        return values.Count > 0 ? values[0] : string.Empty;
                    }
                case AcroFormFieldKind.CheckBox:
                case AcroFormFieldKind.RadioButton:
                    foreach (WidgetAnnotation w in info.Widgets)
                    {
                        var b = (ButtonWidgetAnnotation)w;
                        FormValueEntry e = GetEntry(b.Id);
                        bool on = e != null && e.Value is bool ? (bool)e.Value : b.IsChecked;
                        if (on) return (b.CheckBox ? b.ExportValue : b.ButtonValue) ?? "Off";
                    }
                    return "Off";
                default:
                    return null;
            }
        }

        // ---- reset ----

        /// <summary>
        /// The ResetForm action: sets the fields to their default values (/DV; empty text, no selection or "Off" without one).
        /// Without <paramref name="fields"/> every field is reset. <paramref name="fields"/> are full field names, a name also
        /// selects the fields below it ("a" selects "a.b"); with <paramref name="exclude"/> (the Include/Exclude flag of the action)
        /// every field but those is reset. Read-only fields are reset too (read-only guards edits through SetValue only); push buttons and signatures are left alone. Unknown names are ignored.
        /// </summary>
        public void ResetForm(IEnumerable<string> fields = null, bool exclude = false)
        {
            List<string> names = fields != null ? new List<string>(fields) : new List<string>();
            bool all = fields == null;
            foreach (AcroFormField field in Fields)
            {
                if (!all)
                {
                    bool listed = IsListed(field.FullName, names);
                    if (listed == exclude) continue;
                }
                FieldInfo info = FieldInfo.Of(field);
                // PDF 32000-1 12.7.5.3 and pdf.js reset read-only fields too: the read-only check is for the user's edits (SetValue).
                if (info.Widgets.Count == 0) continue;
                var plan = PlanReset(info);
                if (plan != null) Commit(plan);
            }
        }

        private static bool IsListed(string fullName, List<string> names)
        {
            foreach (string n in names)
            {
                if (fullName == n || fullName.StartsWith(n + ".", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private List<KeyValuePair<WidgetAnnotation, FormValueEntry>> PlanReset(FieldInfo info)
        {
            var plan = new List<KeyValuePair<WidgetAnnotation, FormValueEntry>>();
            switch (info.Kind)
            {
                case AcroFormFieldKind.Text:
                    foreach (WidgetAnnotation w in info.Widgets)
                    {
                        plan.Add(Pair(w, new FormValueEntry { Value = w.DefaultFieldValue as string ?? string.Empty }));
                    }
                    return plan;
                case AcroFormFieldKind.ComboBox:
                case AcroFormFieldKind.ListBox:
                    foreach (WidgetAnnotation w in info.Widgets)
                    {
                        var choice = (ChoiceWidgetAnnotation)w;
                        List<string> values = WidgetAnnotation.ValuesOf(w.DefaultFieldValue);
                        object stored = choice.MultiSelect && !choice.Combo ? (object)values.ToArray() : (values.Count > 0 ? values[0] : string.Empty);
                        plan.Add(Pair(w, new FormValueEntry { Value = stored }));
                    }
                    return plan;
                case AcroFormFieldKind.CheckBox:
                case AcroFormFieldKind.RadioButton:
                    {
                        bool unison = (info.Flags & AnnotationFieldFlag.RadiosInUnison) != 0;
                        bool selected = false;
                        foreach (WidgetAnnotation w in info.Widgets)
                        {
                            var b = (ButtonWidgetAnnotation)w;
                            string state = b.DefaultFieldValue as string;
                            string mine = b.CheckBox ? b.ExportValue : b.ButtonValue;
                            bool on = state != null && state != "Off" && mine == state && (b.CheckBox || unison || !selected);
                            if (on) selected = true;
                            plan.Add(Pair(b, new FormValueEntry { Value = on }));
                        }
                        return plan;
                    }
                default:
                    return null;
            }
        }
    }
}
