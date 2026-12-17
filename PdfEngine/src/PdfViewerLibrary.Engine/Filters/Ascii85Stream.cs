// Ported from pdf.js src/core/ascii_85_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    internal sealed class Ascii85Stream : DecodeStream
    {
        private readonly byte[] _input = new byte[5];
        private readonly BaseStream _stream;

        public Ascii85Stream(BaseStream str, int maybeLength) : base(Shrink(maybeLength))
        {
            _stream = str;
            Dict = str.Dict;
        }

        // Most streams grow when decoded, but Ascii85 streams typically shrink by ~20%.
        private static int Shrink(int maybeLength)
        {
            return maybeLength > 0 ? (int)System.Math.Ceiling(maybeLength * 0.8) : maybeLength;
        }

        public override BaseStream Source { get { return _stream; } }

        public override void ReadBlock()
        {
            const int TILDA_CHAR = 0x7e; // '~'
            const int Z_LOWER_CHAR = 0x7a; // 'z'
            const int EOF = -1;

            BaseStream str = _stream;

            int c = str.GetByte();
            while (CoreUtils.IsWhiteSpace(c)) c = str.GetByte();

            if (c == EOF || c == TILDA_CHAR)
            {
                Eof = true;
                return;
            }

            int bufferLength = BufferLength;
            byte[] buffer;
            int i;

            // Special code for z.
            if (c == Z_LOWER_CHAR)
            {
                buffer = EnsureBuffer(bufferLength + 4);
                for (i = bufferLength; i < bufferLength + 4; i++) buffer[i] = 0;
                BufferLength += 4;
            }
            else
            {
                byte[] input = _input;
                input[0] = (byte)c;
                for (i = 1; i < 5; ++i)
                {
                    c = str.GetByte();
                    while (CoreUtils.IsWhiteSpace(c)) c = str.GetByte();

                    input[i] = (byte)c;

                    if (c == EOF || c == TILDA_CHAR) break;
                }
                buffer = EnsureBuffer(bufferLength + i - 1);
                BufferLength += i - 1;

                // Partial ending.
                if (i < 5)
                {
                    for (int k = i; k < 5; k++) input[k] = 0x21 + 84;
                    Eof = true;
                }
                long t = 0;
                for (i = 0; i < 5; ++i) t = t * 85 + (input[i] - 0x21);

                // Writes past the end of the buffer are dropped, as for a typed array in pdf.js.
                for (i = 3; i >= 0; --i)
                {
                    if (bufferLength + i < buffer.Length) buffer[bufferLength + i] = (byte)(t & 0xff);
                    t >>= 8;
                }
            }
        }
    }
}
