using System.Collections.Generic;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class OutlineItem : IOutlineItem
    {
        private readonly PDFLibNet32.OutlineItem _item;

        public OutlineItem(PDFLibNet32.OutlineItem item)
        {
            _item = item;
        }

        public int DoAction()
        {
            return _item.DoAction();
        }

        public LinkActionKind GetKind()
        {
            return (LinkActionKind) (int) _item.GetKind();
        }

        public string Title => _item.Title;

        public IList<IOutlineItem> Children
        {
            get
            {
                var outlineItems = new List<IOutlineItem>();
                var itemChildrens = _item.Childrens;
                foreach (var itemChildren in itemChildrens)
                {
                    outlineItems.Add(new OutlineItem(itemChildren));
                }

                return outlineItems;
            }
        }

        public int KidsCount => _item.KidsCount;

        public ILinkDest Destination => new LinkDest(_item.Destination);
    }
}