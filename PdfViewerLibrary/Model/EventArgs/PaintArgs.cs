// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 07-30-2020
// ***********************************************************************
// <copyright file="PaintArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;

namespace PdfViewerLibrary.Model.EventArgs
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