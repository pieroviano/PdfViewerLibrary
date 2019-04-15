using System.Collections.Generic;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    ///     IOutlineItem interface
    /// </summary>
    public interface IOutlineItem
    {
        /// <summary>
        ///     Gets the title.
        /// </summary>
        /// <value>
        ///     The title.
        /// </value>
        string Title { get; }

        /// <summary>
        ///     Gets the children.
        /// </summary>
        /// <value>
        ///     The children.
        /// </value>
        IList<IOutlineItem> Children { get; }

        /// <summary>
        ///     Gets the kids count.
        /// </summary>
        /// <value>
        ///     The kids count.
        /// </value>
        int KidsCount { get; }

        /// <summary>
        ///     Gets the destination.
        /// </summary>
        /// <value>
        ///     The destination.
        /// </value>
        ILinkDest Destination { get; }

        /// <summary>
        ///     Does the action.
        /// </summary>
        /// <returns></returns>
        int DoAction();

        /// <summary>
        ///     Gets the kind.
        /// </summary>
        /// <returns></returns>
        LinkActionKind GetKind();
    }
}