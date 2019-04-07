using System.Drawing;
using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PageLink : IPageLink
    {
        private readonly PDFLibNet64.PageLink _item;

        public PageLink(PDFLibNet64.PageLink item)
        {
            _item = item;
        }

        public Rectangle Bounds => _item.Bounds;
        public IPageLinkAction Action => new PageLinkAction(_item.Action);
    }
}