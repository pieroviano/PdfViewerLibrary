namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>A resolved destination; Page is one-based and 0 when the destination does not exist.</summary>
    public class LinkDest : ILinkDest
    {
        public LinkDest()
        {
        }

        internal LinkDest(int page, bool changeLeft, bool changeTop, bool changeZoom, double left, double top,
            double right, double bottom, double zoom)
        {
            Page = page;
            ChangeLeft = changeLeft;
            ChangeTop = changeTop;
            ChangeZoom = changeZoom;
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
            Zoom = zoom;
        }

        public int Page { get; }

        public bool ChangeZoom { get; }

        public bool ChangeTop { get; }

        public bool ChangeLeft { get; }

        public double Zoom { get; }

        public double Bottom { get; }

        public double Top { get; }

        public double Right { get; }

        public double Left { get; }
    }
}
