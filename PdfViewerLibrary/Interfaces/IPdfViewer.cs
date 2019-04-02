using System.Windows.Forms;
using PDFLibNet;

namespace PDFViewer.Interfaces
{
    public interface IPdfViewer
    {
        PDFWrapper PdfDocument { get; }
        int CurrentTab { get; set; }
        FormStartPosition StartPosition { get; set; }
        bool TopMost { get; set; }
        int Height { get; set; }
        int Width { get; set; }
        bool LoadStream(System.IO.Stream fileStream);
        bool ShowStream(System.IO.Stream fileStream);
        void Close();
        DialogResult ShowDialog();
    }
}