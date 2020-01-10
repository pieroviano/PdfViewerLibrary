using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPdfSearchResult interface
    /// </summary>
    public interface IPdfSearchResult
    {
        /// <summary>
        ///     Gets the page.
        /// </summary>
        /// <value>
        ///     The page.
        /// </value>
        long Page { get; }

        /// <summary>
        ///     Gets the position.
        /// </summary>
        /// <value>
        ///     The position.
        /// </value>
        Rectangle Position { get; }
    }
}