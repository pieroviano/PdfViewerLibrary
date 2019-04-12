namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPageLinkUri interface
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    public interface IPageLinkUri : IPageLinkAction
    {
        /// <summary>
        ///     Gets the URL.
        /// </summary>
        /// <value>
        ///     The URL.
        /// </value>
        string Url { get; }
    }
}