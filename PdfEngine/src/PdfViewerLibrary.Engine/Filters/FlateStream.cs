// Ported from pdf.js src/core/flate_stream.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// Left out: the browser DecompressionStream path (asyncGetBytes / getImageData / isAsync); the JS inflater is the
// only decoder, so corrupt streams behave like in pdf.js.
using System;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>zlib/deflate decoder (FlateDecode).</summary>
    internal sealed partial class FlateStream : DecodeStream
    {
        private sealed class HuffmanTable
        {
            public readonly int[] Codes;
            public readonly int MaxLen;

            public HuffmanTable(int[] codes, int maxLen)
            {
                Codes = codes;
                MaxLen = maxLen;
            }
        }

        private static readonly HuffmanTable FixedLitCodeTab = new HuffmanTable(FixedLitCodes, 9);
        private static readonly HuffmanTable FixedDistCodeTab = new HuffmanTable(FixedDistCodes, 5);

        private readonly BaseStream _stream;
        private int _codeSize;
        private int _codeBuf;

        public FlateStream(BaseStream str, int maybeLength) : base(maybeLength)
        {
            _stream = str;
            Dict = str.Dict;

            int cmf = str.GetByte();
            int flg = str.GetByte();
            if (cmf == -1 || flg == -1)
            {
                throw new FormatError("Invalid header in flate stream: " + cmf + ", " + flg);
            }
            if ((cmf & 0x0f) != 0x08)
            {
                throw new FormatError("Unknown compression method in flate stream: " + cmf + ", " + flg);
            }
            if ((((cmf << 8) + flg) % 31) != 0)
            {
                throw new FormatError("Bad FCHECK in flate stream: " + cmf + ", " + flg);
            }
            if ((flg & 0x20) != 0)
            {
                throw new FormatError("FDICT bit set in flate stream: " + cmf + ", " + flg);
            }
        }

        public override BaseStream Source { get { return _stream; } }

        private int GetBits(int bits)
        {
            BaseStream str = _stream;
            int codeSize = _codeSize;
            int codeBuf = _codeBuf;

            int b;
            while (codeSize < bits)
            {
                if ((b = str.GetByte()) == -1)
                {
                    throw new FormatError("Bad encoding in flate stream");
                }
                codeBuf |= b << codeSize;
                codeSize += 8;
            }
            b = codeBuf & ((1 << bits) - 1);
            _codeBuf = codeBuf >> bits;
            _codeSize = codeSize -= bits;

            return b;
        }

        private int GetCode(HuffmanTable table)
        {
            BaseStream str = _stream;
            int[] codes = table.Codes;
            int maxLen = table.MaxLen;
            int codeSize = _codeSize;
            int codeBuf = _codeBuf;

            int b;
            while (codeSize < maxLen)
            {
                if ((b = str.GetByte()) == -1)
                {
                    // Premature end of stream. The code might still be valid; the codeSize < codeLen check below
                    // guards against an incomplete codeVal.
                    break;
                }
                codeBuf |= b << codeSize;
                codeSize += 8;
            }
            int code = codes[codeBuf & ((1 << maxLen) - 1)];
            int codeLen = code >> 16;
            int codeVal = code & 0xffff;
            if (codeLen < 1 || codeSize < codeLen)
            {
                throw new FormatError("Bad encoding in flate stream");
            }
            _codeBuf = codeBuf >> codeLen;
            _codeSize = codeSize - codeLen;
            return codeVal;
        }

        private static HuffmanTable GenerateHuffmanTable(byte[] lengths, int offset, int n)
        {
            // Find the max code length.
            int maxLen = 0;
            int i;
            for (i = 0; i < n; ++i)
            {
                if (lengths[offset + i] > maxLen) maxLen = lengths[offset + i];
            }

            // Build the table.
            int size = 1 << maxLen;
            var codes = new int[size];
            for (int len = 1, code = 0, skip = 2; len <= maxLen; ++len, code <<= 1, skip <<= 1)
            {
                for (int val = 0; val < n; ++val)
                {
                    if (lengths[offset + val] == len)
                    {
                        // Bit-reverse the code.
                        int code2 = 0;
                        int t = code;
                        for (i = 0; i < len; ++i)
                        {
                            code2 = (code2 << 1) | (t & 1);
                            t >>= 1;
                        }

                        // Fill the table entries.
                        int entry = (len << 16) | val;
                        for (i = code2; i < size; i += skip) codes[i] = entry;
                        ++code;
                    }
                }
            }

            return new HuffmanTable(codes, maxLen);
        }

        public override void ReadBlock()
        {
            try
            {
                ReadBlockCore();
            }
            catch (FormatError ex)
            {
                PdfLog.Information(ex.Message);
                Eof = true;
            }
        }

        private void ReadBlockCore()
        {
            byte[] buffer;
            int len;
            BaseStream str = _stream;
            int hdr = GetBits(3);
            if ((hdr & 1) != 0) Eof = true;
            hdr >>= 1;

            if (hdr == 0)
            {
                // Uncompressed block.
                ArraySegment<byte> header = str.GetBytesSegment(4);
                if (header.Count < 4) throw new FormatError("Bad block header in flate stream");
                byte[] h = header.Array;
                int ho = header.Offset;
                int blockLen = h[ho] | (h[ho + 1] << 8);
                int check = h[ho + 2] | (h[ho + 3] << 8);
                if (check != (~blockLen & 0xffff) && (blockLen != 0 || check != 0))
                {
                    // Ignoring error for bad "empty" block (see pdf.js issue 1277).
                    throw new FormatError("Bad uncompressed block length in flate stream");
                }

                _codeBuf = 0;
                _codeSize = 0;

                if (blockLen == 0)
                {
                    if (str.PeekByte() == -1) Eof = true;
                }
                else
                {
                    ArraySegment<byte> block = str.GetBytesSegment(blockLen);
                    int bufferLength = BufferLength;
                    int newLength = bufferLength + block.Count;
                    buffer = EnsureBuffer(newLength);
                    if (block.Count > 0) System.Buffer.BlockCopy(block.Array, block.Offset, buffer, bufferLength, block.Count);
                    BufferLength = newLength;
                    if (block.Count < blockLen) Eof = true;
                }
                return;
            }

            HuffmanTable litCodeTable;
            HuffmanTable distCodeTable;
            if (hdr == 1)
            {
                // Compressed block, fixed codes.
                litCodeTable = FixedLitCodeTab;
                distCodeTable = FixedDistCodeTab;
            }
            else if (hdr == 2)
            {
                // Compressed block, dynamic codes.
                int numLitCodes = GetBits(5) + 257;
                int numDistCodes = GetBits(5) + 1;
                int numCodeLenCodes = GetBits(4) + 4;

                // Build the code lengths code table.
                var codeLenCodeLengths = new byte[CodeLenCodeMap.Length];

                int i;
                for (i = 0; i < numCodeLenCodes; ++i)
                {
                    codeLenCodeLengths[CodeLenCodeMap[i]] = (byte)GetBits(3);
                }
                HuffmanTable codeLenCodeTab = GenerateHuffmanTable(codeLenCodeLengths, 0, codeLenCodeLengths.Length);

                // Build the literal and distance code tables.
                len = 0;
                i = 0;
                int codes = numLitCodes + numDistCodes;
                var codeLengths = new byte[codes];
                int bitsLength, bitsOffset, what;
                while (i < codes)
                {
                    int code = GetCode(codeLenCodeTab);
                    if (code == 16)
                    {
                        bitsLength = 2;
                        bitsOffset = 3;
                        what = len;
                    }
                    else if (code == 17)
                    {
                        bitsLength = 3;
                        bitsOffset = 3;
                        what = len = 0;
                    }
                    else if (code == 18)
                    {
                        bitsLength = 7;
                        bitsOffset = 11;
                        what = len = 0;
                    }
                    else
                    {
                        codeLengths[i++] = (byte)(len = code);
                        continue;
                    }

                    int repeatLen = GetBits(bitsLength) + bitsOffset;
                    if (repeatLen > 0)
                    {
                        // Like TypedArray.fill, the range is clamped to the array.
                        int fillEnd = Math.Min(i + repeatLen, codes);
                        for (int k = i; k < fillEnd; k++) codeLengths[k] = (byte)what;
                        i += repeatLen;
                    }
                }

                litCodeTable = GenerateHuffmanTable(codeLengths, 0, numLitCodes);
                distCodeTable = GenerateHuffmanTable(codeLengths, numLitCodes, codes - numLitCodes);
            }
            else
            {
                throw new FormatError("Unknown block type in flate stream");
            }

            buffer = Buffer;
            int limit = buffer != null ? buffer.Length : 0;
            int pos = BufferLength;
            try
            {
                while (true)
                {
                    int code1 = GetCode(litCodeTable);
                    if (code1 < 256)
                    {
                        if (pos + 1 >= limit)
                        {
                            buffer = EnsureBuffer(pos + 1);
                            limit = buffer.Length;
                        }
                        buffer[pos++] = (byte)code1;
                        continue;
                    }
                    if (code1 == 256)
                    {
                        BufferLength = pos;
                        return;
                    }
                    code1 -= 257;
                    // An out-of-range symbol reads "undefined" in pdf.js, which behaves as 0.
                    code1 = code1 < LengthDecode.Length ? LengthDecode[code1] : 0;
                    int code2 = code1 >> 16;
                    if (code2 > 0) code2 = GetBits(code2);
                    len = (code1 & 0xffff) + code2;
                    code1 = GetCode(distCodeTable);
                    code1 = code1 < DistDecode.Length ? DistDecode[code1] : 0;
                    code2 = code1 >> 16;
                    if (code2 > 0) code2 = GetBits(code2);
                    int dist = (code1 & 0xffff) + code2;
                    if (pos + len >= limit)
                    {
                        buffer = EnsureBuffer(pos + len);
                        limit = buffer.Length;
                    }
                    if (len <= dist)
                    {
                        // Non-overlapping copy (copyWithin in pdf.js).
                        CopyWithin(buffer, pos, pos - dist, pos - dist + len);
                        pos += len;
                    }
                    else if (dist <= pos)
                    {
                        for (int k = 0; k < len; ++k, ++pos) buffer[pos] = buffer[pos - dist];
                    }
                    else
                    {
                        // Distance reaches before the start: pdf.js reads undefined (0) there.
                        for (int k = 0; k < len; ++k, ++pos)
                        {
                            int src = pos - dist;
                            buffer[pos] = src >= 0 ? buffer[src] : (byte)0;
                        }
                    }
                }
            }
            catch (Exception)
            {
                BufferLength = pos;
                throw;
            }
        }

        // Array.prototype.copyWithin semantics (negative indices count from the end, ranges are clamped).
        private static void CopyWithin(byte[] buffer, int target, int start, int end)
        {
            int length = buffer.Length;
            int from = start < 0 ? Math.Max(length + start, 0) : Math.Min(start, length);
            int to = end < 0 ? Math.Max(length + end, 0) : Math.Min(end, length);
            int count = Math.Min(to - from, length - target);
            if (count > 0) System.Buffer.BlockCopy(buffer, from, buffer, target, count);
        }
    }
}
