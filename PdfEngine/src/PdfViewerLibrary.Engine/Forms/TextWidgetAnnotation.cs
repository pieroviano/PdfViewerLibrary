// Ported from pdf.js src/core/annotation.js (TextWidgetAnnotation: constructor, getFieldObject)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the text appearance generation, the date/time format detection from the field actions, the text content
// of the appearance and the own-canvas decision (display layer data).
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>A text field widget (/FT /Tx).</summary>
    public sealed class TextWidgetAnnotation : WidgetAnnotation
    {
        internal TextWidgetAnnotation(Page page, Dict dict, Ref annotRef, string id, AcroForm form)
            : base(page, dict, annotRef, id, form)
        {
            if (dict.Has("PMD"))
            {
                // A barcode field: it is not supported, so it is hidden (the spec does not define /PMD).
                AddAnnotationFlag(AnnotationFlag.Hidden);
                Hidden = true;
                PdfLog.Warn("Barcodes are not supported");
            }

            // The field value is always a string.
            if (!(FieldValue is string)) FieldValue = string.Empty;

            TextAlignment = GetAlignment(Inherit("Q"));
            if (TextAlignment == null && form != null) TextAlignment = GetAlignment(form.Dict.Get("Q"));

            object maxLen = Inherit("MaxLen");
            MaxLen = PdfNumber.IsInteger(maxLen) && PdfNumber.ToDouble(maxLen) >= 0 ? PdfNumber.ToInt(maxLen) : 0;

            MultiLine = HasFieldFlag(AnnotationFieldFlag.Multiline);
            Comb = HasFieldFlag(AnnotationFieldFlag.Comb) && !MultiLine && !Password
                && !HasFieldFlag(AnnotationFieldFlag.FileSelect) && MaxLen != 0;
            DoNotScroll = HasFieldFlag(AnnotationFieldFlag.DoNotScroll);
        }

        public override AcroFormFieldKind Kind { get { return AcroFormFieldKind.Text; } }

        /// <summary>The text value (empty when there is none).</summary>
        public string Value { get { return (string)FieldValue; } }

        /// <summary>The quadding (/Q) 0 left, 1 centered, 2 right: the field's, else the AcroForm's, else null.</summary>
        public int? TextAlignment { get; private set; }

        /// <summary>The inherited /MaxLen; 0 when absent or invalid.</summary>
        public int MaxLen { get; private set; }

        public bool MultiLine { get; private set; }

        /// <summary>A comb field: one character per cell, needs a /MaxLen and no multiline, password or file select flag.</summary>
        public bool Comb { get; private set; }

        public bool DoNotScroll { get; private set; }

        public override FieldObject GetFieldObject()
        {
            FieldObject o = NewFieldObject("text");
            o.Value = FieldValue;
            o.DefaultValue = IsTruthy(DefaultFieldValue) ? DefaultFieldValue : string.Empty;
            o.MultiLine = MultiLine;
            o.Password = Password;
            o.CharLimit = MaxLen;
            o.Comb = Comb;
            return o;
        }

        private static int? GetAlignment(object q)
        {
            if (PdfNumber.IsInteger(q))
            {
                double d = PdfNumber.ToDouble(q);
                if (d >= 0 && d <= 2) return (int)d;
            }
            return null;
        }
    }

    /// <summary>A signature field widget (/FT /Sig).</summary>
    public sealed class SignatureWidgetAnnotation : WidgetAnnotation
    {
        internal SignatureWidgetAnnotation(Page page, Dict dict, Ref annotRef, string id, AcroForm form)
            : base(page, dict, annotRef, id, form)
        {
            // The /V is a signature dictionary (not serializable): it is not a field value.
            HasValue = Inherit("V") is Dict;
            FieldValue = null;
        }

        public override AcroFormFieldKind Kind { get { return AcroFormFieldKind.Signature; } }

        /// <summary>True when the field has a /V signature dictionary (it is signed).</summary>
        public bool HasValue { get; private set; }

        public override FieldObject GetFieldObject()
        {
            return new FieldObject { Id = Id, Type = "signature", Page = FieldPageIndex };
        }
    }
}
