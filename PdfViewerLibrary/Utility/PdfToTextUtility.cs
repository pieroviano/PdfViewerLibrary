// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-07-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 12-07-2019
// ***********************************************************************
// <copyright file="PdfToTextUtility.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Internals;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class PdfToTextUtility.
    /// </summary>
    public static class PdfToTextUtility
    {
        /// <summary>
        /// Creates the instance.
        /// </summary>
        /// <returns>IPdfToTextUtility.</returns>
        public static IPdfToTextUtility CreateInstance()
        {
            return new PdfToTextUtilityInternal();
        }
    }
}