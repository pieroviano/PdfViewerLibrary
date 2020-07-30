// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PageChangedArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// PageChangedArgs class
    /// Implements the <see cref="System.EventArgs" />
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class PageChangedArgs: System.EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PageChangedArgs" /> class.
        /// </summary>
        /// <param name="lastPage">The last page.</param>
        /// <param name="newPage">The new page.</param>
        PageChangedArgs(int lastPage, int newPage)
        {
            LastPage =lastPage;
            NewPage = newPage;
        }

        /// <summary>
        /// Creates new page.
        /// </summary>
        /// <value>The new page.</value>
        public int NewPage { get; }

        /// <summary>
        /// Gets the last page.
        /// </summary>
        /// <value>The last page.</value>
        public int LastPage { get; }
    } 
}