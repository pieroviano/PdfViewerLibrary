using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    internal static class ExportHtmlParamsHelper
    {
        public static IExportHtmlParams GetInstance()
        {
            if (X64Detector.Is64BitProcess)
            {
                return new ExportHtmlParams();
            }

            return new Wrapping.x86.ExportHtmlParams();
        }
    }
}