// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-30-2019
// ***********************************************************************
// <copyright file="PageLinkGoToHelper.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class PageLinkGoToHelper.
    /// </summary>
    internal static class PageLinkGoToHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkGoTo.</returns>
        public static IPageLinkGoTo GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return PageLinkGoToX64(item);
            }

            return PageLinkGoToX86(item);
        }

        /// <summary>
        /// Pages the link go to X86.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkGoTo.</returns>
        private static IPageLinkGoTo PageLinkGoToX86(object item)
        {
            return new Wrapping.x86.PageLinkGoTo(item);
        }

        /// <summary>
        /// Pages the link go to X64.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkGoTo.</returns>
        private static IPageLinkGoTo PageLinkGoToX64(object item)
        {
            return new PageLinkGoTo(item);
        }
    }
}