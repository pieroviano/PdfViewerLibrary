// Ported from pdf.js src/core/arithmetic_decoder.js (v3.11.174, commit ce871674), Apache-2.0.
// Copyright Mozilla Foundation.
namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>
    /// QM-coder arithmetic decoder (JPEG 2000 Part I, Annex C.3), shared by the JBIG2 and JPEG 2000 decoders.
    /// Contexts are packed into one byte: the upper 7 bits are the state index, the lowest bit is the MPS.
    /// </summary>
    internal sealed class ArithmeticDecoder
    {
        // Table C-2: Qe, NMPS, NLPS, SWITCH
        private static readonly int[] QeTableQe =
        {
            0x5601, 0x3401, 0x1801, 0x0ac1, 0x0521, 0x0221, 0x5601, 0x5401, 0x4801, 0x3801, 0x3001, 0x2401,
            0x1c01, 0x1601, 0x5601, 0x5401, 0x5101, 0x4801, 0x3801, 0x3401, 0x3001, 0x2801, 0x2401, 0x2201,
            0x1c01, 0x1801, 0x1601, 0x1401, 0x1201, 0x1101, 0x0ac1, 0x09c1, 0x08a1, 0x0521, 0x0441, 0x02a1,
            0x0221, 0x0141, 0x0111, 0x0085, 0x0049, 0x0025, 0x0015, 0x0009, 0x0005, 0x0001, 0x5601,
        };

        private static readonly int[] QeTableNmps =
        {
            1, 2, 3, 4, 5, 38, 7, 8, 9, 10, 11, 12, 13, 29, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28,
            29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 45, 46,
        };

        private static readonly int[] QeTableNlps =
        {
            1, 6, 9, 12, 29, 33, 6, 14, 14, 14, 17, 18, 20, 21, 14, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 23, 24,
            25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 46,
        };

        private static readonly byte[] QeTableSwitch =
        {
            1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        };

        private readonly byte[] _data;
        private readonly int _dataEnd;
        private int _bp;
        private int _chigh;
        private int _clow;
        private int _ct;
        private int _a;

        // C.3.5 Initialisation of the decoder (INITDEC)
        public ArithmeticDecoder(byte[] data, int start, int end)
        {
            _data = data;
            _bp = start;
            _dataEnd = end;

            _chigh = At(start);
            _clow = 0;

            ByteIn();

            _chigh = ((_chigh << 7) & 0xffff) | ((_clow >> 9) & 0x7f);
            _clow = (_clow << 7) & 0xffff;
            _ct -= 7;
            _a = 0x8000;
        }

        // Reads past the array behave like undefined in JavaScript, which every use here turns into 0.
        private int At(int index)
        {
            return (uint)index < (uint)_data.Length ? _data[index] : 0;
        }

        // Bytes read past the end of the data. JBIG2 sets LimitOverrun (a decoder that keeps going this far loops on garbage);
        // JPX leaves it off because truncated code-blocks are legitimate there.
        public bool LimitOverrun { get; set; }
        private int _overrun;

        /// <summary>True once the decoder has read up to the end of its data.</summary>
        public bool IsExhausted { get { return _bp >= _dataEnd || _atMarker; } }

        private bool _atMarker;
        private const int MaxOverrun = 1 << 16;

        // C.3.4 Compressed data input (BYTEIN)
        private void ByteIn()
        {
            int bp = _bp;

            if (At(bp) == 0xff)
            {
                if (At(bp + 1) > 0x8f)
                {
                    _clow += 0xff00;
                    _ct = 8;
                    _atMarker = true;
                }
                else
                {
                    bp++;
                    _clow += At(bp) << 9;
                    _ct = 7;
                    _bp = bp;
                }
            }
            else
            {
                bp++;
                if (LimitOverrun && bp >= _dataEnd && ++_overrun > MaxOverrun)
                {
                    throw new PdfViewerLibrary.Engine.Core.FormatError("The arithmetic-coded data ended unexpectedly.");
                }
                _clow += bp < _dataEnd ? At(bp) << 8 : 0xff00;
                _ct = 8;
                _bp = bp;
            }
            if (_clow > 0xffff)
            {
                _chigh += _clow >> 16;
                _clow &= 0xffff;
            }
        }

        // C.3.2 Decoding a decision (DECODE)
        public int ReadBit(byte[] contexts, int pos)
        {
            // A position outside the table reads as state 0 / MPS 0 and is not stored, like an Int8Array.
            bool inRange = (uint)pos < (uint)contexts.Length;
            int cxValue = inRange ? contexts[pos] : 0;
            int cxIndex = cxValue >> 1;
            int cxMps = cxValue & 1;
            int qeIcx = QeTableQe[cxIndex];
            int d;
            int a = _a - qeIcx;

            if (_chigh < qeIcx)
            {
                // exchangeLps
                if (a < qeIcx)
                {
                    a = qeIcx;
                    d = cxMps;
                    cxIndex = QeTableNmps[cxIndex];
                }
                else
                {
                    a = qeIcx;
                    d = 1 ^ cxMps;
                    if (QeTableSwitch[cxIndex] == 1)
                    {
                        cxMps = d;
                    }
                    cxIndex = QeTableNlps[cxIndex];
                }
            }
            else
            {
                _chigh -= qeIcx;
                if ((a & 0x8000) != 0)
                {
                    _a = a;
                    return cxMps;
                }
                // exchangeMps
                if (a < qeIcx)
                {
                    d = 1 ^ cxMps;
                    if (QeTableSwitch[cxIndex] == 1)
                    {
                        cxMps = d;
                    }
                    cxIndex = QeTableNlps[cxIndex];
                }
                else
                {
                    d = cxMps;
                    cxIndex = QeTableNmps[cxIndex];
                }
            }
            // C.3.3 renormD;
            do
            {
                if (_ct == 0)
                {
                    ByteIn();
                }

                a <<= 1;
                _chigh = ((_chigh << 1) & 0xffff) | ((_clow >> 15) & 1);
                _clow = (_clow << 1) & 0xffff;
                _ct--;
            }
            while ((a & 0x8000) == 0);
            _a = a;

            if (inRange)
            {
                contexts[pos] = (byte)((cxIndex << 1) | cxMps);
            }
            return d;
        }
    }
}
