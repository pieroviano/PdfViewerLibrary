// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="ExportJpgProgressArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// ExportJpgProgressArgs class
    /// Implements the <see cref="PdfViewerLibrary.Model.EventArgs.ReturnValueArgs{System.Boolean}" />
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Model.EventArgs.ReturnValueArgs{System.Boolean}" />
    /// <seealso cref="System.EventArgs" />
    public class ExportJpgProgressArgs: ReturnValueArgs<bool>{
        /// <summary>
        /// Initializes a new instance of the <see cref="ExportJpgProgressArgs" /> class.
        /// </summary>
        /// <param name="pageCount">The page count.</param>
        /// <param name="currentPage">The current page.</param>
        public ExportJpgProgressArgs(int pageCount, int currentPage)
        {
            PageCount = pageCount;
            CurrentPage = currentPage;
        }

        /// <summary>
        /// Gets or sets the current page.
        /// </summary>
        /// <value>The current page.</value>
        public int CurrentPage { get; set; }

        /// <summary>
        /// Gets or sets the page count.
        /// </summary>
        /// <value>The page count.</value>
        public int PageCount { get; set; }
    }
}