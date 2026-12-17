using System.Drawing;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>A link annotation; Bounds is the annotation rectangle in PDF user space (points, y up).</summary>
    public class PageLink : IPageLink
    {
        internal PageLink(Rectangle bounds, IPageLinkAction action)
        {
            Bounds = bounds;
            Action = action;
        }

        public Rectangle Bounds { get; }

        public IPageLinkAction Action { get; }
    }
}
