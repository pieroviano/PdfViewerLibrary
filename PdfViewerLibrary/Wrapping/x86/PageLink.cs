using System.Drawing;
using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class PageLink : IPageLink
    {
        private readonly PDFLibNet32.PageLink _item;

        public PageLink(PDFLibNet32.PageLink item)
        {
            _item = item;
        }

        public Rectangle Bounds => _item.Bounds;
        public IPageLinkAction Action => new PageLinkAction(_item.Action);
    }
}