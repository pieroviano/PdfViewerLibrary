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
                return new PageLinkGoTo(item);
            }

            return new Wrapping.x86.PageLinkGoTo(item);
        }
    }
}