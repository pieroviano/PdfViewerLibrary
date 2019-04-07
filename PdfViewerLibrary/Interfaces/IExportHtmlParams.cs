namespace PdfViewerLibrary.Interfaces
{
    public interface IExportHtmlParams
    {
        string ImageExtension { get; set; }
        string EncodeName { get; set; }
        bool OutputHiddenText { get; set; }
        bool IgnoreImages { get; set; }
        bool HtmlLinks { get; set; }
        bool ComplexMode { get; set; }
        bool NoFrames { get; set; }
        double Zoom { get; set; }
        int JpegQuality { get; set; }
    }
}