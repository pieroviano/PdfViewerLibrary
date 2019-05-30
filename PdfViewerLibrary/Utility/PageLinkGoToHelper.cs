using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    internal static class PageLinkGoToHelper
    {
        public static IPageLinkGoTo GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return PageLinkGoToX64(item);
            }

            return PageLinkGoToX86(item);
        }

        private static Wrapping.x86.PageLinkGoTo PageLinkGoToX86(object item)
        {
            return new Wrapping.x86.PageLinkGoTo(item);
        }

        private static PageLinkGoTo PageLinkGoToX64(object item)
        {
            return new PageLinkGoTo(item);
        }
    }
}