// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="IPageLinkGoTo.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPageLinkGoTo interface
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPageLinkAction" />
    public interface IPageLinkGoTo : IPageLinkAction
    {
        /// <summary>
        /// Gets the name of the destination.
        /// </summary>
        /// <value>The name of the destination.</value>
        string DestinationName { get; }

        /// <summary>
        /// Gets the destination.
        /// </summary>
        /// <value>The destination.</value>
        ILinkDest Destination { get; }
    }
}