using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Delegates
{
    /// <summary>
    /// RenderNotifyFinishedHandler delegate
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="success">if set to <c>true</c> success.</param>
    public delegate void RenderNotifyFinishedHandler(int page, bool success);
}