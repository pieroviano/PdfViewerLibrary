namespace PdfViewerLibrary.Interfaces
{
    public interface ILinkDest
    {
        int Page { get; }

        bool ChangeZoom { get; }

        bool ChangeTop { get; }

        bool ChangeLeft { get; }

        double Zoom { get; }

        double Bottom { get; }

        double Top { get; }

        double Right { get; }

        double Left { get; }
    }
}