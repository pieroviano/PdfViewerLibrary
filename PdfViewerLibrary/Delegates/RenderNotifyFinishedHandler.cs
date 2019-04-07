using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Delegates
{
    public delegate void RenderNotifyFinishedHandler(int page, [MarshalAs(UnmanagedType.U1)] bool bSuccesss);
}