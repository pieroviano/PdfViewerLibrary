// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-30-2019
// ***********************************************************************
// <copyright file="PdfParamHelper.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class PdfParamHelper.
    /// </summary>
    internal static class PdfParamHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <returns>IPdfParam.</returns>
        public static IPdfParam GetInstance()
        {
            if (X64Detector.Is64BitProcess)
            {
                return PdfParamX64();
            }

            return PdfParamX86();
        }

        /// <summary>
        /// PDFs the parameter X86.
        /// </summary>
        /// <returns>IPdfParam.</returns>
        private static IPdfParam PdfParamX86()
        {
            return new Wrapping.x86.PdfParam();
        }

        /// <summary>
        /// PDFs the parameter X64.
        /// </summary>
        /// <returns>IPdfParam.</returns>
        private static IPdfParam PdfParamX64()
        {
            return new PdfParam();
        }
    }
}