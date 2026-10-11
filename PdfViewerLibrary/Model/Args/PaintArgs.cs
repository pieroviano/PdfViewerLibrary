using System.Drawing;

namespace PdfViewerLibrary.Args
{
    /// <summary>
    /// Class PaintArgs.
    /// Implements the <see cref="System.EventArgs" />
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class PaintArgs : System.EventArgs
    {

        /// <summary>
        /// PaintControlHandler delegate
        /// </summary>
        /// <param name="view">The view.</param>
        /// <param name="location">The location.</param>
        /// <param name="g">The g.</param>
        public PaintArgs(Rectangle view, Point location, Graphics g)
        {
            View = view;
            Location = location;
            G = g;
        }

        /// <summary>
        /// Gets the g.
        /// </summary>
        /// <value>The g.</value>
        public Graphics G { get;  }

        /// <summary>
        /// Gets the location.
        /// </summary>
        /// <value>The location.</value>
        public Point Location { get;  }

        /// <summary>
        /// Gets the view.
        /// </summary>
        /// <value>The view.</value>
        public Rectangle View { get;  }
    }

}