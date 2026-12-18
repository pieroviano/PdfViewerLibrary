// Ported from pdf.js v3.11.174 src/core/jpg.js (commit ce871674), with the parsing robustness changes of
// src/core/jpg.js and src/core/jpeg_utils.js at commit 79cabe36 (explicit "no frame" error, end-of-data guard),
// Apache-2.0. Copyright Mozilla Foundation.
// The JPEG decoder was forked in pdf.js from https://github.com/notmasteryet/jpgjs (Apache-2.0).
// Reads beyond the end of the data yield 0, like reading an undefined element of a JS typed array does.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>A malformed or unsupported JPEG (pdf.js <c>JpegError</c>).</summary>
    public class JpegError : PdfException
    {
        public JpegError(string msg) : base("JPEG error: " + msg) { }
    }

    internal sealed class DnlMarkerError : PdfException
    {
        public DnlMarkerError(string message, int scanLines) : base(message) { ScanLines = scanLines; }
        public int ScanLines { get; private set; }
    }

    internal sealed class EoiMarkerError : PdfException
    {
        public EoiMarkerError(string message) : base(message) { }
    }

    /// <summary>JFIF header (APP0).</summary>
    public sealed class JfifInfo
    {
        public int VersionMajor, VersionMinor, DensityUnits, XDensity, YDensity, ThumbWidth, ThumbHeight;
        public byte[] ThumbData;
    }

    /// <summary>Adobe APP14 header.</summary>
    public sealed class AdobeInfo
    {
        public int Version, Flags0, Flags1, TransformCode;
    }

    internal sealed class JpegFileMarker
    {
        public string Invalid;
        public int Marker;
        public int Offset;
    }

    internal sealed class JpegFrameComponent
    {
        public int H, V, QuantizationId;
        public ushort[] QuantizationTable;
        public int Index = -1;
        public List<object> HuffmanTableDC, HuffmanTableAC;
        public short[] BlockData;
        public int BlocksPerLine, BlocksPerColumn;
        public int Pred;
    }

    internal sealed class JpegFrame
    {
        public bool Extended, Progressive;
        public int Precision, ScanLines, SamplesPerLine, MaxH, MaxV, McusPerLine, McusPerColumn;
        public List<JpegFrameComponent> Components = new List<JpegFrameComponent>();
        public Dictionary<int, int> ComponentIds = new Dictionary<int, int>();
    }

    /// <summary>Decoded component of a parsed image.</summary>
    public sealed class JpegComponent
    {
        public int Index;
        public short[] Output;
        public double ScaleX, ScaleY;
        public int BlocksPerLine, BlocksPerColumn;
    }

    /// <summary>
    /// Baseline and progressive JPEG decoder (pdf.js <c>JpegImage</c>). Only 8-bit Huffman JPEGs are supported.
    /// </summary>
    public sealed class JpegImage
    {
        private static readonly byte[] DctZigZag =
        {
            0,
            1, 8,
            16, 9, 2,
            3, 10, 17, 24,
            32, 25, 18, 11, 4,
            5, 12, 19, 26, 33, 40,
            48, 41, 34, 27, 20, 13, 6,
            7, 14, 21, 28, 35, 42, 49, 56,
            57, 50, 43, 36, 29, 22, 15,
            23, 30, 37, 44, 51, 58,
            59, 52, 45, 38, 31,
            39, 46, 53, 60,
            61, 54, 47,
            55, 62,
            63,
        };

        private const int DctCos1 = 4017; // cos(pi/16)
        private const int DctSin1 = 799; // sin(pi/16)
        private const int DctCos3 = 3406; // cos(3*pi/16)
        private const int DctSin3 = 2276; // sin(3*pi/16)
        private const int DctCos6 = 1567; // cos(6*pi/16)
        private const int DctSin6 = 3784; // sin(6*pi/16)
        private const int DctSqrt2 = 5793; // sqrt(2)
        private const int DctSqrt1d2 = 2896; // sqrt(2) / 2

        private readonly int[] _decodeTransform;
        private readonly int _colorTransform;
        private List<JpegComponent> _components;

        /// <param name="decodeTransform">Pairs of multiplier (-256..256) and additive terms per component, or null.</param>
        /// <param name="colorTransform">/ColorTransform of the DecodeParms, or -1 when absent.</param>
        public JpegImage(int[] decodeTransform = null, int colorTransform = -1)
        {
            _decodeTransform = decodeTransform;
            _colorTransform = colorTransform;
        }

        public int Width { get; private set; }
        public int Height { get; private set; }
        public int NumComponents { get; private set; }
        public JfifInfo Jfif { get; private set; }
        public AdobeInfo Adobe { get; private set; }
        public IList<JpegComponent> Components { get { return _components; } }

        // ------------------------------------------------------------------ JS-like helpers

        private static int U8(byte[] data, int i)
        {
            return i >= 0 && i < data.Length ? data[i] : 0;
        }

        private static int U16(byte[] data, int i)
        {
            return (U8(data, i) << 8) | U8(data, i + 1);
        }

        /// <summary>JS <c>x | 0</c>.</summary>
        internal static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            if (d > -2147483649.0 && d < 2147483648.0) return (int)d;
            if (Math.Abs(d) >= 9.0e18) return 0;
            return unchecked((int)(long)d);
        }

        /// <summary>Uint8ClampedArray element conversion (round half to even, saturate, NaN is 0).</summary>
        private static byte Clamp(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            if (v >= 255) return 255;
            return (byte)Math.Round(v, MidpointRounding.ToEven);
        }

        /// <summary>JS <c>(int32)x &gt;&gt; n</c> for an integral double-valued intermediate.</summary>
        private static int Shr(long x, int n)
        {
            return unchecked((int)x) >> n;
        }

        private static short Rd16(short[] a, int i)
        {
            return i >= 0 && i < a.Length ? a[i] : (short)0;
        }

        private static void Wr16(short[] a, int i, int v)
        {
            if (i >= 0 && i < a.Length) a[i] = unchecked((short)v);
        }

        // ------------------------------------------------------------------ markers (jpeg_utils)

        private static JpegFileMarker FindNextFileMarker(byte[] data, int currentPos, int startPos)
        {
            int maxPos = data.Length - 1;
            int newPos = startPos < currentPos ? startPos : currentPos;

            if (currentPos >= maxPos) return null; // Don't attempt to read non-existent data.
            int currentMarker = U16(data, currentPos);
            if (currentMarker >= 0xffc0 && currentMarker <= 0xfffe)
            {
                return new JpegFileMarker { Invalid = null, Marker = currentMarker, Offset = currentPos };
            }
            int newMarker = U16(data, newPos);
            while (!(newMarker >= 0xffc0 && newMarker <= 0xfffe))
            {
                if (++newPos >= maxPos) return null;
                newMarker = U16(data, newPos);
            }
            return new JpegFileMarker
            {
                Invalid = currentMarker.ToString("x"),
                Marker = newMarker,
                Offset = newPos,
            };
        }

        private static byte[] ReadDataBlock(byte[] data, ref int offset)
        {
            int length = U16(data, offset);
            offset += 2;
            int endOffset = offset + length - 2;

            JpegFileMarker fileMarker = FindNextFileMarker(data, endOffset, offset);
            if (fileMarker != null && fileMarker.Invalid != null)
            {
                PdfLog.Warn("readDataBlock - incorrect length, current marker is: " + fileMarker.Invalid);
                endOffset = fileMarker.Offset;
            }

            int begin = Math.Max(0, Math.Min(offset, data.Length));
            int end = Math.Max(begin, Math.Min(endOffset, data.Length));
            var array = new byte[end - begin];
            Buffer.BlockCopy(data, begin, array, 0, array.Length);
            offset += array.Length;
            return array;
        }

        // ------------------------------------------------------------------ Huffman

        private sealed class HuffmanNode
        {
            public readonly List<object> Children = new List<object>();
            public int Index;
        }

        private static void SetChild(List<object> list, int index, object value)
        {
            while (list.Count <= index) list.Add(null);
            list[index] = value;
        }

        private static HuffmanNode Pop(List<HuffmanNode> code)
        {
            if (code.Count == 0) throw new JpegError("invalid huffman table");
            HuffmanNode n = code[code.Count - 1];
            code.RemoveAt(code.Count - 1);
            return n;
        }

        private static List<object> BuildHuffmanTable(byte[] codeLengths, byte[] values)
        {
            int k = 0, i, j, length = 16;
            while (length > 0 && codeLengths[length - 1] == 0) length--;
            var code = new List<HuffmanNode> { new HuffmanNode() };
            HuffmanNode p = code[0], q;
            for (i = 0; i < length; i++)
            {
                for (j = 0; j < codeLengths[i]; j++)
                {
                    p = Pop(code);
                    SetChild(p.Children, p.Index, k < values.Length ? (object)(int)values[k] : null);
                    while (p.Index > 0) p = Pop(code);
                    p.Index++;
                    code.Add(p);
                    while (code.Count <= i)
                    {
                        q = new HuffmanNode();
                        code.Add(q);
                        SetChild(p.Children, p.Index, q.Children);
                        p = q;
                    }
                    k++;
                }
                if (i + 1 < length)
                {
                    // p here points to last code
                    q = new HuffmanNode();
                    code.Add(q);
                    SetChild(p.Children, p.Index, q.Children);
                    p = q;
                }
            }
            return code[0].Children;
        }

        private static int GetBlockBufferOffset(JpegFrameComponent component, int row, int col)
        {
            return 64 * ((component.BlocksPerLine + 1) * row + col);
        }

        // ------------------------------------------------------------------ scan decoding

        private sealed class ScanDecoder
        {
            private readonly byte[] _data;
            private readonly JpegFrame _frame;
            private readonly bool _parseDnlMarker;
            private readonly int _spectralStart, _spectralEnd, _successive;
            private int _offset;
            private int _bitsData, _bitsCount;
            private int _blockRow;
            private int _eobrun;
            private int _successiveACState, _successiveACNextValue;

            public ScanDecoder(byte[] data, int offset, JpegFrame frame, int spectralStart, int spectralEnd,
                int successive, bool parseDnlMarker)
            {
                _data = data;
                _offset = offset;
                _frame = frame;
                _spectralStart = spectralStart;
                _spectralEnd = spectralEnd;
                _successive = successive;
                _parseDnlMarker = parseDnlMarker;
            }

            private int ReadBit()
            {
                if (_bitsCount > 0)
                {
                    _bitsCount--;
                    return (_bitsData >> _bitsCount) & 1;
                }
                _bitsData = U8(_data, _offset++);
                if (_bitsData == 0xff)
                {
                    int nextByte = U8(_data, _offset++);
                    if (nextByte != 0)
                    {
                        if (nextByte == /* DNL = */ 0xdc && _parseDnlMarker)
                        {
                            _offset += 2; // Skip marker length.

                            int scanLines = U16(_data, _offset);
                            _offset += 2;
                            if (scanLines > 0 && scanLines != _frame.ScanLines)
                            {
                                throw new DnlMarkerError("Found DNL marker (0xFFDC) while parsing scan data", scanLines);
                            }
                        }
                        else if (nextByte == /* EOI = */ 0xd9)
                        {
                            if (_parseDnlMarker)
                            {
                                // NOTE: only 8-bit JPEG images are supported in this decoder.
                                int maybeScanLines = _blockRow * (_frame.Precision == 8 ? 8 : 0);
                                // Heuristic to attempt to handle corrupt JPEG images with too large `scanLines`
                                // parameter, by falling back to the currently parsed number of scanLines when it's
                                // at least (approximately) one "half" order of magnitude smaller than expected.
                                if (maybeScanLines > 0 &&
                                    Math.Floor((double)_frame.ScanLines / maybeScanLines + 0.5) >= 5)
                                {
                                    throw new DnlMarkerError(
                                        "Found EOI marker (0xFFD9) while parsing scan data, " +
                                        "possibly caused by incorrect `scanLines` parameter", maybeScanLines);
                                }
                            }
                            throw new EoiMarkerError("Found EOI marker (0xFFD9) while parsing scan data");
                        }
                        throw new JpegError("unexpected marker " + ((_bitsData << 8) | nextByte).ToString("x"));
                    }
                    // unstuff 0
                }
                _bitsCount = 7;
                return _bitsData >> 7;
            }

            private int DecodeHuffman(List<object> tree)
            {
                if (tree == null) throw new JpegError("missing huffman table");
                List<object> node = tree;
                while (true)
                {
                    int bit = ReadBit();
                    object next = bit < node.Count ? node[bit] : null;
                    if (next is int) return (int)next;
                    var list = next as List<object>;
                    if (list != null)
                    {
                        node = list;
                        continue;
                    }
                    throw new JpegError("invalid huffman sequence");
                }
            }

            private int Receive(int length)
            {
                int n = 0;
                while (length > 0)
                {
                    n = (n << 1) | ReadBit();
                    length--;
                }
                return n;
            }

            private int ReceiveAndExtend(int length)
            {
                if (length == 1) return ReadBit() == 1 ? 1 : -1;
                int n = Receive(length);
                if (n >= 1 << (length - 1)) return n;
                return n + (-1 << length) + 1;
            }

            private static int ZigZag(int k)
            {
                return k >= 0 && k < 64 ? DctZigZag[k] : -1;
            }

            private void DecodeBaseline(JpegFrameComponent component, int blockOffset)
            {
                int t = DecodeHuffman(component.HuffmanTableDC);
                int diff = t == 0 ? 0 : ReceiveAndExtend(t);
                component.Pred = unchecked(component.Pred + diff);
                Wr16(component.BlockData, blockOffset, component.Pred);
                int k = 1;
                while (k < 64)
                {
                    int rs = DecodeHuffman(component.HuffmanTableAC);
                    int s = rs & 15, r = rs >> 4;
                    if (s == 0)
                    {
                        if (r < 15) break;
                        k += 16;
                        continue;
                    }
                    k += r;
                    int z = ZigZag(k);
                    int v = ReceiveAndExtend(s);
                    if (z >= 0) Wr16(component.BlockData, blockOffset + z, v);
                    k++;
                }
            }

            private void DecodeDCFirst(JpegFrameComponent component, int blockOffset)
            {
                int t = DecodeHuffman(component.HuffmanTableDC);
                int diff = t == 0 ? 0 : ReceiveAndExtend(t) << _successive;
                component.Pred = unchecked(component.Pred + diff);
                Wr16(component.BlockData, blockOffset, component.Pred);
            }

            private void DecodeDCSuccessive(JpegFrameComponent component, int blockOffset)
            {
                int cur = Rd16(component.BlockData, blockOffset);
                Wr16(component.BlockData, blockOffset, cur | (ReadBit() << _successive));
            }

            private void DecodeACFirst(JpegFrameComponent component, int blockOffset)
            {
                if (_eobrun > 0)
                {
                    _eobrun--;
                    return;
                }
                int k = _spectralStart;
                int e = _spectralEnd;
                while (k <= e)
                {
                    int rs = DecodeHuffman(component.HuffmanTableAC);
                    int s = rs & 15, r = rs >> 4;
                    if (s == 0)
                    {
                        if (r < 15)
                        {
                            _eobrun = Receive(r) + (1 << r) - 1;
                            break;
                        }
                        k += 16;
                        continue;
                    }
                    k += r;
                    int z = ZigZag(k);
                    int v = unchecked(ReceiveAndExtend(s) * (1 << _successive));
                    if (z >= 0) Wr16(component.BlockData, blockOffset + z, v);
                    k++;
                }
            }

            private void DecodeACSuccessive(JpegFrameComponent component, int blockOffset)
            {
                int k = _spectralStart;
                int e = _spectralEnd;
                int r = 0, s, rs;
                short[] bd = component.BlockData;
                while (k <= e)
                {
                    int z = ZigZag(k);
                    int offsetZ = z >= 0 ? blockOffset + z : -1;
                    int cur = Rd16(bd, offsetZ);
                    int sign = cur < 0 ? -1 : 1;
                    switch (_successiveACState)
                    {
                        case 0: // initial state
                            rs = DecodeHuffman(component.HuffmanTableAC);
                            s = rs & 15;
                            r = rs >> 4;
                            if (s == 0)
                            {
                                if (r < 15)
                                {
                                    _eobrun = Receive(r) + (1 << r);
                                    _successiveACState = 4;
                                }
                                else
                                {
                                    r = 16;
                                    _successiveACState = 1;
                                }
                            }
                            else
                            {
                                if (s != 1) throw new JpegError("invalid ACn encoding");
                                _successiveACNextValue = ReceiveAndExtend(s);
                                _successiveACState = r != 0 ? 2 : 3;
                            }
                            continue;
                        case 1: // skipping r zero items
                        case 2:
                            if (cur != 0)
                            {
                                Wr16(bd, offsetZ, cur + sign * (ReadBit() << _successive));
                            }
                            else
                            {
                                r--;
                                if (r == 0) _successiveACState = _successiveACState == 2 ? 3 : 0;
                            }
                            break;
                        case 3: // set value for a zero item
                            if (cur != 0)
                            {
                                Wr16(bd, offsetZ, cur + sign * (ReadBit() << _successive));
                            }
                            else
                            {
                                Wr16(bd, offsetZ, _successiveACNextValue << _successive);
                                _successiveACState = 0;
                            }
                            break;
                        case 4: // eob
                            if (cur != 0)
                            {
                                Wr16(bd, offsetZ, cur + sign * (ReadBit() << _successive));
                            }
                            break;
                    }
                    k++;
                }
                if (_successiveACState == 4)
                {
                    _eobrun--;
                    if (_eobrun == 0) _successiveACState = 0;
                }
            }

            private delegate void DecodeFn(JpegFrameComponent component, int blockOffset);

            private void DecodeMcu(JpegFrameComponent component, DecodeFn decode, int mcu, int row, int col)
            {
                int mcusPerLine = _frame.McusPerLine;
                int mcuRow = mcu / mcusPerLine;
                int mcuCol = mcu % mcusPerLine;
                _blockRow = mcuRow * component.V + row;
                int blockCol = mcuCol * component.H + col;
                decode(component, GetBlockBufferOffset(component, _blockRow, blockCol));
            }

            private void DecodeBlock(JpegFrameComponent component, DecodeFn decode, int mcu)
            {
                _blockRow = mcu / component.BlocksPerLine;
                int blockCol = mcu % component.BlocksPerLine;
                decode(component, GetBlockBufferOffset(component, _blockRow, blockCol));
            }

            /// <summary>Decodes one scan; returns the number of bytes processed.</summary>
            public int Run(List<JpegFrameComponent> components, int resetInterval, int successivePrev)
            {
                int mcusPerLine = _frame.McusPerLine;
                bool progressive = _frame.Progressive;
                int startOffset = _offset;
                int componentsLength = components.Count;
                DecodeFn decodeFn;
                if (progressive)
                {
                    if (_spectralStart == 0) decodeFn = successivePrev == 0 ? (DecodeFn)DecodeDCFirst : DecodeDCSuccessive;
                    else decodeFn = successivePrev == 0 ? (DecodeFn)DecodeACFirst : DecodeACSuccessive;
                }
                else
                {
                    decodeFn = DecodeBaseline;
                }

                int mcu = 0;
                JpegFileMarker fileMarker;
                long mcuExpectedL = componentsLength == 1
                    ? (long)components[0].BlocksPerLine * components[0].BlocksPerColumn
                    : (long)mcusPerLine * _frame.McusPerColumn;
                int mcuExpected = (int)Math.Min(mcuExpectedL, int.MaxValue - 1);

                while (mcu <= mcuExpected)
                {
                    // reset interval stuff
                    int mcuToRead = resetInterval != 0 ? Math.Min(mcuExpected - mcu, resetInterval) : mcuExpected;

                    // The `mcuToRead === 0` case should only occur when all of the expected MCU data has been
                    // already parsed, but some corrupt JPEG images contain more data than intended and we thus want
                    // to skip over any extra RSTx markers below (fixes issue11794.pdf).
                    if (mcuToRead > 0)
                    {
                        for (int i = 0; i < componentsLength; i++) components[i].Pred = 0;
                        _eobrun = 0;

                        if (componentsLength == 1)
                        {
                            JpegFrameComponent component = components[0];
                            for (int n = 0; n < mcuToRead; n++)
                            {
                                DecodeBlock(component, decodeFn, mcu);
                                mcu++;
                            }
                        }
                        else
                        {
                            for (int n = 0; n < mcuToRead; n++)
                            {
                                for (int i = 0; i < componentsLength; i++)
                                {
                                    JpegFrameComponent component = components[i];
                                    int h = component.H, v = component.V;
                                    for (int j = 0; j < v; j++)
                                    {
                                        for (int k = 0; k < h; k++) DecodeMcu(component, decodeFn, mcu, j, k);
                                    }
                                }
                                mcu++;
                            }
                        }
                    }

                    // find marker
                    _bitsCount = 0;
                    fileMarker = FindNextFileMarker(_data, _offset, _offset);
                    if (fileMarker == null) break; // Reached the end of the image data without finding any marker.
                    if (fileMarker.Invalid != null)
                    {
                        // Some bad images seem to pad Scan blocks with e.g. zero bytes, skip past those to attempt
                        // to find a valid marker (fixes issue4090.pdf).
                        string partialMsg = mcuToRead > 0 ? "unexpected" : "excessive";
                        PdfLog.Warn("decodeScan - " + partialMsg + " MCU data, current marker is: " + fileMarker.Invalid);
                        _offset = fileMarker.Offset;
                    }
                    if (fileMarker.Marker >= 0xffd0 && fileMarker.Marker <= 0xffd7)
                    {
                        // RSTx
                        _offset += 2;
                    }
                    else
                    {
                        break;
                    }
                }

                return _offset - startOffset;
            }
        }

        // ------------------------------------------------------------------ inverse DCT

        // A port of poppler's IDCT method which in turn is taken from:
        //   Christoph Loeffler, Adriaan Ligtenberg, George S. Moschytz,
        //   'Practical Fast 1-D DCT Algorithms with 11 Multiplications',
        //   IEEE Intl. Conf. on Acoustics, Speech & Signal Processing, 1989, 988-991.
        private static void QuantizeAndInverse(JpegFrameComponent component, int blockBufferOffset, short[] p)
        {
            ushort[] qt = component.QuantizationTable;
            short[] blockData = component.BlockData;
            long v0, v1, v2, v3, v4, v5, v6, v7;
            long p0, p1, p2, p3, p4, p5, p6, p7;
            long t;

            if (qt == null) throw new JpegError("missing required Quantization Table.");

            // inverse DCT on rows
            for (int row = 0; row < 64; row += 8)
            {
                // gather block data
                p0 = blockData[blockBufferOffset + row];
                p1 = blockData[blockBufferOffset + row + 1];
                p2 = blockData[blockBufferOffset + row + 2];
                p3 = blockData[blockBufferOffset + row + 3];
                p4 = blockData[blockBufferOffset + row + 4];
                p5 = blockData[blockBufferOffset + row + 5];
                p6 = blockData[blockBufferOffset + row + 6];
                p7 = blockData[blockBufferOffset + row + 7];

                // dequant p0
                p0 *= qt[row];

                // check for all-zero AC coefficients
                if ((p1 | p2 | p3 | p4 | p5 | p6 | p7) == 0)
                {
                    t = Shr(DctSqrt2 * p0 + 512, 10);
                    short ts = unchecked((short)t);
                    p[row] = ts;
                    p[row + 1] = ts;
                    p[row + 2] = ts;
                    p[row + 3] = ts;
                    p[row + 4] = ts;
                    p[row + 5] = ts;
                    p[row + 6] = ts;
                    p[row + 7] = ts;
                    continue;
                }
                // dequant p1 ... p7
                p1 *= qt[row + 1];
                p2 *= qt[row + 2];
                p3 *= qt[row + 3];
                p4 *= qt[row + 4];
                p5 *= qt[row + 5];
                p6 *= qt[row + 6];
                p7 *= qt[row + 7];

                // stage 4
                v0 = Shr(DctSqrt2 * p0 + 128, 8);
                v1 = Shr(DctSqrt2 * p4 + 128, 8);
                v2 = p2;
                v3 = p6;
                v4 = Shr(DctSqrt1d2 * (p1 - p7) + 128, 8);
                v7 = Shr(DctSqrt1d2 * (p1 + p7) + 128, 8);
                v5 = unchecked((int)p3) << 4;
                v6 = unchecked((int)p5) << 4;

                // stage 3
                v0 = Shr(v0 + v1 + 1, 1);
                v1 = v0 - v1;
                t = Shr(v2 * DctSin6 + v3 * DctCos6 + 128, 8);
                v2 = Shr(v2 * DctCos6 - v3 * DctSin6 + 128, 8);
                v3 = t;
                v4 = Shr(v4 + v6 + 1, 1);
                v6 = v4 - v6;
                v7 = Shr(v7 + v5 + 1, 1);
                v5 = v7 - v5;

                // stage 2
                v0 = Shr(v0 + v3 + 1, 1);
                v3 = v0 - v3;
                v1 = Shr(v1 + v2 + 1, 1);
                v2 = v1 - v2;
                t = Shr(v4 * DctSin3 + v7 * DctCos3 + 2048, 12);
                v4 = Shr(v4 * DctCos3 - v7 * DctSin3 + 2048, 12);
                v7 = t;
                t = Shr(v5 * DctSin1 + v6 * DctCos1 + 2048, 12);
                v5 = Shr(v5 * DctCos1 - v6 * DctSin1 + 2048, 12);
                v6 = t;

                // stage 1
                p[row] = unchecked((short)(v0 + v7));
                p[row + 7] = unchecked((short)(v0 - v7));
                p[row + 1] = unchecked((short)(v1 + v6));
                p[row + 6] = unchecked((short)(v1 - v6));
                p[row + 2] = unchecked((short)(v2 + v5));
                p[row + 5] = unchecked((short)(v2 - v5));
                p[row + 3] = unchecked((short)(v3 + v4));
                p[row + 4] = unchecked((short)(v3 - v4));
            }

            // inverse DCT on columns
            for (int col = 0; col < 8; ++col)
            {
                p0 = p[col];
                p1 = p[col + 8];
                p2 = p[col + 16];
                p3 = p[col + 24];
                p4 = p[col + 32];
                p5 = p[col + 40];
                p6 = p[col + 48];
                p7 = p[col + 56];

                // check for all-zero AC coefficients
                if ((p1 | p2 | p3 | p4 | p5 | p6 | p7) == 0)
                {
                    t = Shr(DctSqrt2 * p0 + 8192, 14);
                    // Convert to 8-bit.
                    if (t < -2040) t = 0;
                    else if (t >= 2024) t = 255;
                    else t = (t + 2056) >> 4;
                    short ts = (short)t;
                    blockData[blockBufferOffset + col] = ts;
                    blockData[blockBufferOffset + col + 8] = ts;
                    blockData[blockBufferOffset + col + 16] = ts;
                    blockData[blockBufferOffset + col + 24] = ts;
                    blockData[blockBufferOffset + col + 32] = ts;
                    blockData[blockBufferOffset + col + 40] = ts;
                    blockData[blockBufferOffset + col + 48] = ts;
                    blockData[blockBufferOffset + col + 56] = ts;
                    continue;
                }

                // stage 4
                v0 = Shr(DctSqrt2 * p0 + 2048, 12);
                v1 = Shr(DctSqrt2 * p4 + 2048, 12);
                v2 = p2;
                v3 = p6;
                v4 = Shr(DctSqrt1d2 * (p1 - p7) + 2048, 12);
                v7 = Shr(DctSqrt1d2 * (p1 + p7) + 2048, 12);
                v5 = p3;
                v6 = p5;

                // stage 3
                // Shift v0 by 128.5 << 5 here, so we don't need to shift p0...p7 when converting to UInt8 range later.
                v0 = Shr(v0 + v1 + 1, 1) + 4112;
                v1 = v0 - v1;
                t = Shr(v2 * DctSin6 + v3 * DctCos6 + 2048, 12);
                v2 = Shr(v2 * DctCos6 - v3 * DctSin6 + 2048, 12);
                v3 = t;
                v4 = Shr(v4 + v6 + 1, 1);
                v6 = v4 - v6;
                v7 = Shr(v7 + v5 + 1, 1);
                v5 = v7 - v5;

                // stage 2
                v0 = Shr(v0 + v3 + 1, 1);
                v3 = v0 - v3;
                v1 = Shr(v1 + v2 + 1, 1);
                v2 = v1 - v2;
                t = Shr(v4 * DctSin3 + v7 * DctCos3 + 2048, 12);
                v4 = Shr(v4 * DctCos3 - v7 * DctSin3 + 2048, 12);
                v7 = t;
                t = Shr(v5 * DctSin1 + v6 * DctCos1 + 2048, 12);
                v5 = Shr(v5 * DctCos1 - v6 * DctSin1 + 2048, 12);
                v6 = t;

                // stage 1
                p0 = v0 + v7;
                p7 = v0 - v7;
                p1 = v1 + v6;
                p6 = v1 - v6;
                p2 = v2 + v5;
                p5 = v2 - v5;
                p3 = v3 + v4;
                p4 = v3 - v4;

                // Convert to 8-bit integers and store block data.
                blockData[blockBufferOffset + col] = To8(p0);
                blockData[blockBufferOffset + col + 8] = To8(p1);
                blockData[blockBufferOffset + col + 16] = To8(p2);
                blockData[blockBufferOffset + col + 24] = To8(p3);
                blockData[blockBufferOffset + col + 32] = To8(p4);
                blockData[blockBufferOffset + col + 40] = To8(p5);
                blockData[blockBufferOffset + col + 48] = To8(p6);
                blockData[blockBufferOffset + col + 56] = To8(p7);
            }
        }

        private static short To8(long v)
        {
            if (v < 16) return 0;
            if (v >= 4080) return 255;
            return (short)(v >> 4);
        }

        private static short[] BuildComponentData(JpegFrameComponent component)
        {
            int blocksPerLine = component.BlocksPerLine;
            int blocksPerColumn = component.BlocksPerColumn;
            var computationBuffer = new short[64];

            for (int blockRow = 0; blockRow < blocksPerColumn; blockRow++)
            {
                for (int blockCol = 0; blockCol < blocksPerLine; blockCol++)
                {
                    int offset = GetBlockBufferOffset(component, blockRow, blockCol);
                    QuantizeAndInverse(component, offset, computationBuffer);
                }
            }
            return component.BlockData;
        }

        private static void PrepareComponents(JpegFrame frame)
        {
            // One byte per sample is the decoded size; the block buffers hold 16-bit values.
            if ((long)frame.SamplesPerLine * frame.ScanLines * Math.Max(1, frame.Components.Count) > PdfViewerLibrary.Engine.Core.PdfLimits.MaxDecodedStreamSize)
            {
                throw new JpegError("image dimensions are too large");
            }
            int maxH = frame.MaxH, maxV = frame.MaxV;
            int mcusPerLine = maxH > 0 ? (int)Math.Ceiling(frame.SamplesPerLine / 8.0 / maxH) : 0;
            int mcusPerColumn = maxV > 0 ? (int)Math.Ceiling(frame.ScanLines / 8.0 / maxV) : 0;
            foreach (JpegFrameComponent component in frame.Components)
            {
                int blocksPerLine = maxH > 0
                    ? (int)Math.Ceiling(Math.Ceiling(frame.SamplesPerLine / 8.0) * component.H / maxH) : 0;
                int blocksPerColumn = maxV > 0
                    ? (int)Math.Ceiling(Math.Ceiling(frame.ScanLines / 8.0) * component.V / maxV) : 0;
                long blocksPerLineForMcu = (long)mcusPerLine * component.H;
                long blocksPerColumnForMcu = (long)mcusPerColumn * component.V;

                long blocksBufferSize = 64L * blocksPerColumnForMcu * (blocksPerLineForMcu + 1);
                if (blocksBufferSize > 0x7fffffc7) throw new JpegError("image dimensions are too large");
                component.BlockData = new short[blocksBufferSize];
                component.BlocksPerLine = blocksPerLine;
                component.BlocksPerColumn = blocksPerColumn;
            }
            frame.McusPerLine = mcusPerLine;
            frame.McusPerColumn = mcusPerColumn;
        }

        // ------------------------------------------------------------------ parse

        /// <summary>Parses (and fully decodes) the JPEG in <paramref name="data"/>.</summary>
        public void Parse(byte[] data)
        {
            Parse(data, 0);
        }

        private void Parse(byte[] data, int dnlScanLines)
        {
            if (data == null) throw new ArgumentNullException("data");
            int maxOffset = data.Length - 1;
            int offset = 0;
            JfifInfo jfif = null;
            AdobeInfo adobe = null;
            JpegFrame frame = null;
            int resetInterval = 0;
            int numSOSMarkers = 0;
            var quantizationTables = new ushort[16][];
            var huffmanTablesAC = new List<object>[16];
            var huffmanTablesDC = new List<object>[16];

            int fileMarker = U16(data, offset);
            offset += 2;
            if (fileMarker != /* SOI (Start of Image) = */ 0xffd8) throw new JpegError("SOI not found");
            fileMarker = U16(data, offset);
            offset += 2;

            while (fileMarker != /* EOI (End of Image) = */ 0xffd9)
            {
                int i, j;
                bool breakLoop = false;
                switch (fileMarker)
                {
                    case 0xffe0: // APP0 (Application Specific)
                    case 0xffe1: // APP1
                    case 0xffe2: // APP2
                    case 0xffe3: // APP3
                    case 0xffe4: // APP4
                    case 0xffe5: // APP5
                    case 0xffe6: // APP6
                    case 0xffe7: // APP7
                    case 0xffe8: // APP8
                    case 0xffe9: // APP9
                    case 0xffea: // APP10
                    case 0xffeb: // APP11
                    case 0xffec: // APP12
                    case 0xffed: // APP13
                    case 0xffee: // APP14
                    case 0xffef: // APP15
                    case 0xfffe: // COM (Comment)
                    {
                        byte[] appData = ReadDataBlock(data, ref offset);

                        if (fileMarker == 0xffe0)
                        {
                            // 'JFIF\x00'
                            if (appData.Length > 4 && appData[0] == 0x4a && appData[1] == 0x46 && appData[2] == 0x49 &&
                                appData[3] == 0x46 && appData[4] == 0)
                            {
                                int tw = U8(appData, 12), th = U8(appData, 13);
                                int thumbStart = Math.Min(14, appData.Length);
                                int thumbEnd = Math.Max(thumbStart, Math.Min(14 + 3 * tw * th, appData.Length));
                                var thumb = new byte[thumbEnd - thumbStart];
                                Buffer.BlockCopy(appData, thumbStart, thumb, 0, thumb.Length);
                                jfif = new JfifInfo
                                {
                                    VersionMajor = U8(appData, 5),
                                    VersionMinor = U8(appData, 6),
                                    DensityUnits = U8(appData, 7),
                                    XDensity = (U8(appData, 8) << 8) | U8(appData, 9),
                                    YDensity = (U8(appData, 10) << 8) | U8(appData, 11),
                                    ThumbWidth = tw,
                                    ThumbHeight = th,
                                    ThumbData = thumb,
                                };
                            }
                        }
                        // TODO APP1 - Exif
                        if (fileMarker == 0xffee)
                        {
                            // 'Adobe'
                            if (appData.Length > 4 && appData[0] == 0x41 && appData[1] == 0x64 && appData[2] == 0x6f &&
                                appData[3] == 0x62 && appData[4] == 0x65)
                            {
                                adobe = new AdobeInfo
                                {
                                    Version = (U8(appData, 5) << 8) | U8(appData, 6),
                                    Flags0 = (U8(appData, 7) << 8) | U8(appData, 8),
                                    Flags1 = (U8(appData, 9) << 8) | U8(appData, 10),
                                    TransformCode = U8(appData, 11),
                                };
                            }
                        }
                        break;
                    }

                    case 0xffdb: // DQT (Define Quantization Tables)
                    {
                        int quantizationTablesLength = U16(data, offset);
                        offset += 2;
                        int quantizationTablesEnd = quantizationTablesLength + offset - 2;
                        while (offset < quantizationTablesEnd)
                        {
                            int quantizationTableSpec = U8(data, offset++);
                            var tableData = new ushort[64];
                            if (quantizationTableSpec >> 4 == 0)
                            {
                                // 8 bit values
                                for (j = 0; j < 64; j++) tableData[DctZigZag[j]] = (ushort)U8(data, offset++);
                            }
                            else if (quantizationTableSpec >> 4 == 1)
                            {
                                // 16 bit values
                                for (j = 0; j < 64; j++)
                                {
                                    tableData[DctZigZag[j]] = (ushort)U16(data, offset);
                                    offset += 2;
                                }
                            }
                            else
                            {
                                throw new JpegError("DQT - invalid table spec");
                            }
                            quantizationTables[quantizationTableSpec & 15] = tableData;
                        }
                        break;
                    }

                    case 0xffc0: // SOF0 (Start of Frame, Baseline DCT)
                    case 0xffc1: // SOF1 (Start of Frame, Extended DCT)
                    case 0xffc2: // SOF2 (Start of Frame, Progressive DCT)
                    {
                        if (frame != null) throw new JpegError("Only single frame JPEGs supported");
                        offset += 2; // Skip marker length.

                        frame = new JpegFrame();
                        frame.Extended = fileMarker == 0xffc1;
                        frame.Progressive = fileMarker == 0xffc2;
                        frame.Precision = U8(data, offset++);
                        int sofScanLines = U16(data, offset);
                        offset += 2;
                        frame.ScanLines = dnlScanLines != 0 ? dnlScanLines : sofScanLines;
                        frame.SamplesPerLine = U16(data, offset);
                        offset += 2;
                        int componentsCount = U8(data, offset++);
                        int maxH = 0, maxV = 0;
                        for (i = 0; i < componentsCount; i++)
                        {
                            int componentId = U8(data, offset);
                            int h = U8(data, offset + 1) >> 4;
                            int v = U8(data, offset + 1) & 15;
                            if (maxH < h) maxH = h;
                            if (maxV < v) maxV = v;
                            int qId = U8(data, offset + 2);
                            frame.Components.Add(new JpegFrameComponent { H = h, V = v, QuantizationId = qId });
                            frame.ComponentIds[componentId] = frame.Components.Count - 1;
                            offset += 3;
                        }
                        frame.MaxH = maxH;
                        frame.MaxV = maxV;
                        PrepareComponents(frame);
                        break;
                    }

                    case 0xffc4: // DHT (Define Huffman Tables)
                    {
                        int huffmanLength = U16(data, offset);
                        offset += 2;
                        for (i = 2; i < huffmanLength;)
                        {
                            int huffmanTableSpec = U8(data, offset++);
                            var codeLengths = new byte[16];
                            int codeLengthSum = 0;
                            for (j = 0; j < 16; j++, offset++)
                            {
                                codeLengths[j] = (byte)U8(data, offset);
                                codeLengthSum += codeLengths[j];
                            }
                            var huffmanValues = new byte[codeLengthSum];
                            for (j = 0; j < codeLengthSum; j++, offset++) huffmanValues[j] = (byte)U8(data, offset);
                            i += 17 + codeLengthSum;

                            (huffmanTableSpec >> 4 == 0 ? huffmanTablesDC : huffmanTablesAC)[huffmanTableSpec & 15] =
                                BuildHuffmanTable(codeLengths, huffmanValues);
                        }
                        break;
                    }

                    case 0xffdd: // DRI (Define Restart Interval)
                        offset += 2; // Skip marker length.
                        resetInterval = U16(data, offset);
                        offset += 2;
                        break;

                    case 0xffda: // SOS (Start of Scan)
                    {
                        // A DNL marker (0xFFDC), if it exists, is only allowed at the end of the first scan segment
                        // and may only occur once in an image. Furthermore, to prevent an infinite loop, do *not*
                        // attempt to parse DNL markers during re-parsing of the JPEG scan data.
                        bool parseDNLMarker = ++numSOSMarkers == 1 && dnlScanLines == 0;

                        offset += 2; // Skip marker length.

                        if (frame == null) throw new JpegError("SOS marker found before the frame header");
                        int selectorsCount = U8(data, offset++);
                        var components = new List<JpegFrameComponent>();
                        for (i = 0; i < selectorsCount; i++)
                        {
                            int index = U8(data, offset++);
                            int componentIndex;
                            if (!frame.ComponentIds.TryGetValue(index, out componentIndex))
                            {
                                throw new JpegError("SOS refers to an unknown component");
                            }
                            JpegFrameComponent component = frame.Components[componentIndex];
                            component.Index = index;
                            int tableSpec = U8(data, offset++);
                            component.HuffmanTableDC = huffmanTablesDC[tableSpec >> 4];
                            component.HuffmanTableAC = huffmanTablesAC[tableSpec & 15];
                            components.Add(component);
                        }
                        int spectralStart = U8(data, offset++),
                            spectralEnd = U8(data, offset++),
                            successiveApproximation = U8(data, offset++);
                        try
                        {
                            var decoder = new ScanDecoder(data, offset, frame, spectralStart, spectralEnd,
                                successiveApproximation & 15, parseDNLMarker);
                            offset += decoder.Run(components, resetInterval, successiveApproximation >> 4);
                        }
                        catch (DnlMarkerError ex)
                        {
                            PdfLog.Warn(ex.Message + " -- attempting to re-parse the JPEG image.");
                            Parse(data, ex.ScanLines);
                            return;
                        }
                        catch (EoiMarkerError ex)
                        {
                            PdfLog.Warn(ex.Message + " -- ignoring the rest of the image data.");
                            breakLoop = true;
                        }
                        break;
                    }

                    case 0xffdc: // DNL (Define Number of Lines)
                        // Ignore the marker, since it's being handled in `decodeScan`.
                        offset += 4;
                        break;

                    case 0xffff: // Fill bytes
                        if (U8(data, offset) != 0xff)
                        {
                            // Avoid skipping a valid marker.
                            offset--;
                        }
                        break;

                    default:
                    {
                        // Could be incorrect encoding -- the last 0xFF byte of the previous block could have been
                        // eaten by the encoder, hence we fallback to `startPos = offset - 3` when looking for the
                        // next valid marker.
                        JpegFileMarker nextFileMarker = FindNextFileMarker(data, offset - 2, offset - 3);
                        if (nextFileMarker != null && nextFileMarker.Invalid != null)
                        {
                            PdfLog.Warn("JpegImage.parse - unexpected data, current marker is: " +
                                        nextFileMarker.Invalid);
                            offset = nextFileMarker.Offset;
                            break;
                        }
                        if (nextFileMarker == null || offset >= maxOffset)
                        {
                            PdfLog.Warn("JpegImage.parse - reached the end of the image data " +
                                        "without finding an EOI marker (0xFFD9).");
                            breakLoop = true;
                            break;
                        }
                        throw new JpegError("JpegImage.parse - unknown marker: " + fileMarker.ToString("x"));
                    }
                }
                if (breakLoop) break;

                if (offset < maxOffset)
                {
                    fileMarker = U16(data, offset);
                    offset += 2;
                }
                else
                {
                    fileMarker = 0;
                }
            }

            if (frame == null) throw new JpegError("JpegImage.parse - no frame data found.");
            Width = frame.SamplesPerLine;
            Height = frame.ScanLines;
            Jfif = jfif;
            Adobe = adobe;
            _components = new List<JpegComponent>();
            foreach (JpegFrameComponent component in frame.Components)
            {
                // Prevent errors when DQT markers are placed after SOF{n} markers, by assigning the
                // `quantizationTable` entry after the entire image has been parsed (fixes issue7406.pdf).
                ushort[] quantizationTable = component.QuantizationId < 16
                    ? quantizationTables[component.QuantizationId] : null;
                if (quantizationTable != null) component.QuantizationTable = quantizationTable;

                _components.Add(new JpegComponent
                {
                    Index = component.Index,
                    Output = BuildComponentData(component),
                    ScaleX = (double)component.H / frame.MaxH,
                    ScaleY = (double)component.V / frame.MaxV,
                    BlocksPerLine = component.BlocksPerLine,
                    BlocksPerColumn = component.BlocksPerColumn,
                });
            }
            NumComponents = _components.Count;
        }

        // ------------------------------------------------------------------ output

        private byte[] GetLinearizedBlockData(int width, int height, bool isSourcePDF)
        {
            if (width < 0 || height < 0) throw new JpegError("invalid output size");
            double scaleX = (double)Width / width, scaleY = (double)Height / height;

            int numComponents = _components.Count;
            long dataLengthL = (long)width * height * numComponents;
            if (dataLengthL > 0x7fffffc7) throw new JpegError("invalid output size");
            int dataLength = (int)dataLengthL;
            var data = new byte[dataLength];
            var xScaleBlockOffset = new int[width];
            const int mask3LSB = unchecked((int)0xfffffff8); // used to clear the 3 LSBs
            bool haveLast = false;
            double lastComponentScaleX = 0;

            for (int i = 0; i < numComponents; i++)
            {
                JpegComponent component = _components[i];
                double componentScaleX = component.ScaleX * scaleX;
                double componentScaleY = component.ScaleY * scaleY;
                int offset = i;
                short[] output = component.Output;
                int blocksPerScanline = (component.BlocksPerLine + 1) << 3;
                // Precalculate the `xScaleBlockOffset`. Since it doesn't depend on the component data, that's only
                // necessary when `componentScaleX` changes.
                if (!haveLast || !componentScaleX.Equals(lastComponentScaleX))
                {
                    for (int x = 0; x < width; x++)
                    {
                        int j = ToInt32(x * componentScaleX);
                        xScaleBlockOffset[x] = ((j & mask3LSB) << 3) | (j & 7);
                    }
                    lastComponentScaleX = componentScaleX;
                    haveLast = true;
                }
                // linearize the blocks of the component
                for (int y = 0; y < height; y++)
                {
                    int j = ToInt32(y * componentScaleY);
                    int index = (blocksPerScanline * (j & mask3LSB)) | ((j & 7) << 3);
                    for (int x = 0; x < width; x++)
                    {
                        data[offset] = Clamp(Rd16(output, index + xScaleBlockOffset[x]));
                        offset += numComponents;
                    }
                }
            }

            // decodeTransform contains pairs of multiplier (-256..256) and additive
            int[] transform = _decodeTransform;

            // In PDF files, JPEG images with CMYK colour spaces are usually inverted (this can be observed by
            // extracting the raw image data). Since the conversion algorithms (see below) were written primarily for
            // the PDF use-cases, attempting to use `JpegImage` to parse standalone JPEG (CMYK) images may thus result
            // in inverted images (see issue 9513).
            //
            // Unfortunately it's not (always) possible to tell, from the image data alone, if it needs to be
            // inverted. Thus in an attempt to provide better out-of-box behaviour when `JpegImage` is used
            // standalone, default to inverting JPEG (CMYK) images if and only if the image data does *not* come from
            // a PDF file and no `decodeTransform` was passed by the user.
            if (!isSourcePDF && numComponents == 4 && transform == null)
            {
                transform = new[] { -256, 255, -256, 255, -256, 255, -256, 255 };
            }

            if (transform != null)
            {
                for (int i = 0; i < dataLength;)
                {
                    for (int j = 0, k = 0; j < numComponents; j++, i++, k += 2)
                    {
                        // A missing transform entry is `undefined` in JS: the result is NaN, i.e. 0 once clamped.
                        if (k + 1 >= transform.Length)
                        {
                            data[i] = 0;
                        }
                        else
                        {
                            long prod = (long)data[i] * transform[k];
                            data[i] = Clamp((double)((unchecked((int)prod) >> 8) + (long)transform[k + 1]));
                        }
                    }
                }
            }
            return data;
        }

        private bool IsColorConversionNeeded
        {
            get
            {
                if (Adobe != null)
                {
                    // The adobe transform marker overrides any previous setting.
                    return Adobe.TransformCode != 0;
                }
                if (NumComponents == 3)
                {
                    if (_colorTransform == 0)
                    {
                        // If the Adobe transform marker is not present and the image dictionary has a
                        // 'ColorTransform' entry, explicitly set to `0`, then the colours should *not* be transformed.
                        return false;
                    }
                    if (_components[0].Index == /* "R" = */ 0x52 && _components[1].Index == /* "G" = */ 0x47 &&
                        _components[2].Index == /* "B" = */ 0x42)
                    {
                        // If the three components are indexed as RGB in ASCII then the colours should *not* be
                        // transformed.
                        return false;
                    }
                    return true;
                }
                // `NumComponents != 3`
                if (_colorTransform == 1)
                {
                    // If the Adobe transform marker is not present and the image dictionary has a 'ColorTransform'
                    // entry, explicitly set to `1`, then the colours should be transformed.
                    return true;
                }
                return false;
            }
        }

        private static byte[] ConvertYccToRgb(byte[] data)
        {
            for (int i = 0, length = data.Length; i < length; i += 3)
            {
                double Y = data[i], Cb = data[i + 1], Cr = data[i + 2];
                data[i] = Clamp(Y - 179.456 + 1.402 * Cr);
                data[i + 1] = Clamp(Y + 135.459 - 0.344 * Cb - 0.714 * Cr);
                data[i + 2] = Clamp(Y - 226.816 + 1.772 * Cb);
            }
            return data;
        }

        private static byte[] ConvertYccToRgba(byte[] data, byte[] output)
        {
            for (int i = 0, j = 0, length = data.Length; i < length; i += 3, j += 4)
            {
                double Y = data[i], Cb = data[i + 1], Cr = data[i + 2];
                output[j] = Clamp(Y - 179.456 + 1.402 * Cr);
                output[j + 1] = Clamp(Y + 135.459 - 0.344 * Cb - 0.714 * Cr);
                output[j + 2] = Clamp(Y - 226.816 + 1.772 * Cb);
                output[j + 3] = 255;
            }
            return output;
        }

        private static void YcckToRgb(double Y, double Cb, double Cr, double k, out byte r, out byte g, out byte b)
        {
            r = Clamp(-122.67195406894 +
                Cb * (-6.60635669420364e-5 * Cb + 0.000437130475926232 * Cr - 5.4080610064599e-5 * Y +
                      0.00048449797120281 * k - 0.154362151871126) +
                Cr * (-0.000957964378445773 * Cr + 0.000817076911346625 * Y - 0.00477271405408747 * k +
                      1.53380253221734) +
                Y * (0.000961250184130688 * Y - 0.00266257332283933 * k + 0.48357088451265) +
                k * (-0.000336197177618394 * k + 0.484791561490776));

            g = Clamp(107.268039397724 +
                Cb * (2.19927104525741e-5 * Cb - 0.000640992018297945 * Cr + 0.000659397001245577 * Y +
                      0.000426105652938837 * k - 0.176491792462875) +
                Cr * (-0.000778269941513683 * Cr + 0.00130872261408275 * Y + 0.000770482631801132 * k -
                      0.151051492775562) +
                Y * (0.00126935368114843 * Y - 0.00265090189010898 * k + 0.25802910206845) +
                k * (-0.000318913117588328 * k - 0.213742400323665));

            b = Clamp(-20.810012546947 +
                Cb * (-0.000570115196973677 * Cb - 2.63409051004589e-5 * Cr + 0.0020741088115012 * Y -
                      0.00288260236853442 * k + 0.814272968359295) +
                Cr * (-1.53496057440975e-5 * Cr - 0.000132689043961446 * Y + 0.000560833691242812 * k -
                      0.195152027534049) +
                Y * (0.00174418132927582 * Y - 0.00255243321439347 * k + 0.116935020465145) +
                k * (-0.000343531996510555 * k + 0.24165260232407));
        }

        private static byte[] ConvertYcckToRgb(byte[] data)
        {
            int offset = 0;
            for (int i = 0, length = data.Length; i < length; i += 4)
            {
                byte r, g, b;
                YcckToRgb(data[i], data[i + 1], data[i + 2], data[i + 3], out r, out g, out b);
                data[offset++] = r;
                data[offset++] = g;
                data[offset++] = b;
            }
            // Ensure that only the converted RGB data is returned.
            return Trim(data, offset);
        }

        private static byte[] ConvertYcckToRgba(byte[] data)
        {
            for (int i = 0, length = data.Length; i < length; i += 4)
            {
                byte r, g, b;
                YcckToRgb(data[i], data[i + 1], data[i + 2], data[i + 3], out r, out g, out b);
                data[i] = r;
                data[i + 1] = g;
                data[i + 2] = b;
                data[i + 3] = 255;
            }
            return data;
        }

        private static byte[] ConvertYcckToCmyk(byte[] data)
        {
            for (int i = 0, length = data.Length; i < length; i += 4)
            {
                double Y = data[i], Cb = data[i + 1], Cr = data[i + 2];
                data[i] = Clamp(434.456 - Y - 1.402 * Cr);
                data[i + 1] = Clamp(119.541 - Y + 0.344 * Cb + 0.714 * Cr);
                data[i + 2] = Clamp(481.816 - Y - 1.772 * Cb);
                // K in data[i + 3] is unchanged
            }
            return data;
        }

        private static void CmykToRgb(double c, double m, double y, double k, out byte r, out byte g, out byte b)
        {
            r = Clamp(255 +
                c * (-0.00006747147073602441 * c + 0.0008379262121013727 * m + 0.0002894718188643294 * y +
                     0.003264231057537806 * k - 1.1185611867203937) +
                m * (0.000026374107616089405 * m - 0.00008626949158638572 * y - 0.0002748769067499491 * k -
                     0.02155688794978967) +
                y * (-0.00003878099212869363 * y - 0.0003267808279485286 * k + 0.0686742238595345) -
                k * (0.0003361971776183937 * k + 0.7430659151342254));

            g = Clamp(255 +
                c * (0.00013596372813588848 * c + 0.000924537132573585 * m + 0.00010567359618683593 * y +
                     0.0004791864687436512 * k - 0.3109689587515875) +
                m * (-0.00023545346108370344 * m + 0.0002702845253534714 * y + 0.0020200308977307156 * k -
                     0.7488052167015494) +
                y * (0.00006834815998235662 * y + 0.00015168452363460973 * k - 0.09751927774728933) -
                k * (0.0003189131175883281 * k + 0.7364883807733168));

            b = Clamp(255 +
                c * (0.000013598650411385307 * c + 0.00012423956175490851 * m + 0.0004751985097583589 * y -
                     0.0000036729317476630422 * k - 0.05562186980264034) +
                m * (0.00016141380598724676 * m + 0.0009692239130725186 * y + 0.0007782692450036253 * k -
                     0.44015232367526463) +
                y * (5.068882914068769e-7 * y + 0.0017778369011375071 * k - 0.7591454649749609) -
                k * (0.0003435319965105553 * k + 0.7063770186160144));
        }

        private static byte[] ConvertCmykToRgb(byte[] data)
        {
            int offset = 0;
            for (int i = 0, length = data.Length; i < length; i += 4)
            {
                byte r, g, b;
                CmykToRgb(data[i], data[i + 1], data[i + 2], data[i + 3], out r, out g, out b);
                data[offset++] = r;
                data[offset++] = g;
                data[offset++] = b;
            }
            // Ensure that only the converted RGB data is returned.
            return Trim(data, offset);
        }

        private static byte[] ConvertCmykToRgba(byte[] data)
        {
            for (int i = 0, length = data.Length; i < length; i += 4)
            {
                byte r, g, b;
                CmykToRgb(data[i], data[i + 1], data[i + 2], data[i + 3], out r, out g, out b);
                data[i] = r;
                data[i + 1] = g;
                data[i + 2] = b;
                data[i + 3] = 255;
            }
            return data;
        }

        private static byte[] Trim(byte[] data, int length)
        {
            if (length == data.Length) return data;
            var copy = new byte[length];
            Buffer.BlockCopy(data, 0, copy, 0, length);
            return copy;
        }

        /// <summary>
        /// Returns the pixels at <paramref name="width"/> x <paramref name="height"/> (nearest-neighbour scaling from the
        /// image size): 1, 3 (RGB) or 4 (CMYK, or RGBA with <paramref name="forceRGBA"/>) bytes per pixel.
        /// </summary>
        /// <param name="isSourcePDF">Must be true for data coming from a PDF: CMYK data is then not inverted.</param>
        public byte[] GetData(int width, int height, bool forceRGBA = false, bool forceRGB = false,
            bool isSourcePDF = false)
        {
            if (_components == null) throw new InvalidOperationException("The image has not been parsed.");
            if (NumComponents > 4) throw new JpegError("Unsupported color mode");
            // Type of data: Uint8ClampedArray(width * height * numComponents)
            byte[] data = GetLinearizedBlockData(width, height, isSourcePDF);

            if (NumComponents == 1 && (forceRGBA || forceRGB))
            {
                int step = forceRGBA ? 4 : 3;
                var rgbaData = new byte[data.Length * step];
                int offset = 0;
                foreach (byte gray in data)
                {
                    rgbaData[offset++] = gray;
                    rgbaData[offset++] = gray;
                    rgbaData[offset++] = gray;
                    if (forceRGBA) rgbaData[offset++] = 255;
                }
                return rgbaData;
            }
            else if (NumComponents == 3 && IsColorConversionNeeded)
            {
                if (forceRGBA)
                {
                    return ConvertYccToRgba(data, new byte[data.Length / 3 * 4]);
                }
                return ConvertYccToRgb(data);
            }
            else if (NumComponents == 4)
            {
                if (IsColorConversionNeeded)
                {
                    if (forceRGBA) return ConvertYcckToRgba(data);
                    if (forceRGB) return ConvertYcckToRgb(data);
                    return ConvertYcckToCmyk(data);
                }
                else if (forceRGBA)
                {
                    return ConvertCmykToRgba(data);
                }
                else if (forceRGB)
                {
                    return ConvertCmykToRgb(data);
                }
            }
            return data;
        }
    }
}
