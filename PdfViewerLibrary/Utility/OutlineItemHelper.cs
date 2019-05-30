using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Wrapping.x64;

namespace PdfViewerLibrary.Utility
{
    internal static class OutlineItemHelper
    {
        public static IOutlineItem GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return OutlineItemX64(item);
            }

            return OutlineItemX86(item);
        }

        private static IOutlineItem OutlineItemX86(object item)
        {
            return new Wrapping.x86.OutlineItem((item as Wrapping.x86.OutlineItem)?.Item);
        }

        private static IOutlineItem OutlineItemX64(object item)
        {
            return new OutlineItem((item as OutlineItem)?.Item);
        }
    }
}