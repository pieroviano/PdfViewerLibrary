// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="IExportHtmlParams.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IExportHtmlParams interface
    /// </summary>
    public interface IExportHtmlParams
    {
        /// <summary>
        /// Gets or sets the image extension.
        /// </summary>
        /// <value>The image extension.</value>
        string ImageExtension { get; set; }

        /// <summary>
        /// Gets or sets the name of the encode.
        /// </summary>
        /// <value>The name of the encode.</value>
        string EncodeName { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [output hidden text].
        /// </summary>
        /// <value><c>true</c> if [output hidden text]; otherwise, <c>false</c>.</value>
        bool OutputHiddenText { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [ignore images].
        /// </summary>
        /// <value><c>true</c> if [ignore images]; otherwise, <c>false</c>.</value>
        bool IgnoreImages { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [HTML links].
        /// </summary>
        /// <value><c>true</c> if [HTML links]; otherwise, <c>false</c>.</value>
        bool HtmlLinks { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [complex mode].
        /// </summary>
        /// <value><c>true</c> if [complex mode]; otherwise, <c>false</c>.</value>
        bool ComplexMode { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [no frames].
        /// </summary>
        /// <value><c>true</c> if [no frames]; otherwise, <c>false</c>.</value>
        bool NoFrames { get; set; }

        /// <summary>
        /// Gets or sets the zoom.
        /// </summary>
        /// <value>The zoom.</value>
        double Zoom { get; set; }

        /// <summary>
        /// Gets or sets the JPEG quality.
        /// </summary>
        /// <value>The JPEG quality.</value>
        int JpegQuality { get; set; }
    }
}