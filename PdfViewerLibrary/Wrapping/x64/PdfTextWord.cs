// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="PdfTextWord.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;
using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// PdfTextWord class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfTextWord" />
    public class PdfTextWord : IPdfTextWord
    {
        /// <summary>
        /// The item
        /// </summary>
        private readonly PDFTextWord _item;

        /// <summary>
        /// Initializes a new instance of the <see cref="PdfTextWord" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public PdfTextWord(PDFTextWord item)
        {
            _item = item;
        }

        /// <summary>
        /// Gets the word.
        /// </summary>
        /// <value>The word.</value>
        public string Word => _item.Word;

        /// <summary>
        /// Gets the color of the fore.
        /// </summary>
        /// <value>The color of the fore.</value>
        public Color ForeColor => _item.ForeColor;

        /// <summary>
        /// Gets the bounds.
        /// </summary>
        /// <value>The bounds.</value>
        public Rectangle Bounds => _item.Bounds;

        /// <summary>
        /// Gets the size of the font.
        /// </summary>
        /// <value>The size of the font.</value>
        public double FontSize => _item.FontSize;

        /// <summary>
        /// Gets the name of the font.
        /// </summary>
        /// <value>The name of the font.</value>
        public string FontName => _item.FontName;

        /// <summary>
        /// Gets the length.
        /// </summary>
        /// <value>The length.</value>
        public int Length => _item.Length;
    }
}