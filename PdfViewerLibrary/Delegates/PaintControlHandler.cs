using System.Drawing;

namespace PdfViewerLibrary.Delegates
{
    /// <summary>
    ///     PaintControlHandler delegate
    /// </summary>
    /// <param name="sender">The sender.</param>
    /// <param name="view">The view.</param>
    /// <param name="location">The location.</param>
    /// <param name="g">The g.</param>
    public delegate void PaintControlHandler(object sender, Rectangle view, Point location, Graphics g);
}