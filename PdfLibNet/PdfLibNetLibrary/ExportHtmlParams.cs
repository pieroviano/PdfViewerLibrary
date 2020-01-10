using System.Runtime.InteropServices;

namespace PdfLibNetLibrary
{
    public class ExportHtmlParams
    {
        // Fields
        private int jpegQuality = 0x55;
        private string imgExt = "png";
        private string encName = "UTF-8";
        private double zoom = 1.5;
        private bool noFrames = false;
        private bool complexMode = true;
        private bool htmlLinks = true;
        private bool ignoreImages = false;
        private bool outputHiddenText = false;

        // Properties
        public string ImageExtension
        {
            get =>
                this.imgExt;
            set =>
                this.imgExt = value;
        }

        public string EncodeName
        {
            get =>
                this.encName;
            set =>
                this.encName = value;
        }

        public bool OutputHiddenText
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                this.outputHiddenText;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                this.outputHiddenText = value;
        }

        public bool IgnoreImages
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                this.ignoreImages;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                this.ignoreImages = value;
        }

        public bool HtmlLinks
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                this.htmlLinks;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                this.htmlLinks = value;
        }

        public bool ComplexMode
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                this.complexMode;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                this.complexMode = value;
        }

        public bool NoFrames
        {
            [return: MarshalAs(UnmanagedType.U1)]
            get =>
                this.noFrames;
            [param: MarshalAs(UnmanagedType.U1)]
            set =>
                this.noFrames = value;
        }

        public double Zoom
        {
            get =>
                this.zoom;
            set =>
                this.zoom = value;
        }

        public int JpegQuality
        {
            get =>
                this.jpegQuality;
            set =>
                this.jpegQuality = value;
        }
    }
}
