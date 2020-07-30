// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="PageLinkUri.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PageLinkUri class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Wrapping.x64.PageLinkAction" />
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkUri" />
    public class PageLinkUri : PageLinkAction, IPageLinkUri
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PageLinkURI _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PageLinkUri" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PageLinkUri(object item) : base(item as PDFLibNet64.PageLinkAction)
        {
            _item = (PageLinkURI) item;
        }

        /// <summary>
        /// Gets the URL.
        /// </summary>
        /// <value>The URL.</value>
        public string Url => _item.URL;
    }
}