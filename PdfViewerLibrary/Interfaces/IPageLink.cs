// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="IPageLink.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPageLink interface
    /// </summary>
    public interface IPageLink
    {
        /// <summary>
        /// Gets the bounds.
        /// </summary>
        /// <value>The bounds.</value>
        Rectangle Bounds { get; }

        /// <summary>
        /// Gets the action.
        /// </summary>
        /// <value>The action.</value>
        IPageLinkAction Action { get; }
    }
}