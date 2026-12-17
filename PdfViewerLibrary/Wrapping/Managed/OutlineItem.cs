using System.Collections.Generic;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    public class OutlineItem : IOutlineItem
    {
        private readonly ManagedDocument _document;
        private readonly PdfViewerLibrary.Engine.Document.OutlineItem _item;
        private ManagedLinkTarget _target;

        internal OutlineItem(ManagedDocument document, PdfViewerLibrary.Engine.Document.OutlineItem item)
        {
            _document = document;
            _item = item;
        }

        public string Title => _item.Title ?? "";

        public IList<IOutlineItem> Children
        {
            get
            {
                var children = new List<IOutlineItem>();
                foreach (var child in _item.Items)
                {
                    children.Add(new OutlineItem(_document, child));
                }

                return children;
            }
        }

        public int KidsCount => _item.Items.Count;

        public ILinkDest Destination => Target.Destination;

        /// <summary>
        /// The native action does not change <see cref="IPdfWrapper.CurrentPage" /> by itself either: the viewer
        /// reads <see cref="Destination" /> and navigates. Returns 0 (no error).
        /// </summary>
        public int DoAction()
        {
            return 0;
        }

        public LinkActionKind GetKind()
        {
            return Target.Kind;
        }

        private ManagedLinkTarget Target => _target ?? (_target = _document.CreateTarget(_item));
    }
}
