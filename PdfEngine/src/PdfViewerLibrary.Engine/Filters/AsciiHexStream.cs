// Ported from pdf.js src/core/ascii_hex_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    internal sealed class AsciiHexStream : DecodeStream
    {
        private readonly BaseStream _stream;
        private int _firstDigit = -1;

        // Most streams grow when decoded, but AsciiHex streams shrink by 50%.
        public AsciiHexStream(BaseStream str, int maybeLength) : base(maybeLength > 0 ? (maybeLength + 1) / 2 : maybeLength)
        {
            _stream = str;
            Dict = str.Dict;
        }

        public override BaseStream Source { get { return _stream; } }

        public override void ReadBlock()
        {
            const int UPSTREAM_BLOCK_SIZE = 8000;
            System.ArraySegment<byte> bytes = _stream.GetBytesSegment(UPSTREAM_BLOCK_SIZE);
            if (bytes.Count == 0)
            {
                Eof = true;
                return;
            }

            int maxDecodeLength = (bytes.Count + 1) >> 1;
            byte[] buffer = EnsureBuffer(BufferLength + maxDecodeLength);
            int bufferLength = BufferLength;

            int firstDigit = _firstDigit;
            for (int n = 0; n < bytes.Count; n++)
            {
                int ch = bytes.Array[bytes.Offset + n];
                int digit;
                if (ch >= 0x30 && ch <= 0x39) // '0'..'9'
                {
                    digit = ch & 0x0f;
                }
                else if ((ch >= 0x41 && ch <= 0x46) || (ch >= 0x61 && ch <= 0x66)) // 'A'..'F', 'a'..'f'
                {
                    digit = (ch & 0x0f) + 9;
                }
                else if (ch == 0x3e) // '>'
                {
                    Eof = true;
                    break;
                }
                else
                {
                    // Probably whitespace, ignoring.
                    continue;
                }
                if (firstDigit < 0)
                {
                    firstDigit = digit;
                }
                else
                {
                    buffer[bufferLength++] = (byte)((firstDigit << 4) | digit);
                    firstDigit = -1;
                }
            }
            if (firstDigit >= 0 && Eof)
            {
                // Incomplete byte.
                buffer[bufferLength++] = (byte)(firstDigit << 4);
                firstDigit = -1;
            }
            _firstDigit = firstDigit;
            BufferLength = bufferLength;
        }
    }
}
