// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="IPdfTextWord.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPdfTextWord interface
    /// </summary>
    public interface IPdfTextWord
    {
        /// <summary>
        /// Gets the word.
        /// </summary>
        /// <value>The word.</value>
        string Word { get; }

        /// <summary>
        /// Gets the color of the fore.
        /// </summary>
        /// <value>The color of the fore.</value>
        Color ForeColor { get; }

        /// <summary>
        /// Gets the bounds.
        /// </summary>
        /// <value>The bounds.</value>
        Rectangle Bounds { get; }

        /// <summary>
        /// Gets the size of the font.
        /// </summary>
        /// <value>The size of the font.</value>
        double FontSize { get; }

        /// <summary>
        /// Gets the name of the font.
        /// </summary>
        /// <value>The name of the font.</value>
        string FontName { get; }

        /// <summary>
        /// Gets the length.
        /// </summary>
        /// <value>The length.</value>
        int Length { get; }
    }
}