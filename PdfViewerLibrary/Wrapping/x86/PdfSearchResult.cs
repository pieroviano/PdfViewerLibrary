using System.Drawing;
using PdfViewerLibrary.Interfaces;
using PDFLibNet32;

namespace PdfViewerLibrary.Wrapping.x86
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