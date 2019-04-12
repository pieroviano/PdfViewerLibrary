using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    ///     PageLinkGoTo class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Wrapping.x86.PageLinkAction" />
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkGoTo" />
    public class PageLinkGoTo : PageLinkAction, IPageLinkGoTo
    {
        private readonly PDFLibNet32.PageLinkGoTo _item;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PageLinkGoTo" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkGoTo(object item) : base(item as PDFLibNet32.PageLinkAction)
        {
            _item = (PDFLibNet32.PageLinkGoTo) item;
        }

        /// <summary>
        ///     Gets the name of the destination.
        /// </summary>
        /// <value>
        ///     The name of the destination.
        /// </value>
        public string DestinationName => _item.DestinationName;

        /// <summary>
        ///     Gets the destination.
        /// </summary>
        /// <value>
        ///     The destination.
        /// </value>
        public ILinkDest Destination => new LinkDest(_item.Destination);
    }
}