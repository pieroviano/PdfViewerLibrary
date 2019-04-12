using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPageLink interface
    /// </summary>
    public interface IPageLink
    {
        /// <summary>
        ///     Gets the bounds.
        /// </summary>
        /// <value>
        ///     The bounds.
        /// </value>
        Rectangle Bounds { get; }

        /// <summary>
        ///     Gets the action.
        /// </summary>
        /// <value>
        ///     The action.
        /// </value>
        IPageLinkAction Action { get; }
    }
}