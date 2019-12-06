using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Internals;

namespace PdfViewerLibrary.Utility
{
    public static class PdfToTextUtility
    {
        public static IPdfToTextUtility CreateInstance()
        {
            return new PdfToTextUtilityInternal();
        }
    }
}