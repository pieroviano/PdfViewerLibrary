// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 01-01-2020
//
// Last Modified By : Piero Viano
// Last Modified On : 01-10-2020
// ***********************************************************************
// <copyright file="PdfTryLoader.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Threading;
using System.Windows.Forms;
using CoreLibrary.Logging;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Internals
{
    /// <summary>
    /// Class PdfTryLoader.
    /// </summary>
    internal class PdfTryLoader
    {
        /// <summary>
        /// Gets the automatic event.
        /// </summary>
        /// <value>The automatic event.</value>
        public AutoResetEvent AutoEvent { get; } = new AutoResetEvent(false);
        /// <summary>
        /// Gets a value indicating whether [try load PDF ok].
        /// </summary>
        /// <value><c>true</c> if [try load PDF ok]; otherwise, <c>false</c>.</value>
        public bool TryLoadPdfOk { get; private set; }

        /// <summary>
        /// Tries the load PDF.
        /// </summary>
        /// <param name="pdfFileName">Name of the PDF file.</param>
        public void TryLoadPdf(string pdfFileName)
        {
            IPdfWrapper pdfDoc = new PdfWrapperCreator().GetPdfWrapper();
            try
            {
                Control control = new Control();

                pdfDoc.LoadPdf(pdfFileName);
                pdfDoc.RenderPage(control.Handle);
                TryLoadPdfOk = true;
                AutoEvent.Set();
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Error(ex.Message);
            }
            finally
            {
                pdfDoc.Dispose();
            }


        }
    }
}