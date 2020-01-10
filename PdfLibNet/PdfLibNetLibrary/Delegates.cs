using System.Drawing;
using System.Runtime.InteropServices;

namespace PdfLibNetLibrary
{
    public delegate void ExportJpgFinishedHandler();
    public delegate bool ExportJpgProgressHandler(int pageCount, int currentPage);
    public delegate void PageChanged(int lastPage, int newPage);
    public delegate void PageZoomChanged(Size lastSize, Size newSize);
    public delegate void PDFLoadBeginHandler();
    public delegate void PDFLoadCompletedHandler();
    public unsafe delegate void ReadFromStreamHandler(byte* buffer, int dir, int pos, int len);
    public delegate void RenderFinishedHandler();
    public delegate void RenderNotifyFinishedHandler(int page, [MarshalAs(UnmanagedType.U1)] bool bSuccesss);
    public unsafe delegate void WriteToStreamHandler(char* text, int len);

}
