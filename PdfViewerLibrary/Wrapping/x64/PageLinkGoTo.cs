// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="PageLinkGoTo.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PageLinkGoTo class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Wrapping.x64.PageLinkAction" />
    /// <seealso cref="IPageLinkGoTo" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class PageLinkGoTo : PageLinkAction, IPageLinkGoTo
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFLibNet64.PageLinkGoTo _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageLinkGoTo" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkGoTo(object item) : base(item as PDFLibNet64.PageLinkAction)
        {
            _item = (PDFLibNet64.PageLinkGoTo) item;
        }

        /// <summary>
        /// Gets the name of the destination.
        /// </summary>
        /// <value>The name of the destination.</value>
        public string DestinationName => _item.DestinationName;

        /// <summary>
        /// Gets the destination.
        /// </summary>
        /// <value>The destination.</value>
        public ILinkDest Destination => new LinkDest(_item.Destination);
    }
}