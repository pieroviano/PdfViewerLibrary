using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IPageLinkAction interface
    /// </summary>
    public interface IPageLinkAction
    {
        /// <summary>
        ///     Gets or sets the item.
        /// </summary>
        /// <value>
        ///     The item.
        /// </value>
        object Item { get; set; }

        /// <summary>
        ///     Gets the kind.
        /// </summary>
        /// <value>
        ///     The kind.
        /// </value>
        LinkActionKind Kind { get; }
    }
}