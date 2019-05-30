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
                return PageLinkUriX64(item);
            }

            return PageLinkUriX86(item);
        }

        private static Wrapping.x86.PageLinkUri PageLinkUriX86(object item)
        {
            return new Wrapping.x86.PageLinkUri(item);
        }

        private static PageLinkUri PageLinkUriX64(object item)
        {
            return new PageLinkUri(item);
        }
    }
}