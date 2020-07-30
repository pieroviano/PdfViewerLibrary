// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-30-2019
// ***********************************************************************
// <copyright file="PageLinkUriHelper.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class PageLinkUriHelper.
    /// </summary>
    internal static class PageLinkUriHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkUri.</returns>
        public static IPageLinkUri GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return PageLinkUriX64(item);
            }

            return PageLinkUriX86(item);
        }

        /// <summary>
        /// Pages the link URI X86.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkUri.</returns>
        private static IPageLinkUri PageLinkUriX86(object item)
        {
            return new Wrapping.x86.PageLinkUri(item);
        }

        /// <summary>
        /// Pages the link URI X64.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IPageLinkUri.</returns>
        private static IPageLinkUri PageLinkUriX64(object item)
        {
            return new PageLinkUri(item);
        }
    }
}