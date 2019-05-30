using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    internal static class PdfParamHelper
    {
        public static IPdfParam GetInstance()
        {
            if (X64Detector.Is64BitProcess)
            {
                return PdfParamX64();
            }

            return PdfParamX86();
        }

        private static IPdfParam PdfParamX86()
        {
            return new Wrapping.x86.PdfParam();
        }

        private static IPdfParam PdfParamX64()
        {
            return new PdfParam();
        }
    }
}