using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary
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
            if (PdfWrapperCreator.Engine == Enums.PdfEngineKind.Managed)
            {
                return new Wrapping.Managed.PdfParam();
            }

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