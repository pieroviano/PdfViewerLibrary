using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    ///     PageLinkGoTo class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Wrapping.x64.PageLinkAction" />
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkGoTo" />
    public class PageLinkGoTo : PageLinkAction, IPageLinkGoTo
    {
        private readonly PDFLibNet64.PageLinkGoTo _item;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PageLinkGoTo" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkGoTo(object item) : base(item as PDFLibNet64.PageLinkAction)
        {
            _item = (PDFLibNet64.PageLinkGoTo) item;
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