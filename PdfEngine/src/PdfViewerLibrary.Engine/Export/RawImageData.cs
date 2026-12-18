// Original code for PdfViewerLibrary.Engine, the C# PDF engine: a raw pixel buffer, the System.Drawing free counterpart
// of the bitmaps the image export returns.
using System;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>The pixel layout of a <see cref="RawImageData"/>.</summary>
    public enum RawImageFormat
    {
        /// <summary>One byte per pixel, 0 is black.</summary>
        Gray8,

        /// <summary>Three bytes per pixel in the order red, green, blue.</summary>
        Rgb24,

        /// <summary>Four bytes per pixel in the order blue, green, red, alpha (non premultiplied).</summary>
        Bgra32,
    }

    /// <summary>A raw image: size, stride, pixel format and the bytes (rows from the top).</summary>
    public sealed class RawImageData
    {
        public RawImageData(int width, int height, int stride, RawImageFormat format, byte[] data)
        {
            if (data == null) throw new ArgumentNullException("data");
            if (width <= 0) throw new ArgumentOutOfRangeException("width");
            if (height <= 0) throw new ArgumentOutOfRangeException("height");
            if (stride < width * BytesPerPixel(format)) throw new ArgumentOutOfRangeException("stride");
            if (data.Length < (long)stride * height) throw new ArgumentException("The buffer is too small.", "data");
            Width = width;
            Height = height;
            Stride = stride;
            Format = format;
            Data = data;
        }

        public int Width { get; private set; }

        public int Height { get; private set; }

        /// <summary>The bytes from the start of a row to the start of the next.</summary>
        public int Stride { get; private set; }

        public RawImageFormat Format { get; private set; }

        public byte[] Data { get; private set; }

        /// <summary>The bytes of a pixel of the format.</summary>
        public static int BytesPerPixel(RawImageFormat format)
        {
            switch (format)
            {
                case RawImageFormat.Gray8: return 1;
                case RawImageFormat.Rgb24: return 3;
                default: return 4;
            }
        }

        /// <summary>PNG data of the image (gray, RGB or RGBA).</summary>
        public byte[] ToPng()
        {
            return PngEncoder.Encode(Data, Width, Height, Stride, Format);
        }

        /// <summary>Baseline JPEG data (quality 1 to 100); a Bgra32 image is written without its alpha.</summary>
        public byte[] ToJpeg(int quality)
        {
            if (Format == RawImageFormat.Gray8) return JpegEncoder.Encode(Data, Width, Height, Stride, 1, false, quality);
            return JpegEncoder.Encode(Data, Width, Height, Stride, Format == RawImageFormat.Rgb24 ? 3 : 4, Format == RawImageFormat.Bgra32,
                quality);
        }
    }
}
