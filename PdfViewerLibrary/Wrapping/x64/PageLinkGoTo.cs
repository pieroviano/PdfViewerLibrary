using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PageLinkGoTo : PageLinkAction, IPageLinkGoTo
    {
        private readonly PDFLibNet64.PageLinkGoTo _item;

        public PageLinkGoTo(object item) : base(item as PDFLibNet64.PageLinkAction)
        {
            _item = (PDFLibNet64.PageLinkGoTo) item;
        }

        public string DestinationName => _item.DestinationName;
        public ILinkDest Destination => new LinkDest(_item.Destination);
    }
}