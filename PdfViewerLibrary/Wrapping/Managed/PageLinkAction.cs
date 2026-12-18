using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    public class PageLinkAction : IPageLinkAction
    {
        internal PageLinkAction(ManagedLinkTarget target)
        {
            Target = target;
        }

        internal ManagedLinkTarget Target { get; private set; }

        public LinkActionKind Kind => Target.Kind;

        public object Item
        {
            get => Target;
            set
            {
                if (value is ManagedLinkTarget target)
                {
                    Target = target;
                }
            }
        }
    }
}
