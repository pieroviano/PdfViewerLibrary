// Ported from pdf.js v3.11.174 src/core/jpeg_stream.js (commit ce871674) and src/core/jpeg_stream.js at commit 79cabe36 (isImageStream),
// Apache-2.0. Copyright Mozilla Foundation.
// Left out: the browser-native decoding path of pdf.js HEAD (ImageDecoder / getTransferableImage, async decodeImage,
// getJpegImageInfo), which does not exist outside a browser. Every image is decoded by JpegImage.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>
    /// DCTDecode filter: decodes the whole JPEG on the first read and exposes the pixel bytes (1, 3 or 4 bytes per
    /// pixel, see <see cref="ForceRGB"/> and <see cref="ForceRGBA"/>).
    /// </summary>
    public class JpegStream : DecodeStream
    {
        private readonly BaseStream _stream;
        private readonly int? _maybeLength;
        private readonly Dict _params;
        private byte[] _bytes;

        public JpegStream(BaseStream stream, int? maybeLength, Dict @params)
            : base(maybeLength ?? 0)
        {
            // Some images may contain 'junk' before the SOI (start-of-image) marker.
            // Note: this seems to mainly affect inline images.
            int ch;
            while ((ch = stream.GetByte()) != -1)
            {
                // Find the first byte of the SOI marker (0xFFD8).
                if (ch == 0xff)
                {
                    stream.Skip(-1); // Reset the stream position to the SOI.
                    break;
                }
            }

            _stream = stream;
            Dict = stream.Dict;
            _maybeLength = maybeLength;
            _params = @params;
        }

        /// <summary>Output as 3 bytes per pixel (gray and CMYK images are converted).</summary>
        public bool ForceRGB { get; set; }

        /// <summary>Output as 4 bytes per pixel.</summary>
        public bool ForceRGBA { get; set; }

        /// <summary>
        /// Output size in pixels (pdf.js <c>drawWidth</c>/<c>drawHeight</c>). Unlike pdf.js, where unset values
        /// produce no data, zero or negative values mean the size of the JPEG itself.
        /// </summary>
        public int DrawWidth { get; set; }

        public int DrawHeight { get; set; }

        public override BaseStream Source { get { return _stream; } }

        public override bool IsImageStream { get { return true; } }

        private byte[] Bytes
        {
            get
            {
                // If `maybeLength` is null, we get the entire stream.
                return _bytes ?? (_bytes = _stream.GetBytes(_maybeLength ?? 0));
            }
        }

        // pdf.js overrides ensureBuffer as a no-op: ReadBlock replaces the whole buffer.
        protected override byte[] EnsureBuffer(int requested)
        {
            return Buffer;
        }

        public override void ReadBlock()
        {
            CodecGuard.Run("DCT", ReadBlockCore);
        }

        private void ReadBlockCore()
        {
            if (Eof) return;
            int[] decodeTransform = null;
            int colorTransform = -1;

            // Checking if values need to be transformed before conversion.
            var decodeArr = Dict != null ? Dict.GetArray("D", "Decode") as List<object> : null;
            if ((ForceRGBA || ForceRGB) && decodeArr != null)
            {
                object bpc = Dict.Get("BPC", "BitsPerComponent");
                int bitsPerComponent = PdfNumber.IsNumber(bpc) && PdfNumber.ToDouble(bpc) != 0
                    ? JpegImage.ToInt32(PdfNumber.ToDouble(bpc)) : 8;
                int decodeArrLength = decodeArr.Count;
                var transform = new int[decodeArrLength];
                bool transformNeeded = false;
                int maxValue = (1 << bitsPerComponent) - 1;
                for (int i = 0; i < decodeArrLength; i += 2)
                {
                    double d0 = Num(decodeArr, i), d1 = Num(decodeArr, i + 1);
                    transform[i] = JpegImage.ToInt32((d1 - d0) * 256);
                    if (i + 1 < decodeArrLength) transform[i + 1] = JpegImage.ToInt32(d0 * maxValue);
                    // JS reads transform[i + 1] back as undefined for an odd-length array, which is never 0.
                    if (transform[i] != 256 || i + 1 >= decodeArrLength || transform[i + 1] != 0)
                    {
                        transformNeeded = true;
                    }
                }
                if (transformNeeded) decodeTransform = transform;
            }
            // Fetching the 'ColorTransform' entry, if it exists.
            if (_params != null)
            {
                object ct = _params.Get("ColorTransform");
                if (PdfNumber.IsInteger(ct)) colorTransform = PdfNumber.ToInt(ct);
            }
            var jpegImage = new JpegImage(decodeTransform, colorTransform);

            jpegImage.Parse(Bytes);
            int width = DrawWidth > 0 ? DrawWidth : jpegImage.Width;
            int height = DrawHeight > 0 ? DrawHeight : jpegImage.Height;
            byte[] data = jpegImage.GetData(width, height, ForceRGBA, ForceRGB, true);
            Buffer = data;
            BufferLength = data.Length;
            Eof = true;
        }

        private static double Num(List<object> list, int i)
        {
            if (i < list.Count && PdfNumber.IsNumber(list[i])) return PdfNumber.ToDouble(list[i]);
            return double.NaN;
        }
    }
}
