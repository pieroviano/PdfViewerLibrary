// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-08-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 12-08-2019
// ***********************************************************************
// <copyright file="PdfViewerUtility.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Windows.Forms;
using PdfViewerLibrary.Forms;
using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// PdfViewerUtility class
    /// </summary>
    public static class PdfViewerUtility
    {
        /// <summary>
        /// Creates the main form.
        /// </summary>
        /// <returns>IPdfViewer.</returns>
        public static IPdfViewer CreateMainForm()
        {
            return CreateMainForm(false);
        }

        /// <summary>
        /// Creates the main form.
        /// </summary>
        /// <param name="showHidden">if set to <c>true</c> [show hidden].</param>
        /// <returns>IPdfViewer.</returns>
        public static IPdfViewer CreateMainForm(bool showHidden)
        {
            var pdfViewer = new PdfViewer(showHidden);
            pdfViewer.Width = 1280;
            pdfViewer.Height = 720;
            pdfViewer.StartPosition = FormStartPosition.CenterScreen;
            return pdfViewer;
        }
    }
}