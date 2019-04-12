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
                return new PdfParam();
            }

            return new Wrapping.x86.PdfParam();
        }
    }
}