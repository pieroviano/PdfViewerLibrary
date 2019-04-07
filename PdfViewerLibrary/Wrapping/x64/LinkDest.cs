using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class LinkDest : ILinkDest
    {
        private readonly PDFLibNet64.LinkDest _item;

        public LinkDest(PDFLibNet64.LinkDest item)
        {
            _item = item;
        }

        public int Page => _item.Page;
        public bool ChangeZoom => _item.ChangeZoom;
        public bool ChangeTop => _item.ChangeTop;
        public bool ChangeLeft => _item.ChangeLeft;
        public double Zoom => _item.Zoom;
        public double Bottom => _item.Bottom;
        public double Top => _item.Top;
        public double Right => _item.Right;
        public double Left => _item.Left;
    }
}