using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Interfaces
{
    public interface IPdfParam
    {
        string ErrorFile { get; set; }
        bool ErrorQuiet { [return: MarshalAs(UnmanagedType.U1)] get; [param: MarshalAs(UnmanagedType.U1)] set; }
        bool VectorAntiAlias { [return: MarshalAs(UnmanagedType.U1)] get; [param: MarshalAs(UnmanagedType.U1)] set; }
        bool AntiAlias { [return: MarshalAs(UnmanagedType.U1)] get; [param: MarshalAs(UnmanagedType.U1)] set; }
        string FileName { get; set; }
    }
}