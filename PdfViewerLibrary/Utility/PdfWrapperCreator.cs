using System;
using System.Configuration;
using System.Linq;
using System.Reflection;
using PDFLibNet64;
using PdfViewerLibrary.Enums;
using PdfViewerLibrary.Wrapping.x86;

namespace PdfViewerLibrary
{
    /// <summary>
    /// PdfWrapperCreator class
    /// </summary>
    public class PdfWrapperCreator
    {
        /// <summary>
        /// Gets the PDF wrapper.
        /// </summary>
        /// <returns>IPdfWrapper.</returns>
        public IPdfWrapper GetPdfWrapper()
        {
            return new Wrapping.Managed.PdfWrapper();
        }

    }
}