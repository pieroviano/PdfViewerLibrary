using System;
using System.Drawing;

namespace PdfViewerLibrary.Args
{
    /// <summary>
    /// The rectangle selected on the page viewer in zoom-rectangle mode.
    /// </summary>
    internal sealed class ZoomRectangleArgs : EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ZoomRectangleArgs" /> class.
        /// </summary>
        /// <param name="area">The selected rectangle, in client coordinates of the page viewer.</param>
        public ZoomRectangleArgs(Rectangle area)
        {
            Area = area;
        }

        /// <summary>Gets the selected rectangle, in client coordinates of the page viewer.</summary>
        public Rectangle Area { get; }
    }
}
