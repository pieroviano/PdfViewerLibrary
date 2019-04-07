using System.IO;
using System.Windows.Forms;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfViewer
    {
        IPdfWrapper PdfDocument { get; }
        int CurrentTab { get; set; }
        FormStartPosition StartPosition { get; set; }
        bool TopMost { get; set; }
        int Height { get; set; }
        int Width { get; set; }
        bool LoadStream(Stream fileStream);
        bool ShowStream(Stream fileStream);
        void Close();
        string Text { get; set; }

        DialogResult ShowDialog();
    }
}