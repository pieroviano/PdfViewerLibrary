using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Utility
{
    internal static class OutlineItemHelper
    {
        public static IOutlineItem GetInstance(object item)
        {
            if (X64Detector.Is64BitProcess)
            {
                return new PdfViewerLibrary.Wrapping.x64.OutlineItem(item as PDFLibNet64.OutlineItem);
            }

            return new Wrapping.x86.OutlineItem(item as PDFLibNet32.OutlineItem);
        }
    }
}