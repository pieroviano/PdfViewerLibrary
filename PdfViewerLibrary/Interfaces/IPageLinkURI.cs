namespace PdfViewerLibrary.Interfaces
{
    public interface IPageLinkUri : IPageLinkAction
    {
        string Url { get; }
    }
}