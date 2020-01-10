using System.Drawing;

namespace PdfLibNetLibrary
{
    public class PDFSearchResult
    {
        // Fields
        private Rectangle _position;
        private long _pageNumber;

        // Methods
        public PDFSearchResult(long page, int left, int top, int right, int bottom)
        {
            this._position = new Rectangle(left, top, right - left, bottom - top);
            this._pageNumber = page;
        }

        // Properties
        public long Page => _pageNumber;

        public Rectangle Position =>
            this._position;
    }
}