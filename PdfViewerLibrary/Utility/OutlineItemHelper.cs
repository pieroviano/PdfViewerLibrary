// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 05-30-2019
// ***********************************************************************
// <copyright file="OutlineItemHelper.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// Class OutlineItemHelper.
    /// </summary>
    internal static class OutlineItemHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IOutlineItem.</returns>
        public static IOutlineItem GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return OutlineItemX64(item);
            }

            return OutlineItemX86(item);
        }

        /// <summary>
        /// Outlines the item X86.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IOutlineItem.</returns>
        private static IOutlineItem OutlineItemX86(object item)
        {
            return new Wrapping.x86.OutlineItem((item as Wrapping.x86.OutlineItem)?.Item);
        }

        /// <summary>
        /// Outlines the item X64.
        /// </summary>
        /// <param name="item">The item.</param>
        /// <returns>IOutlineItem.</returns>
        private static IOutlineItem OutlineItemX64(object item)
        {
            return new OutlineItem((item as OutlineItem)?.Item);
        }
    }
}