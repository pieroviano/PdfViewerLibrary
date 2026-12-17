// Ported from pdf.js src/core/arithmetic_decoder.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Reads past the end of the data return 0, like the undefined values of a JavaScript typed array.
namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>
    /// QM Coder decoding as defined in JPEG 2000 Part I Annex C.3 (arithmetic decoding procedure). Used together with
    /// context models to decode JPEG 2000 and JBIG2 streams.
    /// </summary>
    internal sealed class ArithmeticDecoder
    {
        // Table C-2
        private static readonly int[] QeValues =
        {
            0x5601, 0x3401, 0x1801, 0x0ac1, 0x0521, 0x0221, 0x5601, 0x5401, 0x4801, 0x3801,
            0x3001, 0x2401, 0x1c01, 0x1601, 0x5601, 0x5401, 0x5101, 0x4801, 0x3801, 0x3401,
            0x3001, 0x2801, 0x2401, 0x2201, 0x1c01, 0x1801, 0x1601, 0x1401, 0x1201, 0x1101,
            0x0ac1, 0x09c1, 0x08a1, 0x0521, 0x0441, 0x02a1, 0x0221, 0x0141, 0x0111, 0x0085,
            0x0049, 0x0025, 0x0015, 0x0009, 0x0005, 0x0001, 0x5601,
        };

        private static readonly int[] Nmps =
        {
            1, 2, 3, 4, 5, 38, 7, 8, 9, 10,
            11, 12, 13, 29, 15, 16, 17, 18, 19, 20,
            21, 22, 23, 24, 25, 26, 27, 28, 29, 30,
            31, 32, 33, 34, 35, 36, 37, 38, 39, 40,
            41, 42, 43, 44, 45, 45, 46,
        };

        private static readonly int[] Nlps =
        {
            1, 6, 9, 12, 29, 33, 6, 14, 14, 14,
            17, 18, 20, 21, 14, 14, 15, 16, 17, 18,
            19, 19, 20, 21, 22, 23, 24, 25, 26, 27,
            28, 29, 30, 31, 32, 33, 34, 35, 36, 37,
            38, 39, 40, 41, 42, 43, 46,
        };

        private static readonly int[] SwitchFlag =
        {
            1, 0, 0, 0, 0, 0, 1, 0, 0, 0,
            0, 0, 0, 0, 1, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0,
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

        private int At(int index)
        {
            return index >= 0 && index < _data.Length ? _data[index] : 0;
        }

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
            // Contexts are packed into 1 byte:
            // highest 7 bits carry cx.index, lowest bit carries cx.mps
            int cxIndex = contexts[pos] >> 1, cxMps = contexts[pos] & 1;
            int qeIcx = QeValues[cxIndex];
            int d;
            int a = _a - qeIcx;

            if (_chigh < qeIcx)
            {
                // exchangeLps
                if (a < qeIcx)
                {
                    a = qeIcx;
                    d = cxMps;
                    cxIndex = Nmps[cxIndex];
                }
                else
                {
                    a = qeIcx;
                    d = 1 ^ cxMps;
                    if (SwitchFlag[cxIndex] == 1)
                    {
                        cxMps = d;
                    }
                    cxIndex = Nlps[cxIndex];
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
                    if (SwitchFlag[cxIndex] == 1)
                    {
                        cxMps = d;
                    }
                    cxIndex = Nlps[cxIndex];
                }
                else
                {
                    d = cxMps;
                    cxIndex = Nmps[cxIndex];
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
            } while ((a & 0x8000) == 0);
            _a = a;

            contexts[pos] = (byte)((cxIndex << 1) | cxMps);
            return d;
        }
    }
}
