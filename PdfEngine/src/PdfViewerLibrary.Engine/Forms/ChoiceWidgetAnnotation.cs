// Ported from pdf.js src/core/annotation.js (ChoiceWidgetAnnotation: constructor, #getIndices, getFieldObject) and
// src/shared/scripting_utils.js (getOptionIndices) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the list box/combo box appearance generation and saving.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>A combo box or list box widget (/FT /Ch).</summary>
    public sealed class ChoiceWidgetAnnotation : WidgetAnnotation
    {
        internal ChoiceWidgetAnnotation(Page page, Dict dict, Ref annotRef, string id, AcroForm form)
            : base(page, dict, annotRef, id, form)
        {
            // Like /V, /I is in the field dictionary (where it is saved).
            var indices = Inherit("I", true) as List<object>;
            HasIndices = indices != null && indices.Count > 0;

            // /Opt holds strings, or [export, display] arrays; both are converted to pairs. Generators make
            // annotations inherit the options from a parent (pdf.js issue 8094).
            var options = new List<FieldOption>();
            var opt = Inherit("Opt") as List<object>;
            if (opt != null)
            {
                foreach (object entry in opt)
                {
                    object option = Page.Xref.FetchIfRef(entry);
                    var pair = option as List<object>;
                    options.Add(new FieldOption(
                        DecodeFormValue(pair != null ? FetchItem(pair, 0) : option) as string,
                        DecodeFormValue(pair != null ? FetchItem(pair, 1) : option) as string));
                }
            }

            var values = new List<string>();
            if (!HasIndices)
            {
                // The value is null (nothing selected), a string or an array of strings; it is always an array here.
                AddStrings(values, FieldValue);
            }
            else
            {
                // /I has precedence over /V (Acrobat does the same, pdf.js bug 1770750).
                var selected = new List<int>();
                foreach (object index in indices)
                {
                    if (PdfNumber.IsInteger(index))
                    {
                        double d = PdfNumber.ToDouble(index);
                        if (d >= 0 && d < options.Count) selected.Add((int)d);
                    }
                }
                SelectedIndices = selected;
                foreach (int i in selected) values.Add(options[i].ExportValue);
            }
            FieldValue = values;

            // pdf.js issue 19083: a choice with a value but no options has the value as its only option.
            if (options.Count == 0 && values.Count > 0)
            {
                foreach (string value in values) options.Add(new FieldOption(value, value));
            }
            Options = options;

            // Export values may be duplicated, hence the indices (pdf.js issue 22720).
            if (SelectedIndices == null) SelectedIndices = GetOptionIndices(options, values, null);

            Combo = HasFieldFlag(AnnotationFieldFlag.Combo);
            MultiSelect = HasFieldFlag(AnnotationFieldFlag.MultiSelect);
            Editable = HasFieldFlag(AnnotationFieldFlag.Edit);
        }

        public override AcroFormFieldKind Kind { get { return Combo ? AcroFormFieldKind.ComboBox : AcroFormFieldKind.ListBox; } }

        /// <summary>True when the field has a non-empty /I (selected indices).</summary>
        public bool HasIndices { get; private set; }

        /// <summary>The options, as (export value, display value) pairs.</summary>
        public IList<FieldOption> Options { get; private set; }

        /// <summary>The selected export values (<see cref="WidgetAnnotation.FieldValue"/> as a list).</summary>
        public IList<string> SelectedValues { get { return (List<string>)FieldValue; } }

        /// <summary>The indices of the selected options (from /I, else the first options matching the value).</summary>
        public IList<int> SelectedIndices { get; private set; }

        public bool Combo { get; private set; }

        public bool MultiSelect { get; private set; }

        /// <summary>The Edit flag of a combo box: the user can type a value that is not an option.</summary>
        public bool Editable { get; private set; }

        public override FieldObject GetFieldObject()
        {
            var values = (List<string>)FieldValue;
            FieldObject o = NewFieldObject(Combo ? "combobox" : "listbox");
            o.Value = values.Count > 0 ? values[0] : null;
            o.DefaultValue = DefaultFieldValue;
            o.NumItems = values.Count;
            o.SelectedIndices = SelectedIndices;
            o.MultipleSelection = MultiSelect;
            o.Items = Options;
            return o;
        }

        private object FetchItem(List<object> list, int index)
        {
            return index < list.Count ? Page.Xref.FetchIfRef(list[index]) : null;
        }

        private static void AddStrings(List<string> target, object value)
        {
            var s = value as string;
            if (s != null)
            {
                target.Add(s);
                return;
            }
            var list = value as List<object>;
            if (list == null) return;
            foreach (object item in list)
            {
                if (item == null || item is string) target.Add((string)item);
            }
        }

        // Maps values to indices of the export values; each value matches at most one entry. The preferred indices come
        // first, then the first matching entries.
        internal static List<int> GetOptionIndices(IList<FieldOption> options, IList<string> values, IList<int> preferred)
        {
            var remaining = new List<string>(values);
            var indices = new List<int>();
            var order = new List<int>();
            if (preferred != null) order.AddRange(preferred);
            for (int i = 0; i < options.Count; i++) order.Add(i);
            foreach (int i in order)
            {
                if (i < 0 || i >= options.Count || indices.Contains(i)) continue;
                int j = remaining.IndexOf(options[i].ExportValue);
                if (j != -1)
                {
                    remaining.RemoveAt(j);
                    indices.Add(i);
                }
            }
            indices.Sort();
            return indices;
        }
    }
}
