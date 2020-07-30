// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PageZoomArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;

namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// PageZoomArgs class
    /// Implements the <see cref="System.EventArgs" />
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class PageZoomArgs: System.EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PageZoomArgs" /> class.
        /// </summary>
        /// <param name="lastSize">The last size.</param>
        /// <param name="newSize">The new size.</param>
        PageZoomArgs(Size lastSize, Size newSize)
        {
            LastSize= lastSize;
            NewSize = newSize;
        }

        /// <summary>
        /// Gets or sets the new size.
        /// </summary>
        /// <value>The new size.</value>
        public Size NewSize { get; set; }

        /// <summary>
        /// Gets or sets the last size.
        /// </summary>
        /// <value>The last size.</value>
        public Size LastSize { get; set; }
    } 
}