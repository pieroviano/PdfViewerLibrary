// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="IOutlineItem.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Collections.Generic;
using PdfViewerLibrary.Model;
using PdfViewerLibrary.Model.Enums;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IOutlineItem interface
    /// </summary>
    public interface IOutlineItem
    {
        /// <summary>
        /// Gets the title.
        /// </summary>
        /// <value>The title.</value>
        string Title { get; }

        /// <summary>
        /// Gets the children.
        /// </summary>
        /// <value>The children.</value>
        IList<IOutlineItem> Children { get; }

        /// <summary>
        /// Gets the kids count.
        /// </summary>
        /// <value>The kids count.</value>
        int KidsCount { get; }

        /// <summary>
        /// Gets the destination.
        /// </summary>
        /// <value>The destination.</value>
        ILinkDest Destination { get; }

        /// <summary>
        /// Does the action.
        /// </summary>
        /// <returns>System.Int32.</returns>
        int DoAction();

        /// <summary>
        /// Gets the kind.
        /// </summary>
        /// <returns>LinkActionKind.</returns>
        LinkActionKind GetKind();
    }
}