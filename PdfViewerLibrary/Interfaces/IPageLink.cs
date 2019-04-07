using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPageLink
    {
        Rectangle Bounds { get; }

        IPageLinkAction Action { get; }
    }
}