// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="PdfParam.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PDFLibNet32;

namespace PdfViewerLibrary.Wrapping.x86
{
    /// <summary>
    /// PdfParam class
    /// </summary>
    /// <seealso cref="PdfViewerLibrary.Interfaces.IPdfParam" />
    public class PdfParam
        : IPdfParam
    {
        /// <summary>
        /// Gets or sets the error file.
        /// </summary>
        /// <value>The error file.</value>
        public virtual string ErrorFile
        {
            get =>
                xPDFParams.ErrorFile;
            set =>
                xPDFParams.ErrorFile = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [error quiet].
        /// </summary>
        /// <value><c>true</c> if [error quiet]; otherwise, <c>false</c>.</value>
        public virtual bool ErrorQuiet
        {
            get =>
                xPDFParams.ErrorQuiet;
            set =>
                xPDFParams.ErrorQuiet = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [vector anti alias].
        /// </summary>
        /// <value><c>true</c> if [vector anti alias]; otherwise, <c>false</c>.</value>
        public virtual bool VectorAntiAlias
        {
            get =>
                xPDFParams.VectorAntialias;
            set =>
                xPDFParams.VectorAntialias = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [anti alias].
        /// </summary>
        /// <value><c>true</c> if [anti alias]; otherwise, <c>false</c>.</value>
        public virtual bool AntiAlias
        {
            get =>
                xPDFParams.Antialias;
            set =>
                xPDFParams.Antialias = value;
        }

        /// <summary>
        /// Gets or sets the name of the file.
        /// </summary>
        /// <value>The name of the file.</value>
        public virtual string FileName
        {
            get =>
                xPDFParams.FileName;
            set =>
                xPDFParams.FileName = value;
        }
    }
}