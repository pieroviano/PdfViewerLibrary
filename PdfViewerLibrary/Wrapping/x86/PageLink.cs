// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="PageLink.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;
using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    /// PageLink class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLink" />
    public class PageLink : IPageLink
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFLibNet32.PageLink _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageLink" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLink(PDFLibNet32.PageLink item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets the bounds.
        /// </summary>
        /// <value>The bounds.</value>
        public Rectangle Bounds => _item.Bounds;

        /// <summary>
        /// Gets the action.
        /// </summary>
        /// <value>The action.</value>
        public IPageLinkAction Action => new PageLinkAction(_item.Action);
    }
}