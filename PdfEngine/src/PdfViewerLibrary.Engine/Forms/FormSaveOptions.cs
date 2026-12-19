// Original code; the flattening it selects is ported from pdf.js (see FormFlattener.cs). Apache-2.0.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>What <see cref="AcroForm"/> saves: the values only (the default), or the form flattened into the page content.</summary>
    public sealed class FormSaveOptions
    {
        /// <summary>
        /// Draws the current appearance of every field widget into the page content and removes the widgets and fields
        /// (an incremental update, like pdf.js flattening on save).
        /// </summary>
        public bool Flatten { get; set; }

        /// <summary>With <see cref="Flatten"/>: also flattens signature fields (they are kept by default, the signed bytes stay valid).</summary>
        public bool IncludeSignatures { get; set; }
    }
}
