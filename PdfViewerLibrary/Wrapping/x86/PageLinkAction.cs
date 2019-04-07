using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class PageLinkAction : IPageLinkAction
    {
        private PDFLibNet32.PageLinkAction _item;

        public PageLinkAction(PDFLibNet32.PageLinkAction item)
        {
            _item = item;
        }

        public object Item
        {
            get => _item;
            set => _item = value as PDFLibNet32.PageLinkAction;
        }

        public LinkActionKind Kind => (LinkActionKind) (int) _item.Kind;
    }
}