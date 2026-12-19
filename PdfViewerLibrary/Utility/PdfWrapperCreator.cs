namespace PdfViewerLibrary
{
    /// <summary>
    /// PdfWrapperCreator class
    /// </summary>
    public class PdfWrapperCreator
    {
        /// <summary>
        /// Gets the PDF wrapper.
        /// </summary>
        /// <returns>IPdfWrapper.</returns>
        public IPdfWrapper GetPdfWrapper()
        {
            Wrapping.Managed.EngineBitmaps.EnsureInitialized();
            return new Wrapping.Managed.PdfWrapper();
        }
    }
}