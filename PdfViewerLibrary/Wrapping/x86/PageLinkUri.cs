using PdfViewerLibrary.Interfaces;
using PDFLibNet32;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class PageLinkUri : PageLinkAction, IPageLinkUri
    {
        private readonly PageLinkURI _item;

        public PageLinkUri(object item) : base(item as PDFLibNet32.PageLinkAction)
        {
            _item = (PageLinkURI) item;
        }

        public string Url => _item.URL;
    }
}