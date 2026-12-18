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
                return new Wrapping.Managed.ExportHtmlParams();
        }

    }
}