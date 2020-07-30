// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="IPageLinkUri.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPageLinkUri interface
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    public interface IPageLinkUri : IPageLinkAction
    {
        /// <summary>
        /// Gets the URL.
        /// </summary>
        /// <value>The URL.</value>
        string Url { get; }
    }
}