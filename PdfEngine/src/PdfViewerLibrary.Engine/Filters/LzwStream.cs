// Ported from pdf.js src/core/lzw_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>LZW decoder (LZWDecode) with the /EarlyChange parameter.</summary>
    internal sealed class LzwStream : DecodeStream
    {
        private const int MaxLzwDictionarySize = 4096;

        private readonly BaseStream _stream;
        private int _cachedData;
        private int _bitsCached;

        // pdf.js lzwState.
        private readonly int _earlyChange;
        private int _codeLength = 9;
        private int _nextCode = 258;
        private readonly byte[] _dictionaryValues = new byte[MaxLzwDictionarySize];
        private readonly ushort[] _dictionaryLengths = new ushort[MaxLzwDictionarySize];
        private readonly ushort[] _dictionaryPrevCodes = new ushort[MaxLzwDictionarySize];
        private readonly byte[] _currentSequence = new byte[MaxLzwDictionarySize];
        private int _currentSequenceLength;
        // -1 stands for JS null/undefined (no previous code, or the stream ended).
        private int _prevCode = -1;

        public LzwStream(BaseStream str, int maybeLength, int earlyChange) : base(maybeLength)
        {
            _stream = str;
            Dict = str.Dict;
            _earlyChange = earlyChange;
            for (int i = 0; i < 256; i++)
            {
                _dictionaryLengths[i] = 1;
                _dictionaryValues[i] = (byte)i;
            }
        }

        public override BaseStream Source { get { return _stream; } }

        // Returns -1 (JS null) at the end of the data.
        private int ReadBits(int n)
        {
            int bitsCached = _bitsCached;
            int cachedData = _cachedData;
            while (bitsCached < n)
            {
                int c = _stream.GetByte();
                if (c == -1)
                {
                    Eof = true;
                    return -1;
                }
                cachedData = (cachedData << 8) | c;
                bitsCached += 8;
            }
            _bitsCached = bitsCached -= n;
            _cachedData = cachedData;
            return (int)(((uint)cachedData >> bitsCached) & (uint)((1 << n) - 1));
        }

        // Math.min(Math.log(x) / Math.LN2 + 1, 12) | 0 for a power of two x.
        private static int GrownCodeLength(int x)
        {
            if (x <= 0) return 0;
            int log2 = 0;
            while ((1 << (log2 + 1)) <= x && log2 < 30) log2++;
            return System.Math.Min(log2 + 1, 12);
        }

        public override void ReadBlock()
        {
            const int blockSize = 512, decodedSizeDelta = blockSize;
            int estimatedDecodedSize = blockSize * 2;
            int i, j, q;

            int earlyChange = _earlyChange;
            int nextCode = _nextCode;
            byte[] dictionaryValues = _dictionaryValues;
            ushort[] dictionaryLengths = _dictionaryLengths;
            ushort[] dictionaryPrevCodes = _dictionaryPrevCodes;
            int codeLength = _codeLength;
            int prevCode = _prevCode;
            byte[] currentSequence = _currentSequence;
            int currentSequenceLength = _currentSequenceLength;

            int decodedLength = 0;
            int currentBufferLength = BufferLength;
            byte[] buffer = EnsureBuffer(BufferLength + estimatedDecodedSize);

            for (i = 0; i < blockSize; i++)
            {
                int code = ReadBits(codeLength);
                bool hasPrev = currentSequenceLength > 0;
                // A null code (end of data) compares below 256 and stores 0, like in pdf.js.
                if (code < 256)
                {
                    currentSequence[0] = (byte)(code < 0 ? 0 : code);
                    currentSequenceLength = 1;
                }
                else if (code >= 258)
                {
                    if (code < nextCode)
                    {
                        currentSequenceLength = dictionaryLengths[code];
                        for (j = currentSequenceLength - 1, q = code; j >= 0; j--)
                        {
                            currentSequence[j] = dictionaryValues[q];
                            q = dictionaryPrevCodes[q];
                        }
                    }
                    else
                    {
                        currentSequence[currentSequenceLength++] = currentSequence[0];
                    }
                }
                else if (code == 256)
                {
                    codeLength = 9;
                    nextCode = 258;
                    currentSequenceLength = 0;
                    continue;
                }
                else
                {
                    Eof = true;
                    break;
                }

                if (hasPrev)
                {
                    // Typed-array writes past the dictionary are dropped in pdf.js; a missing previous code
                    // (NaN) stores 0.
                    if (nextCode < MaxLzwDictionarySize)
                    {
                        dictionaryPrevCodes[nextCode] = (ushort)(prevCode < 0 ? 0 : prevCode);
                        dictionaryLengths[nextCode] = (ushort)(prevCode < 0 ? 0 : dictionaryLengths[prevCode] + 1);
                        dictionaryValues[nextCode] = currentSequence[0];
                    }
                    nextCode++;
                    int x = nextCode + earlyChange;
                    codeLength = (x & (x - 1)) != 0 ? codeLength : GrownCodeLength(x);
                }
                prevCode = code;

                decodedLength += currentSequenceLength;
                if (estimatedDecodedSize < decodedLength)
                {
                    do
                    {
                        estimatedDecodedSize += decodedSizeDelta;
                    } while (estimatedDecodedSize < decodedLength);
                    buffer = EnsureBuffer(BufferLength + estimatedDecodedSize);
                }
                for (j = 0; j < currentSequenceLength; j++)
                {
                    buffer[currentBufferLength++] = currentSequence[j];
                }
            }
            _nextCode = nextCode;
            _codeLength = codeLength;
            _prevCode = prevCode;
            _currentSequenceLength = currentSequenceLength;

            BufferLength = currentBufferLength;
        }
    }
}
