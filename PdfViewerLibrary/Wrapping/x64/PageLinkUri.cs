using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    ///     PageLinkUri class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Wrapping.x64.PageLinkAction" />
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkUri" />
    public class PageLinkUri : PageLinkAction, IPageLinkUri
    {
        private readonly PageLinkURI _item;

        /// <summary>
        ///     Initializes a new instance of the <see cref="PageLinkUri" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkUri(object item) : base(item as PDFLibNet64.PageLinkAction)
        {
            _item = (PageLinkURI) item;
        }

        /// <summary>
        ///     Gets the URL.
        /// </summary>
        /// <value>
        ///     The URL.
        /// </value>
        public string Url => _item.URL;
    }
}