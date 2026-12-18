using System.Drawing;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Window-handle free drawing, fitting and rendering of a PDF document. It replaces the <see cref="System.IntPtr" />
    /// members of <see cref="IPdfWrapper" /> (<c>DrawPageHdc</c>, <c>FitToWidth(IntPtr)</c>, <c>RenderPage(IntPtr)</c>, ...),
    /// which need an HDC or an HWND and so work on Windows only. The controls use this interface on every platform;
    /// <see cref="IPdfWrapper" /> is unchanged for compatibility.
    /// </summary>
    public interface IPdfPortableRendering
    {
        /// <summary>
        /// Draws the page rendered by the last render, as <see cref="IPdfWrapper.DrawPageHdc" /> does: the part that starts
        /// at (<see cref="IPdfWrapper.CurrentX" />, <see cref="IPdfWrapper.CurrentY" />) of the page goes to the top left of
        /// <see cref="IPdfWrapper.ClientBounds" />. The clip of <paramref name="graphics" /> limits what is painted.
        /// </summary>
        /// <param name="graphics">The surface to draw on.</param>
        /// <returns><c>false</c> if no page has been rendered yet, <c>true</c> otherwise.</returns>
        bool DrawPage(Graphics graphics);

        /// <summary>
        /// Sets the zoom so that the displayed page is as wide as <paramref name="clientSize" />.
        /// </summary>
        /// <param name="clientSize">The client area of the view, in pixels.</param>
        void FitToWidth(Size clientSize);

        /// <summary>
        /// Sets the zoom so that the displayed page is as high as <paramref name="clientSize" />.
        /// </summary>
        /// <param name="clientSize">The client area of the view, in pixels.</param>
        void FitToHeight(Size clientSize);

        /// <summary>
        /// Renders the current page at the current zoom, in the bitmap <see cref="DrawPage" /> paints.
        /// </summary>
        /// <param name="force">Render again even if the page is already rendered at this zoom.</param>
        /// <param name="enableThread">Render on a worker thread and raise <see cref="IPdfWrapper.RenderFinished" /> from it.</param>
        /// <returns><c>true</c> if the page was rendered or queued.</returns>
        bool RenderPage(bool force, bool enableThread);
    }
}
