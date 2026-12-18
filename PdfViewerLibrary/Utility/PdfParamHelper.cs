using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Class PdfParamHelper.
    /// </summary>
    internal static class PdfParamHelper
    {
        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <returns>IPdfParam.</returns>
        public static IPdfParam GetInstance()
        {
                return new Wrapping.Managed.PdfParam();
        }

    }
}