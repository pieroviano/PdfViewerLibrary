using System.Drawing;
using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PdfSearchResult : IPdfSearchResult
    {
        private readonly PDFSearchResult _item;

        public PdfSearchResult(PDFSearchResult item)
        {
            _item = item;
        }

        public int Page => _item.Page;

        public Rectangle Position => _item.Position;
    }
}