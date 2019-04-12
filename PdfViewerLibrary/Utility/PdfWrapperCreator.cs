using System;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x86;
using PDFLibNet64;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    ///     PdfWrapperCreator class
    /// </summary>
    public class PdfWrapperCreator
    {
        /// <summary>
        ///     Gets the PDF wrapper.
        /// </summary>
        /// <returns></returns>
        public IPdfWrapper GetPdfWrapper()
        {
            if (X64Detector.Is64BitProcess)
            {
                if (GetPdfWrapper64(out var pdfWrapper))
                {
                    return pdfWrapper;
                }
            }
            else
            {
                if (GetPdfWrapper32(out var pdfWrapper))
                {
                    return pdfWrapper;
                }
            }

            return null;
        }

        /// <summary>
        ///     Gets the PDF wrapper32.
        /// </summary>
        /// <param name="pdfWrapper">The PDF wrapper.</param>
        /// <returns></returns>
        private static bool GetPdfWrapper32(out IPdfWrapper pdfWrapper)
        {
            var type = AssemblyLoader.Assembly.GetType("PDFLibNet32.PDFWrapper");
            if (type != null)
            {
                var constructorInfo = type.GetConstructor(new Type[0]);
                if (constructorInfo != null)
                {
                    var item = (PDFLibNet32.PDFWrapper) constructorInfo.Invoke(new object[0]);
                    {
                        pdfWrapper = new PdfWrapper(item);
                        return true;
                    }
                }
            }

            pdfWrapper = null;
            return false;
        }

        /// <summary>
        ///     Gets the PDF wrapper64.
        /// </summary>
        /// <param name="pdfWrapper">The PDF wrapper.</param>
        /// <returns></returns>
        private static bool GetPdfWrapper64(out IPdfWrapper pdfWrapper)
        {
            var type = AssemblyLoader.Assembly.GetType("PDFLibNet64.PDFWrapper");
            if (type != null)
            {
                var constructorInfo = type.GetConstructor(new Type[0]);
                if (constructorInfo != null)
                {
                    var item = (PDFWrapper) constructorInfo.Invoke(new object[0]);
                    {
                        pdfWrapper = new Wrapping.x64.PdfWrapper(item);
                        return true;
                    }
                }
            }

            pdfWrapper = null;
            return false;
        }
    }
}