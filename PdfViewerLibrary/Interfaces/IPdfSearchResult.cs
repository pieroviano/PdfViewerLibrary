// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 01-02-2020
// ***********************************************************************
// <copyright file="IPdfSearchResult.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPdfSearchResult interface
    /// </summary>
    public interface IPdfSearchResult
    {
        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>The page.</value>
        long Page { get; }

        /// <summary>
        /// Gets the position.
        /// </summary>
        /// <value>The position.</value>
        Rectangle Position { get; }
    }
}