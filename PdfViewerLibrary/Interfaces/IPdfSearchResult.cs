using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfSearchResult
    {
        int Page { get; }
        Rectangle Position { get; }
    }
}