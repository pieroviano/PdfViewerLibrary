using System.Drawing;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfTextWord
    {
        string Word { get; }

        Color ForeColor { get; }

        Rectangle Bounds { get; }

        double FontSize { get; }

        string FontName { get; }

        int Length { get; }
    }
}