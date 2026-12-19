// Ported from pdf.js src/shared/util.js (RenderingIntentFlag: ANY, DISPLAY, PRINT) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the annotation layer, forms, editing and save intents (ANNOTATIONS_FORMS, ANNOTATIONS_STORAGE, ANNOTATIONS_DISABLE,
// IS_EDITING, OPLIST), which belong to the browser display layer.
using System;

namespace PdfViewerLibrary.Engine.Document.Annotations
{
    /// <summary>What an operator list is built for: it decides which annotations are drawn.</summary>
    [Flags]
    public enum RenderingIntent
    {
        /// <summary>Every annotation with an appearance, whatever its flags.</summary>
        Any = 1,

        /// <summary>The screen: annotations that are viewable and not hidden.</summary>
        Display = 2,

        /// <summary>The printer: annotations with the Print flag that are not hidden.</summary>
        Print = 4,
    }
}
