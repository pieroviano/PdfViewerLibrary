// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="ILinkDest.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// ILinkDest interface
    /// </summary>
    public interface ILinkDest
    {
        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>The page.</value>
        int Page { get; }

        /// <summary>
        /// Gets a value indicating whether [change zoom].
        /// </summary>
        /// <value><c>true</c> if [change zoom]; otherwise, <c>false</c>.</value>
        bool ChangeZoom { get; }

        /// <summary>
        /// Gets a value indicating whether [change top].
        /// </summary>
        /// <value><c>true</c> if [change top]; otherwise, <c>false</c>.</value>
        bool ChangeTop { get; }

        /// <summary>
        /// Gets a value indicating whether [change left].
        /// </summary>
        /// <value><c>true</c> if [change left]; otherwise, <c>false</c>.</value>
        bool ChangeLeft { get; }

        /// <summary>
        /// Gets the zoom.
        /// </summary>
        /// <value>The zoom.</value>
        double Zoom { get; }

        /// <summary>
        /// Gets the bottom.
        /// </summary>
        /// <value>The bottom.</value>
        double Bottom { get; }

        /// <summary>
        /// Gets the top.
        /// </summary>
        /// <value>The top.</value>
        double Top { get; }

        /// <summary>
        /// Gets the right.
        /// </summary>
        /// <value>The right.</value>
        double Right { get; }

        /// <summary>
        /// Gets the left.
        /// </summary>
        /// <value>The left.</value>
        double Left { get; }
    }
}