// Ported from pdf.js src/core/annotation.js (Annotation.getFieldObject, TextWidgetAnnotation.getFieldObject,
// ButtonWidgetAnnotation.getFieldObject, ChoiceWidgetAnnotation.getFieldObject, SignatureWidgetAnnotation.getFieldObject)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the field actions (/AA, /A JavaScript), the date/time format hints of text fields and the push button
// destinations (scripting and display layer data).
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>An option of a choice field: the value exported and the text shown.</summary>
    public sealed class FieldOption
    {
        public FieldOption(string exportValue, string displayValue)
        {
            ExportValue = exportValue;
            DisplayValue = displayValue;
        }

        public string ExportValue { get; private set; }

        public string DisplayValue { get; private set; }

        public override string ToString()
        {
            return ExportValue + "=" + DisplayValue;
        }

        public override bool Equals(object obj)
        {
            var other = obj as FieldOption;
            return other != null && other.ExportValue == ExportValue && other.DisplayValue == DisplayValue;
        }

        public override int GetHashCode()
        {
            return (ExportValue ?? string.Empty).GetHashCode() ^ (DisplayValue ?? string.Empty).GetHashCode();
        }
    }

    /// <summary>
    /// The field data pdf.js sends to its scripting sandbox for one entry of the /Fields tree (<c>fieldObjects</c>):
    /// the shape of <c>getFieldObject()</c>. A property that pdf.js leaves out of an object type is null/default here.
    /// </summary>
    public sealed class FieldObject
    {
        /// <summary>The annotation id, the reference string ("12R").</summary>
        public string Id { get; internal set; }

        /// <summary>The fully qualified name (/T of the dictionary and its ancestors joined with ".").</summary>
        public string Name { get; internal set; }

        /// <summary>"text", "checkbox", "radiobutton", "button", "combobox", "listbox", "signature" or "" (a container).</summary>
        public string Type { get; internal set; }

        /// <summary>A string, a list of strings (<c>List&lt;object&gt;</c>/<c>List&lt;string&gt;</c>) or null.</summary>
        public object Value { get; internal set; }

        public object DefaultValue { get; internal set; }

        /// <summary>The export value of a check box or radio button (string), else null.</summary>
        public object ExportValues { get; internal set; }

        /// <summary>!ReadOnly. Not set for signatures and containers.</summary>
        public bool Editable { get; internal set; }

        public bool Hidden { get; internal set; }

        public bool ReadOnly { get; internal set; }

        public bool Required { get; internal set; }

        public double[] Rect { get; internal set; }

        /// <summary>The page index, -1 when the page of the field is unknown.</summary>
        public int Page { get; internal set; }

        public int Rotation { get; internal set; }

        public byte[] StrokeColor { get; internal set; }

        public byte[] FillColor { get; internal set; }

        public bool MultiLine { get; internal set; }

        public bool Password { get; internal set; }

        public int CharLimit { get; internal set; }

        public bool Comb { get; internal set; }

        /// <summary>The options of a combo or list box, else null.</summary>
        public IList<FieldOption> Items { get; internal set; }

        public bool MultipleSelection { get; internal set; }

        /// <summary>The number of selected values of a choice field.</summary>
        public int NumItems { get; internal set; }

        /// <summary>The indices of the selected options of a choice field.</summary>
        public IList<int> SelectedIndices { get; internal set; }

        /// <summary>The ids of the child references of a container.</summary>
        public IList<string> KidIds { get; internal set; }
    }
}
