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

        private static Wrapping.x86.PdfParam PdfParamX86()
        {
            return new Wrapping.x86.PdfParam();
        }

        private static PdfParam PdfParamX64()
        {
            return new PdfParam();
        }
    }
}