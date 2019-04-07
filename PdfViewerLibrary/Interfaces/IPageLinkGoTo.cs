namespace PdfViewerLibrary.Interfaces
{
    public interface IPageLinkGoTo : IPageLinkAction
    {
        string DestinationName { get; }

        ILinkDest Destination { get; }
    }
}