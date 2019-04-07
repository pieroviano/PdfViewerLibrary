using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Utility
{
    internal static class PdfParamHelper
    {
        public static IPdfParam GetInstance()
        {
            if (X64Detector.Is64BitProcess)
            {
                return new Wrapping.x64.PdfParam();
            }

            return new Wrapping.x86.PdfParam();
        }
    }
}