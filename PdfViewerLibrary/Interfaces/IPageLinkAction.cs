// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="IPageLinkAction.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPageLinkAction interface
    /// </summary>
    public interface IPageLinkAction
    {
        /// <summary>
        /// Gets or sets the item.
        /// </summary>
        /// <value>The item.</value>
        object Item { get; set; }

        /// <summary>
        /// Gets the kind.
        /// </summary>
        /// <value>The kind.</value>
        LinkActionKind Kind { get; }
    }
}