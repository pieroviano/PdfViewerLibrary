// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 01-26-2020
// ***********************************************************************
// <copyright file="PdfSearchResult.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;
using PdfViewerLibrary.Interfaces;
using PDFLibNet32;
using PdfLibNetLibrary;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    /// PdfSearchResult class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfSearchResult" />
    public class PdfSearchResult : IPdfSearchResult
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PdfLibNetLibrary.PdfSearchResult _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfSearchResult" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PdfSearchResult(PdfLibNetLibrary.PdfSearchResult item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets the page.
        /// </summary>
        /// <value>The page.</value>
        public long Page => _item.Page;

        /// <summary>
        /// Gets the position.
        /// </summary>
        /// <value>The position.</value>
        public Rectangle Position => _item.Position;
    }
}