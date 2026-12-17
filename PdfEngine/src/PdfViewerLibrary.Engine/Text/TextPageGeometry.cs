// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code.
using System;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>
    /// Size and rotation of a page. The text is laid out in the unrotated page (the native output reads
    /// "Chapter Two gamma" from a page with /Rotate 90 as one ordinary line), while the word bounds are reported in the
    /// displayed (rotated) page.
    /// </summary>
    public struct TextPageGeometry
    {
        /// <summary>Width of the unrotated page, in points.</summary>
        public double Width;

        /// <summary>Height of the unrotated page, in points.</summary>
        public double Height;

        /// <summary>The page /Rotate: 0, 90, 180 or 270 (normalised).</summary>
        public int Rotation;

        public TextPageGeometry(double width, double height, int rotation)
        {
            Width = width;
            Height = height;
            Rotation = ((rotation % 360) + 360) % 360 / 90 * 90;
        }

        internal double DisplayedWidth { get { return Rotation % 180 == 0 ? Width : Height; } }

        internal double DisplayedHeight { get { return Rotation % 180 == 0 ? Height : Width; } }

        /// <summary>Maps a point of the displayed page back to the unrotated page.</summary>
        internal void ToUnrotated(double x, double y, out double u, out double v)
        {
            switch (Rotation)
            {
                case 90: u = y; v = DisplayedWidth - x; break;
                case 180: u = DisplayedWidth - x; v = DisplayedHeight - y; break;
                case 270: u = DisplayedHeight - y; v = x; break;
                default: u = x; v = y; break;
            }
        }
    }
}
