namespace PdfViewerLibrary.Wrapping.Managed
{
    public class PageLinkUri : PageLinkAction, IPageLinkUri
    {
        internal PageLinkUri(object item) : base(item as ManagedLinkTarget)
        {
        }

        public string Url => Target.Url;
    }
}
