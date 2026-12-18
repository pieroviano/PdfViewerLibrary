// Ported from pdf.js src/shared/util.js (ImageKind) and the image data objects of src/core/image.js, part of
// PdfViewerLibrary.Engine (pdf.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation.
namespace PdfViewerLibrary.Engine.Images
{
    /// <summary>Pixel layout of <see cref="ImageData.Data"/> (pdf.js <c>ImageKind</c>; the values are the same).</summary>
    public enum ImageKind
    {
        None = 0,

        /// <summary>One bit per pixel, rows padded to whole bytes; 0 is black, 1 is white.</summary>
        Grayscale1Bpp = 1,

        /// <summary>Three bytes per pixel: R, G, B.</summary>
        Rgb24Bpp = 2,

        /// <summary>Four bytes per pixel: R, G, B, A (not premultiplied).</summary>
        Rgba32Bpp = 3,
    }

    /// <summary>A decoded image (the object <c>PDFImage.createImageData</c> returns in pdf.js).</summary>
    public sealed class ImageData
    {
        public int Width { get; set; }
        public int Height { get; set; }

        /// <summary>The /Interpolate flag of the image.</summary>
        public bool Interpolate { get; set; }

        public ImageKind Kind { get; set; }

        /// <summary>The pixels as described by <see cref="Kind"/>.</summary>
        public byte[] Data { get; set; }
    }

    /// <summary>An image mask (the object <c>PDFImage.createMask</c> returns in pdf.js).</summary>
    public sealed class ImageMaskData
    {
        /// <summary>
        /// True when the mask is a single pixel which paints nothing but the fill colour; the other members are
        /// not set then.
        /// </summary>
        public bool IsSingleOpaquePixel { get; set; }

        public int Width { get; set; }
        public int Height { get; set; }
        public bool Interpolate { get; set; }

        /// <summary>
        /// One bit per pixel, rows padded to whole bytes, already inverted for /Decode [1 0]: a 0 bit is painted
        /// with the fill colour, a 1 bit is left transparent.
        /// </summary>
        public byte[] Data { get; set; }
    }
}
