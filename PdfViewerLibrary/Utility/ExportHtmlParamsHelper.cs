using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class ExportHtmlParamsHelper.
    /// </summary>
    internal static class ExportHtmlParamsHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <returns>IExportHtmlParams.</returns>
        public static IExportHtmlParams GetInstance()
        {
            if (PdfWrapperCreator.Engine == Enums.PdfEngineKind.Managed)
            {
                return new Wrapping.Managed.ExportHtmlParams();
            }

            if (X64Detector.Is64BitProcess)
            {
                return ExportHtmlParamsX64();
            }

            return ExportHtmlParamsX86();
        }

        /// <summary>
        /// Exports the HTML parameters X86.
        /// </summary>
        /// <returns>IExportHtmlParams.</returns>
        private static IExportHtmlParams ExportHtmlParamsX86()
        {
            return new Wrapping.x86.ExportHtmlParams();
        }

        /// <summary>
        /// Exports the HTML parameters X64.
        /// </summary>
        /// <returns>IExportHtmlParams.</returns>
        private static IExportHtmlParams ExportHtmlParamsX64()
        {
            return new ExportHtmlParams();
        }
    }
}