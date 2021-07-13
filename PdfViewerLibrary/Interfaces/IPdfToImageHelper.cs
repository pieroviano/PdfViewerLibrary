// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 08-10-2021
//
// Last Modified By : Piero Viano
// Last Modified On : 08-10-2021
// ***********************************************************************
// <copyright file="IPdfToImageHelper.cs" company="AutoInform">
//     Copyright © AutoInform 2019 - 2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// Interface IPdfToImageHelper
    /// </summary>
    public interface IPdfToImageHelper
    {
        /// <summary>
        /// Converts the PDF to files.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <returns>System.String[].</returns>
        string[] ConvertPdfToFiles(string filename);

        /// <summary>
        /// Converts the PDF to files.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <param name="dirOut">The dir out.</param>
        /// <returns>System.String[].</returns>
        string[] ConvertPdfToFiles(string filename, string dirOut);
    }
}