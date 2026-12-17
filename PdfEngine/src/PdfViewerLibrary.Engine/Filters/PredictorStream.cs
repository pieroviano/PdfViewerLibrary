// Ported from pdf.js src/core/predictor_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// The JS constructor returns the wrapped stream when no prediction applies; here that is the static Create factory.
using System;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>Undoes the TIFF (2) and PNG (10..15) predictors of Flate and LZW streams.</summary>
    internal sealed class PredictorStream : DecodeStream
    {
        private readonly BaseStream _stream;
        private readonly int _predictor;
        private readonly int _colors;
        private readonly int _bits;
        private readonly int _columns;
        private readonly int _pixBytes;
        private readonly int _rowBytes;

        /// <summary>Returns <paramref name="str"/> itself when <paramref name="params"/> asks for no prediction.</summary>
        public static BaseStream Create(BaseStream str, int maybeLength, Dict @params)
        {
            if (@params == null) return str; // no prediction
            int predictor = IntParam(@params.Get("Predictor"), 1);
            if (predictor <= 1) return str; // no prediction
            if (predictor != 2 && (predictor < 10 || predictor > 15))
            {
                throw new FormatError("Unsupported predictor: " + predictor);
            }
            return new PredictorStream(str, maybeLength, @params, predictor);
        }

        // JS `value || default`: missing, zero and non-numeric values select the default.
        private static int IntParam(object value, int @default)
        {
            if (!PdfNumber.IsNumber(value)) return @default;
            double d = PdfNumber.ToDouble(value);
            if (d == 0 || double.IsNaN(d)) return @default;
            return PdfNumber.ToInt(value);
        }

        private PredictorStream(BaseStream str, int maybeLength, Dict @params, int predictor) : base(maybeLength)
        {
            _predictor = predictor;
            _stream = str;
            Dict = str.Dict;

            _colors = IntParam(@params.Get("Colors"), 1);
            _bits = IntParam(@params.Get("BPC", "BitsPerComponent"), 8);
            _columns = IntParam(@params.Get("Columns"), 1);

            long pixBytes = ((long)_colors * _bits + 7) >> 3;
            long rowBytes = ((long)_columns * _colors * _bits + 7) >> 3;
            // pdf.js would misbehave (or exhaust memory) here; reject such parameters up front.
            if (pixBytes < 1 || rowBytes < 1 || rowBytes > (1 << 28))
            {
                throw new FormatError("Invalid predictor parameters: Colors=" + _colors + ", BitsPerComponent=" +
                    _bits + ", Columns=" + _columns);
            }
            _pixBytes = (int)pixBytes;
            _rowBytes = (int)rowBytes;
        }

        public override BaseStream Source { get { return _stream; } }

        public override void ReadBlock()
        {
            if (_predictor == 2) ReadBlockTiff();
            else ReadBlockPng();
        }

        // Reads one row, zero-padded to rowBytes when the data ends early; rawLength gets the real byte count.
        private byte[] ReadRow(int rowBytes, out int rawLength)
        {
            ArraySegment<byte> seg = _stream.GetBytesSegment(rowBytes);
            rawLength = seg.Count;
            var raw = new byte[rowBytes];
            if (seg.Count > 0) System.Buffer.BlockCopy(seg.Array, seg.Offset, raw, 0, seg.Count);
            return raw;
        }

        private void ReadBlockTiff()
        {
            int rowBytes = _rowBytes;

            int bufferLength = BufferLength;
            byte[] buffer = EnsureBuffer(bufferLength + rowBytes);

            int bits = _bits;
            int colors = _colors;

            int rawLength;
            byte[] rawBytes = ReadRow(rowBytes, out rawLength);
            Eof = rawLength == 0;
            if (Eof) return;

            int inbuf = 0, outbuf = 0;
            int inbits = 0, outbits = 0;
            int pos = bufferLength;
            int i;

            if (bits == 1 && colors == 1)
            {
                // Optimized version of the loop in the generic branch for 1 bit-per-component, 1 color images.
                for (i = 0; i < rowBytes; ++i)
                {
                    int c = rawBytes[i] ^ inbuf;
                    c ^= c >> 1;
                    c ^= c >> 2;
                    c ^= c >> 4;
                    inbuf = (c & 1) << 7;
                    buffer[pos++] = (byte)c;
                }
            }
            else if (bits == 8)
            {
                // A byte missing from a short last row decodes to 0 (NaN stored in a Uint8Array in pdf.js).
                for (i = 0; i < colors; ++i)
                {
                    buffer[pos++] = rawBytes[i];
                }
                for (; i < rowBytes; ++i)
                {
                    buffer[pos] = i < rawLength ? unchecked((byte)(buffer[pos - colors] + rawBytes[i])) : (byte)0;
                    pos++;
                }
            }
            else if (bits == 16)
            {
                int bytesPerPixel = colors * 2;
                for (i = 0; i < bytesPerPixel; ++i)
                {
                    buffer[pos++] = rawBytes[i];
                }
                for (; i < rowBytes; i += 2)
                {
                    int sum = ((rawBytes[i] & 0xff) << 8) +
                        (i + 1 < rowBytes ? rawBytes[i + 1] & 0xff : 0) +
                        ((buffer[pos - bytesPerPixel] & 0xff) << 8) +
                        (buffer[pos - bytesPerPixel + 1] & 0xff);
                    buffer[pos++] = (byte)((sum >> 8) & 0xff);
                    buffer[pos++] = (byte)(sum & 0xff);
                }
            }
            else
            {
                var compArray = new byte[colors + 1];
                int bitMask = (1 << bits) - 1;
                int j = 0, k = bufferLength;
                int columns = _columns;
                for (i = 0; i < columns; ++i)
                {
                    for (int kk = 0; kk < colors; ++kk)
                    {
                        if (inbits < bits)
                        {
                            inbuf = (inbuf << 8) | (j < rowBytes ? rawBytes[j] & 0xff : 0);
                            j++;
                            inbits += 8;
                        }
                        compArray[kk] = unchecked((byte)((compArray[kk] + (inbuf >> (inbits - bits))) & bitMask));
                        inbits -= bits;
                        outbuf = (outbuf << bits) | compArray[kk];
                        outbits += bits;
                        if (outbits >= 8)
                        {
                            buffer[k++] = (byte)((outbuf >> (outbits - 8)) & 0xff);
                            outbits -= 8;
                        }
                    }
                }
                if (outbits > 0)
                {
                    buffer[k++] = unchecked((byte)((outbuf << (8 - outbits)) + (inbuf & ((1 << (8 - outbits)) - 1))));
                }
            }
            BufferLength += rowBytes;
        }

        private void ReadBlockPng()
        {
            int rowBytes = _rowBytes;
            int pixBytes = _pixBytes;

            int predictor = _stream.GetByte();
            int rawLength;
            byte[] rawBytes = ReadRow(rowBytes, out rawLength);
            Eof = rawLength == 0;
            if (Eof) return;

            int bufferLength = BufferLength;
            byte[] buffer = EnsureBuffer(bufferLength + rowBytes);

            // The previous row lives in the buffer itself; the first row has an all-zero one.
            byte[] prevRow;
            int prev;
            if (bufferLength >= rowBytes)
            {
                prevRow = buffer;
                prev = bufferLength - rowBytes;
            }
            else
            {
                prevRow = new byte[rowBytes];
                prev = 0;
            }

            // Bytes missing from a short last row come out as 0 (NaN stored in a Uint8Array in pdf.js); only the
            // first rawLength bytes are decoded.
            int n = rawLength;
            int i, j = bufferLength, up, c;
            unchecked
            {
                switch (predictor)
                {
                    case 0:
                        for (i = 0; i < n; ++i) buffer[j++] = rawBytes[i];
                        break;
                    case 1:
                        for (i = 0; i < pixBytes && i < n; ++i) buffer[j++] = rawBytes[i];
                        for (; i < n; ++i)
                        {
                            buffer[j] = (byte)((buffer[j - pixBytes] + rawBytes[i]) & 0xff);
                            j++;
                        }
                        break;
                    case 2:
                        for (i = 0; i < n; ++i) buffer[j++] = (byte)((prevRow[prev + i] + rawBytes[i]) & 0xff);
                        break;
                    case 3:
                        for (i = 0; i < pixBytes && i < n; ++i) buffer[j++] = (byte)((prevRow[prev + i] >> 1) + rawBytes[i]);
                        for (; i < n; ++i)
                        {
                            buffer[j] = (byte)((((prevRow[prev + i] + buffer[j - pixBytes]) >> 1) + rawBytes[i]) & 0xff);
                            j++;
                        }
                        break;
                    case 4:
                        for (i = 0; i < pixBytes && i < n; ++i)
                        {
                            up = prevRow[prev + i];
                            c = rawBytes[i];
                            buffer[j++] = (byte)(up + c);
                        }
                        for (; i < n; ++i)
                        {
                            up = prevRow[prev + i];
                            int upLeft = prevRow[prev + i - pixBytes];
                            int left = buffer[j - pixBytes];
                            int p = left + up - upLeft;

                            int pa = p - left;
                            if (pa < 0) pa = -pa;
                            int pb = p - up;
                            if (pb < 0) pb = -pb;
                            int pc = p - upLeft;
                            if (pc < 0) pc = -pc;

                            c = rawBytes[i];
                            if (pa <= pb && pa <= pc) buffer[j++] = (byte)(left + c);
                            else if (pb <= pc) buffer[j++] = (byte)(up + c);
                            else buffer[j++] = (byte)(upLeft + c);
                        }
                        break;
                    default:
                        throw new FormatError("Unsupported predictor: " + predictor);
                }
            }
            // Zero-fill the missing tail (the buffer may hold stale data only if it was reused, which it is not).
            for (; j < bufferLength + rowBytes; j++) buffer[j] = 0;
            BufferLength += rowBytes;
        }
    }
}
