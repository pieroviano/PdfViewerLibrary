namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>Plain parameter bag for the HTML export of the managed engine.</summary>
    public class ExportHtmlParams : IExportHtmlParams
    {
        public string ImageExtension { get; set; } = "jpg";

        public string EncodeName { get; set; } = "UTF-8";

        public bool OutputHiddenText { get; set; }

        public bool IgnoreImages { get; set; }

        public bool HtmlLinks { get; set; } = true;

        public bool ComplexMode { get; set; }

        public bool NoFrames { get; set; }

        public double Zoom { get; set; } = 1;

        public int JpegQuality { get; set; } = 75;
    }
}
