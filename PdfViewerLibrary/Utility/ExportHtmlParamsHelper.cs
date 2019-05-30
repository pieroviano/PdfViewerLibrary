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
                return ExportHtmlParamsX64();
            }

            return ExportHtmlParamsX86();
        }

        private static Wrapping.x86.ExportHtmlParams ExportHtmlParamsX86()
        {
            return new Wrapping.x86.ExportHtmlParams();
        }

        private static ExportHtmlParams ExportHtmlParamsX64()
        {
            return new ExportHtmlParams();
        }
    }
}