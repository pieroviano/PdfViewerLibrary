#pragma warning disable CS0618 // the native engine is deprecated but still selectable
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
            return GetInstance(PdfWrapperCreator.Engine);
        }

        /// <summary>
        /// Gets the instance of the given engine; use it with a wrapper obtained for that engine.
        /// </summary>
        /// <param name="engine">The engine.</param>
        public static IExportHtmlParams GetInstance(Enums.PdfEngineKind engine)
        {
            if (engine == Enums.PdfEngineKind.Managed)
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