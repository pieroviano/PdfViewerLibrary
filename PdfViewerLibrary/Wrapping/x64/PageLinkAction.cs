using System;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PageLinkAction class
    /// </summary>
    /// <seealso cref="IPageLinkAction" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class PageLinkAction : IPageLinkAction
    {
        /// <summary>
        /// The item
        /// </summary>
        private PDFLibNet64.PageLinkAction _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageLinkAction" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkAction(PDFLibNet64.PageLinkAction item)
        {
            Item = item;
        }

        /// <summary>
        /// Gets the kind.
        /// </summary>
        /// <value>The kind.</value>
        public LinkActionKind Kind => (LinkActionKind) (int) _item.Kind;

        /// <summary>
        /// Gets or sets the item.
        /// </summary>
        /// <value>The item.</value>
        public object Item
        {
            get => _item;
            set => _item = value as PDFLibNet64.PageLinkAction;
        }
    }
}