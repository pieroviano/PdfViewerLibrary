// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-30-2019
// ***********************************************************************
// <copyright file="ExportHtmlParamsHelper.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class ExportHtmlParamsHelper.
    /// </summary>
    internal static class ExportHtmlParamsHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <returns>IExportHtmlParams.</returns>
        public static IExportHtmlParams GetInstance()
        {
            if (X64Detector.Is64BitProcess)
            {
                return ExportHtmlParamsX64();
            }

            return ExportHtmlParamsX86();
        }

        /// <summary>
        /// Exports the HTML parameters X86.
        /// </summary>
        /// <returns>IExportHtmlParams.</returns>
        private static IExportHtmlParams ExportHtmlParamsX86()
        {
            return new Wrapping.x86.ExportHtmlParams();
        }

        /// <summary>
        /// Exports the HTML parameters X64.
        /// </summary>
        /// <returns>IExportHtmlParams.</returns>
        private static IExportHtmlParams ExportHtmlParamsX64()
        {
            return new ExportHtmlParams();
        }
    }
}