using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PageLinkUri : PageLinkAction, IPageLinkUri
    {
        private readonly PageLinkURI _item;

        public PageLinkUri(object item) : base(item as PDFLibNet64.PageLinkAction)
        {
            _item = (PageLinkURI) item;
        }

        public string Url => _item.URL;
    }
}