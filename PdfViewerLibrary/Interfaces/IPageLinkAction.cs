using PdfViewerLibrary.Model;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPageLinkAction
    {
        object Item { get; set; }

        LinkActionKind Kind { get; }
    }
}