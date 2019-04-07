using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Utility
{
    internal static class ExportHtmlParamsHelper
    {
        public static IExportHtmlParams GetInstance()
        {
            if (X64Detector.Is64BitProcess)
            {
                return new Wrapping.x64.ExportHtmlParams();
            }

            return new Wrapping.x86.ExportHtmlParams();
        }
    }
}