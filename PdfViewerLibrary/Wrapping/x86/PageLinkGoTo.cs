using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class PageLinkGoTo : PageLinkAction, IPageLinkGoTo
    {
        private readonly PDFLibNet32.PageLinkGoTo _item;

        public PageLinkGoTo(object item) : base(item as PDFLibNet32.PageLinkAction)
        {
            _item = (PDFLibNet32.PageLinkGoTo) item;
        }

        public string DestinationName => _item.DestinationName;
        public ILinkDest Destination => new LinkDest(_item.Destination);
    }
}