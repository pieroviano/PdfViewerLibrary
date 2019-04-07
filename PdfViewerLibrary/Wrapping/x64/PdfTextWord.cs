using System.Drawing;
using PdfViewerLibrary.Interfaces;
using PDFLibNet64;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class PdfTextWord : IPdfTextWord
    {
        private readonly PDFTextWord _item;

        public PdfTextWord(PDFTextWord item)
        {
            _item = item;
        }

        public string Word => _item.Word;

        public Color ForeColor => _item.ForeColor;
        public Rectangle Bounds => _item.Bounds;
        public double FontSize => _item.FontSize;
        public string FontName => _item.FontName;
        public int Length => _item.Length;
    }
}