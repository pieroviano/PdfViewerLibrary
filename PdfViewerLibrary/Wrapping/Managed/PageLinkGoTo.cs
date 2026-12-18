namespace PdfViewerLibrary.Wrapping.Managed
{
    public class PageLinkGoTo : PageLinkAction, IPageLinkGoTo
    {
        internal PageLinkGoTo(object item) : base(item as ManagedLinkTarget)
        {
        }

        public string DestinationName => Target.DestinationName;

        public ILinkDest Destination => Target.Destination;
    }
}
