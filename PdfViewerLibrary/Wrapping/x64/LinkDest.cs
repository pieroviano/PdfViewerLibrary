// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="LinkDest.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// LinkDest class
    /// </summary>
    /// <seealso cref="ILinkDest" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class LinkDest : ILinkDest
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFLibNet64.LinkDest _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="LinkDest" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public LinkDest(PDFLibNet64.LinkDest item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>The page.</value>
        public int Page => _item.Page;

        /// <summary>
        /// Gets a value indicating whether [change zoom].
        /// </summary>
        /// <value><c>true</c> if [change zoom]; otherwise, <c>false</c>.</value>
        public bool ChangeZoom => _item.ChangeZoom;

        /// <summary>
        /// Gets a value indicating whether [change top].
        /// </summary>
        /// <value><c>true</c> if [change top]; otherwise, <c>false</c>.</value>
        public bool ChangeTop => _item.ChangeTop;

        /// <summary>
        /// Gets a value indicating whether [change left].
        /// </summary>
        /// <value><c>true</c> if [change left]; otherwise, <c>false</c>.</value>
        public bool ChangeLeft => _item.ChangeLeft;

        /// <summary>
        /// Gets the zoom.
        /// </summary>
        /// <value>The zoom.</value>
        public double Zoom => _item.Zoom;

        /// <summary>
        /// Gets the bottom.
        /// </summary>
        /// <value>The bottom.</value>
        public double Bottom => _item.Bottom;

        /// <summary>
        /// Gets the top.
        /// </summary>
        /// <value>The top.</value>
        public double Top => _item.Top;

        /// <summary>
        /// Gets the right.
        /// </summary>
        /// <value>The right.</value>
        public double Right => _item.Right;

        /// <summary>
        /// Gets the left.
        /// </summary>
        /// <value>The left.</value>
        public double Left => _item.Left;
    }
}