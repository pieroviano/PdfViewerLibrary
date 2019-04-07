using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Utility
{
    internal static class OutlineItemHelper
    {
        public static IOutlineItem GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return new Wrapping.x64.OutlineItem(item as OutlineItem);
            }

            return new Wrapping.x86.OutlineItem(item as PDFLibNet32.OutlineItem);
        }
    }
}