// Ported from pdf.js src/core/annotation.js (AnnotationFactory widget dispatch, WidgetAnnotation: constructor,
// _decodeFormValue, hasFieldFlag, getFieldObject; Annotation._constructFieldName) and src/core/core_utils.js
// (getInheritableProperty) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the field actions (/AA), generated appearances, annotation storage, saving and
// scripting. An explicit PDF null and a missing key are indistinguishable in <see cref="Dict"/>, so a /V null does not
// stop the inheritance lookup the way it does in pdf.js.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>
    /// A widget annotation together with the data of the field it belongs to (read through the field tree like
    /// pdf.js: every inheritable entry comes from the nearest /Parent that has it). Subclasses exist per /FT.
    /// </summary>
    public partial class WidgetAnnotation : Annotation
    {
        private readonly AcroForm _form;
        private readonly Dict _acroFormDict;
        private Dict _mergedResources;
        private bool _mergedResourcesRead;

        protected internal WidgetAnnotation(Page page, Dict dict, Ref annotRef, string id, AcroForm form)
            : base(page, dict, annotRef, id, "Widget", true)
        {
            _form = form;
            _acroFormDict = form != null ? form.Dict : Dict.Empty;
            FieldPageIndex = page.PageIndex;

            FieldName = AcroForm.ConstructFieldName(dict);

            var fieldType = Inherit("FT") as Name;
            FieldType = fieldType != null ? fieldType.Value : null;

            DefaultFieldValue = DecodeFormValue(Inherit("DV", true));

            object fieldValue = Inherit("V", true);
            if (fieldValue != null)
            {
                FieldValue = DecodeFormValue(fieldValue);
            }
            else
            {
                XfaDatasets datasets = form != null ? form.XfaDatasets : null;
                if (datasets != null && Title.Length > 0)
                {
                    // The value of an XFA form comes from its datasets, found by the /T of the widget (a string or a list).
                    FieldValue = datasets.GetValue(Title);
                }
                else
                {
                    // Some non-text fields rely on /DV when /V is missing (pdf.js issue 13823).
                    FieldValue = FieldType == "Tx" ? null : DefaultFieldValue;
                }
            }

            AlternativeText = dict.Get("TU") is string ? PdfStringUtils.StringToPdfString((string)dict.Get("TU")) : string.Empty;

            object da = Inherit("DA");
            if (!IsTruthy(da)) da = _acroFormDict.Get("DA");
            DefaultAppearance = da as string ?? string.Empty;

            LocalResources = Inherit("DR") as Dict;
            AcroFormResources = _acroFormDict.Get("DR") as Dict;

            object flags = Inherit("Ff");
            FieldFlags = PdfNumber.IsInteger(flags) && PdfNumber.ToDouble(flags) >= 0 ? ToInt32Bits(PdfNumber.ToDouble(flags)) : 0;

            Password = HasFieldFlag(AnnotationFieldFlag.Password);
            ReadOnly = HasFieldFlag(AnnotationFieldFlag.ReadOnly);
            Required = HasFieldFlag(AnnotationFieldFlag.Required);
            Hidden = HasFlag(AnnotationFlag.Hidden) || HasFlag(AnnotationFlag.NoView);
        }

        /// <summary>The form this widget belongs to, or null when the document has no /AcroForm.</summary>
        public AcroForm Form { get { return _form; } }

        /// <summary>The fully qualified field name, the /T parts of the field and its ancestors joined with ".".</summary>
        public string FieldName { get; private set; }

        /// <summary>The inherited /FT name ("Tx", "Btn", "Ch", "Sig"), or null.</summary>
        public string FieldType { get; private set; }

        /// <summary>The inherited /Ff bits (<see cref="AnnotationFieldFlag"/>); 0 when absent or invalid.</summary>
        public int FieldFlags { get; private set; }

        /// <summary>The /TU text (tooltip), decoded; empty when absent.</summary>
        public string AlternativeText { get; private set; }

        /// <summary>
        /// The decoded inherited /V: a string, a list of strings (<c>List&lt;object&gt;</c>) or null. Text fields: always a
        /// string. Choice fields: always a list. Check boxes and radio buttons: the state name. Signatures: null.
        /// </summary>
        public object FieldValue { get; protected set; }

        /// <summary>The decoded inherited /DV (like <see cref="FieldValue"/>; check boxes and radio buttons: "Off" when absent).</summary>
        public object DefaultFieldValue { get; protected set; }

        public bool ReadOnly { get; private set; }

        public bool Required { get; private set; }

        /// <summary>Hidden or NoView widget flag (a text field with /PMD is hidden too).</summary>
        public bool Hidden { get; protected set; }

        public bool Password { get; private set; }

        /// <summary>The page index of the widget as the form reports it (the page it is on, or -1).</summary>
        public int FieldPageIndex { get; internal set; }

        /// <summary>The default appearance string: the inherited /DA, else the AcroForm's /DA, else "".</summary>
        public string DefaultAppearance { get; private set; }

        /// <summary>The inherited /DR resources of the field, or null.</summary>
        public Dict LocalResources { get; private set; }

        /// <summary>The AcroForm's /DR resources, or null.</summary>
        public Dict AcroFormResources { get; private set; }

        /// <summary>The /MK appearance characteristics dictionary, or null.</summary>
        public Dict AppearanceCharacteristics { get { return Dict.Get("MK") as Dict; } }

        /// <summary>The field resources merged as pdf.js does: /DR of the field, the appearance /Resources, the AcroForm /DR.</summary>
        public Dict MergedResources
        {
            get
            {
                if (!_mergedResourcesRead)
                {
                    Dict appearanceResources = Appearance != null && Appearance.Dict != null ? Appearance.Dict.Get("Resources") as Dict : null;
                    _mergedResources = Dict.Merge(Page.Xref, new object[] { LocalResources, appearanceResources, AcroFormResources }, true);
                    _mergedResourcesRead = true;
                }
                return _mergedResources;
            }
        }

        /// <summary>What kind of control the widget is.</summary>
        public virtual AcroFormFieldKind Kind { get { return AcroFormFieldKind.Unknown; } }

        public bool HasFieldFlag(int flag)
        {
            return (FieldFlags & flag) != 0;
        }

        /// <summary>The field data of pdf.js (<c>getFieldObject()</c>), or null for a widget of an unknown field type.</summary>
        public virtual FieldObject GetFieldObject()
        {
            return null;
        }

        // The members shared by every field object.
        internal FieldObject NewFieldObject(string type)
        {
            return new FieldObject
            {
                Id = Id,
                Name = FieldName,
                Type = type,
                Editable = !ReadOnly,
                ReadOnly = ReadOnly,
                Required = Required,
                Hidden = Hidden,
                Rect = Rect,
                Page = FieldPageIndex,
                Rotation = Rotation,
                StrokeColor = BorderColor,
                FillColor = BackgroundColor,
            };
        }

        internal void AddAnnotationFlag(int flag)
        {
            AddFlag(flag);
        }

        /// <summary>The widget of <paramref name="dict"/>: the subclass of its inherited /FT.</summary>
        internal static WidgetAnnotation Create(Page page, Dict dict, Ref annotRef, string id, AcroForm form)
        {
            if (form != null && annotRef != null)
            {
                // pdf.js: a widget listed in /Fields without /Parent takes the field that lists it as its parent.
                Ref parent = form.GetOrphanParent(annotRef);
                if (parent != null) dict.Set("Parent", parent);
            }
            var ft = DocumentUtils.GetInheritableProperty(dict, "FT") as Name;
            switch (ft != null ? ft.Value : null)
            {
                case "Tx": return new TextWidgetAnnotation(page, dict, annotRef, id, form);
                case "Btn": return new ButtonWidgetAnnotation(page, dict, annotRef, id, form);
                case "Ch": return new ChoiceWidgetAnnotation(page, dict, annotRef, id, form);
                case "Sig": return new SignatureWidgetAnnotation(page, dict, annotRef, id, form);
            }
            PdfLog.Warn("Unimplemented widget field type \"" + (ft != null ? ft.Value : "null") + "\", falling back to base field type.");
            return new WidgetAnnotation(page, dict, annotRef, id, form);
        }

        // The nearest value of key in the field and its ancestors (pdf.js getInheritableProperty).
        internal object Inherit(string key, bool getArray = false)
        {
            return DocumentUtils.GetInheritableProperty(Dict, key, getArray);
        }

        // pdf.js _decodeFormValue: names and strings decode to strings, arrays to the list of their decoded non-null
        // items (null when none), anything else to null.
        internal static object DecodeFormValue(object formValue)
        {
            var list = formValue as List<object>;
            if (list != null)
            {
                var result = new List<object>();
                foreach (object item in list)
                {
                    object decoded = DecodeFormValue(item);
                    if (decoded != null) result.Add(decoded);
                }
                return result.Count > 0 ? result : null;
            }
            var name = formValue as Name;
            if (name != null) return name.Value;
            var s = formValue as string;
            if (s != null) return PdfStringUtils.StringToPdfString(s);
            return null;
        }

        // JavaScript truthiness of a PDF value.
        internal static bool IsTruthy(object value)
        {
            if (value == null) return false;
            var s = value as string;
            if (s != null) return s.Length > 0;
            if (value is bool) return (bool)value;
            if (PdfNumber.IsNumber(value)) return PdfNumber.ToDouble(value) != 0;
            return true;
        }

        // JavaScript ToInt32 of a non-negative integral number.
        internal static int ToInt32Bits(double d)
        {
            if (d < 0 || d >= 9.0e18) return 0;
            return unchecked((int)(long)d);
        }
    }
}
