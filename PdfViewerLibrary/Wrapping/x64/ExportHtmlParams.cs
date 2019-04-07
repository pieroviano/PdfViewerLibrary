using PdfViewerLibrary.Interfaces;

namespace PdfViewerLibrary.Wrapping.x64
{
    public class ExportHtmlParams : IExportHtmlParams
    {
        public ExportHtmlParams()
        {
            Item = new PDFLibNet64.ExportHtmlParams();
        }

        public ExportHtmlParams(PDFLibNet64.ExportHtmlParams item)
        {
            Item = item;
        }

        public PDFLibNet64.ExportHtmlParams Item { get; }

        public string ImageExtension
        {
            get => Item.ImageExtension;
            set => Item.ImageExtension = value;
        }

        public string EncodeName
        {
            get => Item.EncodeName;
            set => Item.EncodeName = value;
        }

        public bool OutputHiddenText
        {
            get => Item.OutputHiddenText;
            set => Item.OutputHiddenText = value;
        }

        public bool IgnoreImages
        {
            get => Item.IgnoreImages;
            set => Item.IgnoreImages = value;
        }

        public bool HtmlLinks
        {
            get => Item.HtmlLinks;
            set => Item.HtmlLinks = value;
        }

        public bool ComplexMode
        {
            get => Item.ComplexMode;
            set => Item.ComplexMode = value;
        }

        public bool NoFrames
        {
            get => Item.NoFrames;
            set => Item.NoFrames = value;
        }

        public double Zoom
        {
            get => Item.Zoom;
            set => Item.Zoom = value;
        }

        public int JpegQuality
        {
            get => Item.JpegQuality;
            set => Item.JpegQuality = value;
        }
    }
}