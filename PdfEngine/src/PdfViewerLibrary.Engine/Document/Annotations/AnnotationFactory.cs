// Ported from pdf.js src/core/annotation.js (AnnotationFactory._create, reduced to the data every annotation
// type shares) and src/core/document.js (Page.#parsedAnnotations, Page.getOperatorList annotation part)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Widgets are dispatched to the field classes of Forms/ (pdf.js: TextWidget, ButtonWidget, ChoiceWidget, SignatureWidget).
// Left out: the other per-type subclasses (every other type is modelled by <see cref="Annotation"/>), generated appearances,
// new/edited annotations, the async worker plumbing (field collection is in Forms/AcroForm).
using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;

namespace PdfViewerLibrary.Engine.Document.Annotations
{
    /// <summary>Creates the <see cref="Annotation"/> of an annotation dictionary.</summary>
    public static class AnnotationFactory
    {
        private static readonly string[] KnownSubtypes =
        {
            "Link", "Text", "Widget", "Popup", "FreeText", "Line", "Square", "Circle", "PolyLine", "Polygon", "Caret",
            "Ink", "Highlight", "Underline", "Squiggly", "StrikeOut", "Stamp", "FileAttachment", "RichMedia", "Screen", "Sound",
        };

        /// <summary>
        /// The annotation of <paramref name="annotRef"/> (a reference or an inlined dictionary), or null when it is not a
        /// dictionary. A missing or unknown /Subtype gives a base <see cref="Annotation"/> (with a warning).
        /// </summary>
        /// <param name="page">The page the annotation is on.</param>
        /// <param name="annotRef">The /Annots entry.</param>
        /// <param name="localId">The number used for the id of an inlined dictionary ("annot_p{pageIndex}_N").</param>
        public static Annotation Create(Page page, object annotRef, int localId)
        {
            if (page == null) throw new ArgumentNullException("page");
            var dict = page.Xref.FetchIfRef(annotRef) as Dict;
            if (dict == null) return null;

            var subtypeName = dict.Get("Subtype") as Name;
            string subtype = subtypeName != null ? subtypeName.Value : null;
            var reference = annotRef as Ref;
            string id = reference != null ? reference.ToString() : "annot_p" + page.PageIndex + "_" + localId;
            bool known = subtype != null && Array.IndexOf(KnownSubtypes, subtype) >= 0;
            if (subtype == null)
            {
                PdfLog.Warn("Annotation is missing the required /Subtype.");
            }
            else if (!known)
            {
                PdfLog.Warn("Unimplemented annotation type \"" + subtype + "\", falling back to base annotation.");
            }
            if (subtype == "Widget")
            {
                Catalog catalog = page.Catalog;
                return WidgetAnnotation.Create(page, dict, reference, id, catalog != null ? catalog.AcroForm : null);
            }
            return new Annotation(page, dict, reference, id, subtype, known);
        }
    }
}
