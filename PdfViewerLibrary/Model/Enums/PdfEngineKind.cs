namespace PdfViewerLibrary.Enums
{
    /// <summary>
    /// The PDF engine behind <see cref="IPdfWrapper" />.
    /// </summary>
    public enum PdfEngineKind
    {
        /// <summary>The native xpdf-based engine (the default).</summary>
        Native,

        /// <summary>The managed C# engine. It does not render, search or extract text yet.</summary>
        Managed
    }
}
