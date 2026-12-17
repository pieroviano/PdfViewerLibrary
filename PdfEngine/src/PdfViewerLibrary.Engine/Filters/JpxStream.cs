// Ported from pdf.js src/core/jpx_stream.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// SMaskInData is not handled here in v3.11.174 either: it is read by the image layer (image.js).
using System;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>
    /// JPEG 2000 decoding stream: the whole image is decoded on the first read and the interleaved 8-bit samples
    /// (width x height x components) become the stream's data.
    /// </summary>
    public sealed class JpxStream : DecodeStream
    {
        private readonly BaseStream _stream;
        private readonly int _maybeLength;
        private byte[] _bytes;

        public JpxStream(BaseStream stream, int maybeLength, Dict @params)
            : base(maybeLength)
        {
            _stream = stream;
            Dict = stream.Dict;
            _maybeLength = maybeLength;
            Params = @params;
        }

        public Dict Params { get; private set; }

        public override BaseStream Source { get { return _stream; } }

        // If maybeLength is 0, we get the entire stream.
        private byte[] Bytes
        {
            get { return _bytes ?? (_bytes = _stream.GetBytes(_maybeLength)); }
        }

        // No-op as in pdf.js: ReadBlock always parses the entire image and inserts all of its data into the buffer.
        protected override byte[] EnsureBuffer(int requested)
        {
            return Buffer;
        }

        public override void ReadBlock()
        {
            CodecGuard.Run("JPX", ReadBlockCore);
        }

        private void ReadBlockCore()
        {
            if (Eof)
            {
                return;
            }
            var jpxImage = new JpxImage();
            jpxImage.Parse(Bytes);

            int width = jpxImage.Width;
            int height = jpxImage.Height;
            int componentsCount = jpxImage.ComponentsCount;
            int tileCount = jpxImage.Tiles.Count;
            if (tileCount == 1)
            {
                Buffer = jpxImage.Tiles[0].Items;
            }
            else
            {
                long total = (long)width * height * componentsCount;
                if (total < 0 || total > int.MaxValue)
                {
                    throw new JpxException("Invalid image dimensions");
                }
                var data = new byte[total];

                for (int k = 0; k < tileCount; k++)
                {
                    JpxTile tileComponents = jpxImage.Tiles[k];
                    int tileWidth = tileComponents.Width;
                    int tileHeight = tileComponents.Height;
                    int tileLeft = tileComponents.Left;
                    int tileTop = tileComponents.Top;

                    byte[] src = tileComponents.Items;
                    int srcPosition = 0;
                    long dataPosition = ((long)width * tileTop + tileLeft) * componentsCount;
                    int imgRowSize = width * componentsCount;
                    int tileRowSize = tileWidth * componentsCount;

                    for (int j = 0; j < tileHeight; j++)
                    {
                        // subarray() clamps to the source; set() throws when the row does not fit.
                        int rowLength = Math.Max(0, Math.Min(tileRowSize, src.Length - srcPosition));
                        if (dataPosition < 0 || dataPosition + rowLength > data.Length)
                        {
                            throw new JpxException("Invalid tile position");
                        }
                        System.Buffer.BlockCopy(src, srcPosition, data, (int)dataPosition, rowLength);
                        srcPosition += tileRowSize;
                        dataPosition += imgRowSize;
                    }
                }
                Buffer = data;
            }
            BufferLength = Buffer.Length;
            Eof = true;
        }
    }
}
