using System;
using System.Drawing;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PageLink class
    /// </summary>
    /// <seealso cref="IPageLink" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class PageLink : IPageLink
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFLibNet64.PageLink _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageLink" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLink(PDFLibNet64.PageLink item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets the bounds.
        /// </summary>
        /// <value>The bounds.</value>
        public Rectangle Bounds => _item.Bounds;

        /// <summary>
        /// Gets the action.
        /// </summary>
        /// <value>The action.</value>
        public IPageLinkAction Action => new PageLinkAction(_item.Action);
    }
}