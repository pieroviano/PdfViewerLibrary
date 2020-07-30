// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="IPdfParam.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPdfParam interface
    /// </summary>
    public interface IPdfParam
    {
        /// <summary>
        /// Gets or sets the error file.
        /// </summary>
        /// <value>The error file.</value>
        string ErrorFile { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [error quiet].
        /// </summary>
        /// <value><c>true</c> if [error quiet]; otherwise, <c>false</c>.</value>
        bool ErrorQuiet { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [vector anti alias].
        /// </summary>
        /// <value><c>true</c> if [vector anti alias]; otherwise, <c>false</c>.</value>
        bool VectorAntiAlias { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether [anti alias].
        /// </summary>
        /// <value><c>true</c> if [anti alias]; otherwise, <c>false</c>.</value>
        bool AntiAlias { get; set; }

        /// <summary>
        /// Gets or sets the name of the file.
        /// </summary>
        /// <value>The name of the file.</value>
        string FileName { get; set; }
    }
}