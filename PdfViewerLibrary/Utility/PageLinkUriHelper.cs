using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    internal static class PageLinkUriHelper
    {
        public static IPageLinkUri GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return new PageLinkUri(item);
            }

            return new Wrapping.x86.PageLinkUri(item);
        }
    }
}