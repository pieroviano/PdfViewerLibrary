// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="RenderNotifyFinishedArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// RenderNotifyFinishedArgs class
    /// Implements the <see cref="System.EventArgs" />
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class RenderNotifyFinishedArgs: System.EventArgs
    {

        /// <summary>
        /// RenderNotifyFinishedHandler delegate
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="success">if set to <c>true</c> success.</param>
        public RenderNotifyFinishedArgs(int page, bool success)
        {
            Page = page;
            Success = success;
        }

        /// <summary>
        /// Gets a value indicating whether this <see cref="RenderNotifyFinishedArgs" /> is success.
        /// </summary>
        /// <value><c>true</c> if success; otherwise, <c>false</c>.</value>
        public bool Success { get; }

        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>The page.</value>
        public int Page { get; }
    }
}