using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PageLinkAction : IPageLinkAction
    {
        private PDFLibNet64.PageLinkAction _item;

        public PageLinkAction(PDFLibNet64.PageLinkAction item)
        {
            Item = item;
        }

        public LinkActionKind Kind => (LinkActionKind) (int) _item.Kind;

        public object Item
        {
            get => _item;
            set => _item = value as PDFLibNet64.PageLinkAction;
        }
    }
}