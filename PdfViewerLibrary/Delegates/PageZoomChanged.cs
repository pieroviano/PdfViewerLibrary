using System.Drawing;

namespace PdfViewerLibrary.Delegates
{
    /// <summary>
    ///     PageZoomChanged delegate
    /// </summary>
    /// <param name="lastSize">The last size.</param>
    /// <param name="newSize">The new size.</param>
    public delegate void PageZoomChanged(Size lastSize, Size newSize);
}