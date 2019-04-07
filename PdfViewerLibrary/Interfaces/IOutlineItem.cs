using System.Collections.Generic;
using PdfViewerLibrary.Model;

namespace PdfViewerLibrary.Interfaces
{
    public interface IOutlineItem
    {
        string Title { get; }
        IList<IOutlineItem> Children { get; }
        int KidsCount { get; }
        ILinkDest Destination { get; }
        int DoAction();
        LinkActionKind GetKind();
    }
}