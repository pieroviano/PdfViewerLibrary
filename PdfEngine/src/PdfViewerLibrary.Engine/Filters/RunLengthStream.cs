// Ported from pdf.js src/core/run_length_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    internal sealed class RunLengthStream : DecodeStream
    {
        private readonly BaseStream _stream;

        public RunLengthStream(BaseStream str, int maybeLength) : base(maybeLength)
        {
            _stream = str;
            Dict = str.Dict;
        }

        public override BaseStream Source { get { return _stream; } }

        public override void ReadBlock()
        {
            // The repeat header has the following format. The first byte defines the type of run and the number of
            // bytes to repeat/copy: n = 0 through 127 - copy the next n bytes (in addition to the second byte of the
            // header), n = 129 through 255 - duplicate the second byte of the header (257 - n) times, n = 128 - end.
            System.ArraySegment<byte> header = _stream.GetBytesSegment(2);
            if (header.Count < 2 || header.Array[header.Offset] == 128)
            {
                Eof = true;
                return;
            }
            int h0 = header.Array[header.Offset];
            byte h1 = header.Array[header.Offset + 1];

            byte[] buffer;
            int bufferLength = BufferLength;
            int n = h0;
            if (n < 128)
            {
                // Copy n bytes.
                buffer = EnsureBuffer(bufferLength + n + 1);
                buffer[bufferLength++] = h1;
                if (n > 0)
                {
                    System.ArraySegment<byte> source = _stream.GetBytesSegment(n);
                    if (source.Count > 0) System.Buffer.BlockCopy(source.Array, source.Offset, buffer, bufferLength, source.Count);
                    bufferLength += n;
                }
            }
            else
            {
                n = 257 - n;
                buffer = EnsureBuffer(bufferLength + n + 1);
                for (int k = 0; k < n; k++) buffer[bufferLength + k] = h1;
                bufferLength += n;
            }
            BufferLength = bufferLength;
        }
    }
}
