// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-11-2021
//
// Last Modified By : Piero Viano
// Last Modified On : 07-11-2021
// ***********************************************************************
// <copyright file="PdfToImageHelper.cs" company="Piero Viano">
//     Copyright © Piero Viano. All rights reserved.
// </copyright>
// <summary></summary>
// ***********************************************************************

using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Internals;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    ///     Class PdfToImageHelper.
    /// </summary>
    public static class PdfToImageHelper
    {
        /// <summary>
        ///     Gets the instance.
        /// </summary>
        /// <value>The instance.</value>
        public static IPdfToImageHelper Instance { get; } = new PdfToImageHelperInternal();
    }
}