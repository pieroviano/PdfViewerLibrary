// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PageLinkAction.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    /// PageLinkAction class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    public class PageLinkAction : IPageLinkAction
    {
        /// <summary>
        /// The item
        /// </summary>
        private PDFLibNet32.PageLinkAction _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageLinkAction" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkAction(PDFLibNet32.PageLinkAction item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets or sets the item.
        /// </summary>
        /// <value>The item.</value>
        public object Item
        {
            get => _item;
            set => _item = value as PDFLibNet32.PageLinkAction;
        }

        /// <summary>
        /// Gets the kind.
        /// </summary>
        /// <value>The kind.</value>
        public LinkActionKind Kind => (LinkActionKind) (int) _item.Kind;
    }
}