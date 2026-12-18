namespace PdfViewerLibrary.Enums
{
    /// <summary>
    /// The PDF engine behind <see cref="IPdfWrapper" />.
    /// </summary>
    public enum PdfEngineKind
    {
        /// <summary>
        /// The native xpdf-based engine. Deprecated: it is kept selectable as a fallback for one release and will be
        /// removed in the next major version.
        /// </summary>
        Native,

        /// <summary>The managed C# engine (the default). It never loads the native assemblies.</summary>
        Managed
    }
}
