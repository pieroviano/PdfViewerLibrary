using System.Runtime.InteropServices;
using PdfViewerLibrary.Interfaces;
using PDFLibNet32;

namespace PdfViewerLibrary.Wrapping.x86
{
    public class PdfParam
        : IPdfParam
    {
        public virtual string ErrorFile
        {
            get =>
                xPDFParams.ErrorFile;
            set =>
                xPDFParams.ErrorFile = value;
        }

        public virtual bool ErrorQuiet
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                xPDFParams.ErrorQuiet;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                xPDFParams.ErrorQuiet = value;
        }

        public virtual bool VectorAntiAlias
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                xPDFParams.VectorAntialias;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                xPDFParams.VectorAntialias = value;
        }

        public virtual bool AntiAlias
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                xPDFParams.Antialias;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                xPDFParams.Antialias = value;
        }

        public virtual string FileName
        {
            get =>
                xPDFParams.FileName;
            set =>
                xPDFParams.FileName = value;
        }
    }
}