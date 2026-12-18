// Ported from pdf.js src/core/jbig2.js (v3.11.174, commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Beyond pdf.js: the composition operators AND, XNOR and REPLACE, the halftone combination operator and HSKIP follow PDFium
// (core/fxcodec/jbig2/jbig2_image.cpp ComposeTo, jbig2_htrd_proc.cpp), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2, BSD-3-Clause,
// Copyright The PDFium Authors.
// Utility types of the JBIG2 decoder: error type, bit reader, MMR hook, Huffman tables (Annex B).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>JBIG2 decoding failure (pdf.js <c>Jbig2Error</c>).</summary>
    internal sealed class Jbig2Error : PdfException
    {
        public Jbig2Error(string msg) : base("JBIG2 error: " + msg) { }
    }

    /// <summary>A bitmap as a list of rows of 0/1 pixels (pdf.js uses an array of Uint8Array).</summary>
    internal sealed class Jbig2Bitmap : List<byte[]>
    {
    }

    /// <summary>A pixel position relative to the pixel being decoded (template or adaptive template pixel).</summary>
    internal struct Jbig2Point
    {
        public int X;
        public int Y;

        public Jbig2Point(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>Byte source of the CCITT decoder (pdf.js passes an object with <c>next()</c>).</summary>
    internal interface ICcittSource
    {
        /// <summary>The next byte, or -1 at the end of the data.</summary>
        int Next();
    }

    /// <summary>
    /// MMR-coded bitmaps: pdf.js decodes them with its CCITTFaxDecoder (K = -1, Columns = width, Rows = height,
    /// BlackIs1, EndOfBlock). The reader factory is a replaceable hook so tests can substitute a fake; the
    /// default is the CCITT port. A source rather than a byte range is needed because several bitmaps
    /// (halftone bit planes) are read from one continuous MMR stream and the decoder consumes the shared reader.
    /// </summary>
    internal static class Jbig2Mmr
    {
        /// <summary>Creates the <c>readNextChar</c> function of a CCITT decoder over the source.</summary>
        internal static Func<ICcittSource, int, int, bool, Func<int>> CreateReader = CreateCcittReader;

        private static Func<int> CreateCcittReader(ICcittSource source, int width, int height, bool endOfBlock)
        {
            var decoder = new CcittFaxDecoder(source.Next, new CcittFaxOptions
            {
                K = -1,
                Columns = width,
                Rows = height,
                BlackIs1 = true,
                EndOfBlock = endOfBlock,
            });
            return decoder.ReadNextChar;
        }

        /// <summary>
        /// Convenience for tests and callers with a plain byte range: decodes one MMR bitmap into packed rows
        /// (height x ceil(width/8) bytes, 1 = black).
        /// </summary>
        internal static byte[] Decode(byte[] data, int start, int end, int width, int height, bool endOfBlock)
        {
            Jbig2Bitmap bitmap = Jbig2Decoder.DecodeMmrBitmap(new Reader(data, start, end), width, height, endOfBlock);
            int rowSize = (width + 7) >> 3;
            var packed = new byte[rowSize * height];
            for (int y = 0; y < height; y++)
            {
                byte[] row = bitmap[y];
                for (int x = 0; x < width; x++)
                {
                    if (row[x] != 0) packed[y * rowSize + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                }
            }
            return packed;
        }
    }

    internal sealed class Reader : ICcittSource
    {
        public readonly byte[] Data;
        public int Start;
        public int End;
        public int Position;
        private int _shift = -1;
        private int _currentByte;

        public Reader(byte[] data, int start, int end)
        {
            Data = data;
            Start = start;
            End = end;
            Position = start;
        }

        public int ReadBit()
        {
            if (_shift < 0)
            {
                if (Position >= End)
                {
                    throw new Jbig2Error("end of data while reading bit");
                }
                _currentByte = Jbig2Util.At(Data, Position++);
                _shift = 7;
            }
            int bit = (_currentByte >> _shift) & 1;
            _shift--;
            return bit;
        }

        public int ReadBits(int numBits)
        {
            int result = 0;
            for (int i = numBits - 1; i >= 0; i--)
            {
                result |= ReadBit() << i;
            }
            return result;
        }

        public void ByteAlign()
        {
            _shift = -1;
        }

        public int Next()
        {
            if (Position >= End)
            {
                return -1;
            }
            return Jbig2Util.At(Data, Position++);
        }
    }

    internal static class Jbig2Util
    {
        /// <summary>
        /// Combines a source pixel into a destination pixel (JBIG2 7.4.1.5 / PDFium JBig2_Image::ComposeTo):
        /// 0 OR, 1 AND, 2 XOR, 3 XNOR, 4 REPLACE. Pixels are 0 or 1. Not in pdf.js 3.11, which only has OR and XOR.
        /// </summary>
        public static byte Combine(byte dst, byte src, int op)
        {
            switch (op)
            {
                case 0: return (byte)(dst | src);
                case 1: return (byte)(dst & src);
                case 2: return (byte)(dst ^ src);
                case 3: return (byte)((dst ^ src) ^ 1);
                default: return src;
            }
        }

        /// <summary>Byte at an index; 0 outside the array (an out-of-range typed array read is undefined in JS).</summary>
        public static int At(byte[] data, long index)
        {
            return index >= 0 && index < data.Length ? data[index] : 0;
        }

        public static int ReadInt8(byte[] data, long offset)
        {
            return (sbyte)At(data, offset);
        }

        public static int ReadUint16(byte[] data, long offset)
        {
            return (At(data, offset) << 8) | At(data, offset + 1);
        }

        public static long ReadUint32(byte[] data, long offset)
        {
            unchecked
            {
                uint v = (uint)((At(data, offset) << 24) | (At(data, offset + 1) << 16) |
                                (At(data, offset + 2) << 8) | At(data, offset + 3));
                return v;
            }
        }

        /// <summary>pdf.js <c>log2</c>: the ceiling of log2, and 0 for values up to 0.</summary>
        public static int Log2(long x)
        {
            if (x <= 0)
            {
                return 0;
            }
            int k = 0;
            while (k < 62 && (1L << k) < x) k++;
            return k;
        }

        /// <summary>PDFium: kJBig2MaxExportSymbols and kJBig2MaxNewSymbols.</summary>
        public const long MaxSymbols = 1 << 20;

        /// <summary>Converts a decoded size to an int; JavaScript would fail allocating a negative or huge array.</summary>
        public static int Dim(long value)
        {
            if (value < 0 || value > int.MaxValue)
            {
                throw new Jbig2Error("invalid bitmap size " + value);
            }
            return (int)value;
        }

        /// <summary>Rejects bitmaps of more than 2^29 pixels (one byte each); a damaged or hostile header would exhaust memory.</summary>
        public static void CheckBitmapSize(long width, long height)
        {
            // PDFium: kJBig2MaxImageSize per side; one byte per pixel here, so also bound the area.
            if (width > PdfLimits.MaxJbig2ImageSize || height > PdfLimits.MaxJbig2ImageSize
                || (width > 0 && height > 0 && width * height > Math.Min(1L << 29, (long)PdfLimits.MaxDecodedStreamSize)))
            {
                throw new Jbig2Error("bitmap too large: " + width + "x" + height);
            }
        }

        public static int Clamp(long value)
        {
            return value > int.MaxValue ? int.MaxValue : value < 0 ? 0 : (int)value;
        }
    }

    internal sealed class HuffmanLine
    {
        public bool IsOOB;
        public long RangeLow;
        public int PrefixLength;
        public int RangeLength;
        public int PrefixCode;
        public bool IsLowerRange;

        /// <summary>Normal, upper range or lower range line (upper range lines are processed like normal ones).</summary>
        public HuffmanLine(long rangeLow, int prefixLength, int rangeLength, int prefixCode, bool lower = false)
        {
            RangeLow = rangeLow;
            PrefixLength = prefixLength;
            RangeLength = rangeLength;
            PrefixCode = prefixCode;
            IsLowerRange = lower;
        }

        /// <summary>OOB line.</summary>
        public HuffmanLine(int prefixLength, int prefixCode)
        {
            IsOOB = true;
            PrefixLength = prefixLength;
            PrefixCode = prefixCode;
        }
    }

    internal sealed class HuffmanTreeNode
    {
        private readonly HuffmanTreeNode[] _children = new HuffmanTreeNode[2];
        private readonly bool _isLeaf;
        private readonly int _rangeLength;
        private readonly long _rangeLow;
        private readonly bool _isLowerRange;
        private readonly bool _isOOB;

        public HuffmanTreeNode(HuffmanLine line)
        {
            if (line != null)
            {
                _isLeaf = true;
                _rangeLength = line.RangeLength;
                _rangeLow = line.RangeLow;
                _isLowerRange = line.IsLowerRange;
                _isOOB = line.IsOOB;
            }
        }

        public void BuildTree(HuffmanLine line, int shift)
        {
            int bit = (line.PrefixCode >> shift) & 1;
            if (shift <= 0)
            {
                // Create a leaf node.
                _children[bit] = new HuffmanTreeNode(line);
            }
            else
            {
                // Create an intermediate node and continue recursively.
                HuffmanTreeNode node = _children[bit];
                if (node == null)
                {
                    _children[bit] = node = new HuffmanTreeNode(null);
                }
                node.BuildTree(line, shift - 1);
            }
        }

        /// <summary>Decodes a value; null is the out-of-band value.</summary>
        public long? DecodeNode(Reader reader)
        {
            if (_isLeaf)
            {
                if (_isOOB)
                {
                    return null;
                }
                int htOffset = reader.ReadBits(_rangeLength);
                return _rangeLow + (_isLowerRange ? -(long)htOffset : htOffset);
            }
            HuffmanTreeNode node = _children[reader.ReadBit()];
            if (node == null)
            {
                throw new Jbig2Error("invalid Huffman data");
            }
            return node.DecodeNode(reader);
        }
    }

    internal sealed class HuffmanTable
    {
        private readonly HuffmanTreeNode _rootNode;

        public HuffmanTable(List<HuffmanLine> lines, bool prefixCodesDone)
        {
            if (!prefixCodesDone)
            {
                AssignPrefixCodes(lines);
            }
            // Create Huffman tree.
            _rootNode = new HuffmanTreeNode(null);
            for (int i = 0, ii = lines.Count; i < ii; i++)
            {
                HuffmanLine line = lines[i];
                if (line.PrefixLength > 0)
                {
                    _rootNode.BuildTree(line, line.PrefixLength - 1);
                }
            }
        }

        public long? Decode(Reader reader)
        {
            return _rootNode.DecodeNode(reader);
        }

        // Annex B.3 Assigning the prefix codes.
        private static void AssignPrefixCodes(List<HuffmanLine> lines)
        {
            int linesLength = lines.Count;
            int prefixLengthMax = 0;
            for (int i = 0; i < linesLength; i++)
            {
                prefixLengthMax = Math.Max(prefixLengthMax, lines[i].PrefixLength);
            }

            var histogram = new int[prefixLengthMax + 1];
            for (int i = 0; i < linesLength; i++)
            {
                histogram[lines[i].PrefixLength]++;
            }
            int currentLength = 1, firstCode = 0;
            histogram[0] = 0;

            while (currentLength <= prefixLengthMax)
            {
                firstCode = unchecked(firstCode + histogram[currentLength - 1]) << 1;
                int currentCode = firstCode;
                int currentTemp = 0;
                while (currentTemp < linesLength)
                {
                    HuffmanLine line = lines[currentTemp];
                    if (line.PrefixLength == currentLength)
                    {
                        line.PrefixCode = currentCode;
                        currentCode++;
                    }
                    currentTemp++;
                }
                currentLength++;
            }
        }
    }

    /// <summary>The Huffman tables selected by a symbol dictionary or a text region segment.</summary>
    internal sealed class HuffmanTables
    {
        public HuffmanTable SymbolIDTable;
        public HuffmanTable TableFirstS;
        public HuffmanTable TableDeltaS;
        public HuffmanTable TableDeltaT;
        public HuffmanTable TableDeltaHeight;
        public HuffmanTable TableDeltaWidth;
        public HuffmanTable TableBitmapSize;
        public HuffmanTable TableAggregateInstances;
    }

    internal static class JbigHuffman
    {
        private static readonly Dictionary<int, HuffmanTable> StandardTablesCache = new Dictionary<int, HuffmanTable>();

        private static HuffmanLine L(long low, int prefixLength, int rangeLength, int code)
        {
            return new HuffmanLine(low, prefixLength, rangeLength, code);
        }

        private static HuffmanLine Lower(long low, int prefixLength, int rangeLength, int code)
        {
            return new HuffmanLine(low, prefixLength, rangeLength, code, true);
        }

        private static HuffmanLine Oob(int prefixLength, int code)
        {
            return new HuffmanLine(prefixLength, code);
        }

        // Annex B.5 Standard Huffman tables.
        public static HuffmanTable GetStandardTable(int number)
        {
            lock (StandardTablesCache)
            {
                HuffmanTable table;
                if (StandardTablesCache.TryGetValue(number, out table))
                {
                    return table;
                }
                HuffmanLine[] lines;
                switch (number)
                {
                    case 1:
                        lines = new[]
                        {
                            L(0, 1, 4, 0x0), L(16, 2, 8, 0x2), L(272, 3, 16, 0x6),
                            L(65808, 3, 32, 0x7), // upper
                        };
                        break;
                    case 2:
                        lines = new[]
                        {
                            L(0, 1, 0, 0x0), L(1, 2, 0, 0x2), L(2, 3, 0, 0x6), L(3, 4, 3, 0xe), L(11, 5, 6, 0x1e),
                            L(75, 6, 32, 0x3e), // upper
                            Oob(6, 0x3f),
                        };
                        break;
                    case 3:
                        lines = new[]
                        {
                            L(-256, 8, 8, 0xfe), L(0, 1, 0, 0x0), L(1, 2, 0, 0x2), L(2, 3, 0, 0x6), L(3, 4, 3, 0xe),
                            L(11, 5, 6, 0x1e), Lower(-257, 8, 32, 0xff),
                            L(75, 7, 32, 0x7e), // upper
                            Oob(6, 0x3e),
                        };
                        break;
                    case 4:
                        lines = new[]
                        {
                            L(1, 1, 0, 0x0), L(2, 2, 0, 0x2), L(3, 3, 0, 0x6), L(4, 4, 3, 0xe), L(12, 5, 6, 0x1e),
                            L(76, 5, 32, 0x1f), // upper
                        };
                        break;
                    case 5:
                        lines = new[]
                        {
                            L(-255, 7, 8, 0x7e), L(1, 1, 0, 0x0), L(2, 2, 0, 0x2), L(3, 3, 0, 0x6), L(4, 4, 3, 0xe),
                            L(12, 5, 6, 0x1e), Lower(-256, 7, 32, 0x7f),
                            L(76, 6, 32, 0x3e), // upper
                        };
                        break;
                    case 6:
                        lines = new[]
                        {
                            L(-2048, 5, 10, 0x1c), L(-1024, 4, 9, 0x8), L(-512, 4, 8, 0x9), L(-256, 4, 7, 0xa),
                            L(-128, 5, 6, 0x1d), L(-64, 5, 5, 0x1e), L(-32, 4, 5, 0xb), L(0, 2, 7, 0x0),
                            L(128, 3, 7, 0x2), L(256, 3, 8, 0x3), L(512, 4, 9, 0xc), L(1024, 4, 10, 0xd),
                            Lower(-2049, 6, 32, 0x3e),
                            L(2048, 6, 32, 0x3f), // upper
                        };
                        break;
                    case 7:
                        lines = new[]
                        {
                            L(-1024, 4, 9, 0x8), L(-512, 3, 8, 0x0), L(-256, 4, 7, 0x9), L(-128, 5, 6, 0x1a),
                            L(-64, 5, 5, 0x1b), L(-32, 4, 5, 0xa), L(0, 4, 5, 0xb), L(32, 5, 5, 0x1c),
                            L(64, 5, 6, 0x1d), L(128, 4, 7, 0xc), L(256, 3, 8, 0x1), L(512, 3, 9, 0x2),
                            L(1024, 3, 10, 0x3), Lower(-1025, 5, 32, 0x1e),
                            L(2048, 5, 32, 0x1f), // upper
                        };
                        break;
                    case 8:
                        lines = new[]
                        {
                            L(-15, 8, 3, 0xfc), L(-7, 9, 1, 0x1fc), L(-5, 8, 1, 0xfd), L(-3, 9, 0, 0x1fd),
                            L(-2, 7, 0, 0x7c), L(-1, 4, 0, 0xa), L(0, 2, 1, 0x0), L(2, 5, 0, 0x1a), L(3, 6, 0, 0x3a),
                            L(4, 3, 4, 0x4), L(20, 6, 1, 0x3b), L(22, 4, 4, 0xb), L(38, 4, 5, 0xc), L(70, 5, 6, 0x1b),
                            L(134, 5, 7, 0x1c), L(262, 6, 7, 0x3c), L(390, 7, 8, 0x7d), L(646, 6, 10, 0x3d),
                            Lower(-16, 9, 32, 0x1fe),
                            L(1670, 9, 32, 0x1ff), // upper
                            Oob(2, 0x1),
                        };
                        break;
                    case 9:
                        lines = new[]
                        {
                            L(-31, 8, 4, 0xfc), L(-15, 9, 2, 0x1fc), L(-11, 8, 2, 0xfd), L(-7, 9, 1, 0x1fd),
                            L(-5, 7, 1, 0x7c), L(-3, 4, 1, 0xa), L(-1, 3, 1, 0x2), L(1, 3, 1, 0x3), L(3, 5, 1, 0x1a),
                            L(5, 6, 1, 0x3a), L(7, 3, 5, 0x4), L(39, 6, 2, 0x3b), L(43, 4, 5, 0xb), L(75, 4, 6, 0xc),
                            L(139, 5, 7, 0x1b), L(267, 5, 8, 0x1c), L(523, 6, 8, 0x3c), L(779, 7, 9, 0x7d),
                            L(1291, 6, 11, 0x3d), Lower(-32, 9, 32, 0x1fe),
                            L(3339, 9, 32, 0x1ff), // upper
                            Oob(2, 0x0),
                        };
                        break;
                    case 10:
                        lines = new[]
                        {
                            L(-21, 7, 4, 0x7a), L(-5, 8, 0, 0xfc), L(-4, 7, 0, 0x7b), L(-3, 5, 0, 0x18),
                            L(-2, 2, 2, 0x0), L(2, 5, 0, 0x19), L(3, 6, 0, 0x36), L(4, 7, 0, 0x7c), L(5, 8, 0, 0xfd),
                            L(6, 2, 6, 0x1), L(70, 5, 5, 0x1a), L(102, 6, 5, 0x37), L(134, 6, 6, 0x38),
                            L(198, 6, 7, 0x39), L(326, 6, 8, 0x3a), L(582, 6, 9, 0x3b), L(1094, 6, 10, 0x3c),
                            L(2118, 7, 11, 0x7d), Lower(-22, 8, 32, 0xfe),
                            L(4166, 8, 32, 0xff), // upper
                            Oob(2, 0x2),
                        };
                        break;
                    case 11:
                        lines = new[]
                        {
                            L(1, 1, 0, 0x0), L(2, 2, 1, 0x2), L(4, 4, 0, 0xc), L(5, 4, 1, 0xd), L(7, 5, 1, 0x1c),
                            L(9, 5, 2, 0x1d), L(13, 6, 2, 0x3c), L(17, 7, 2, 0x7a), L(21, 7, 3, 0x7b),
                            L(29, 7, 4, 0x7c), L(45, 7, 5, 0x7d), L(77, 7, 6, 0x7e),
                            L(141, 7, 32, 0x7f), // upper
                        };
                        break;
                    case 12:
                        lines = new[]
                        {
                            L(1, 1, 0, 0x0), L(2, 2, 0, 0x2), L(3, 3, 1, 0x6), L(5, 5, 0, 0x1c), L(6, 5, 1, 0x1d),
                            L(8, 6, 1, 0x3c), L(10, 7, 0, 0x7a), L(11, 7, 1, 0x7b), L(13, 7, 2, 0x7c),
                            L(17, 7, 3, 0x7d), L(25, 7, 4, 0x7e), L(41, 8, 5, 0xfe),
                            L(73, 8, 32, 0xff), // upper
                        };
                        break;
                    case 13:
                        lines = new[]
                        {
                            L(1, 1, 0, 0x0), L(2, 3, 0, 0x4), L(3, 4, 0, 0xc), L(4, 5, 0, 0x1c), L(5, 4, 1, 0xd),
                            L(7, 3, 3, 0x5), L(15, 6, 1, 0x3a), L(17, 6, 2, 0x3b), L(21, 6, 3, 0x3c),
                            L(29, 6, 4, 0x3d), L(45, 6, 5, 0x3e), L(77, 7, 6, 0x7e),
                            L(141, 7, 32, 0x7f), // upper
                        };
                        break;
                    case 14:
                        lines = new[]
                        {
                            L(-2, 3, 0, 0x4), L(-1, 3, 0, 0x5), L(0, 1, 0, 0x0), L(1, 3, 0, 0x6), L(2, 3, 0, 0x7),
                        };
                        break;
                    case 15:
                        lines = new[]
                        {
                            L(-24, 7, 4, 0x7c), L(-8, 6, 2, 0x3c), L(-4, 5, 1, 0x1c), L(-2, 4, 0, 0xc),
                            L(-1, 3, 0, 0x4), L(0, 1, 0, 0x0), L(1, 3, 0, 0x5), L(2, 4, 0, 0xd), L(3, 5, 1, 0x1d),
                            L(5, 6, 2, 0x3d), L(9, 7, 4, 0x7d), Lower(-25, 7, 32, 0x7e),
                            L(25, 7, 32, 0x7f), // upper
                        };
                        break;
                    default:
                        throw new Jbig2Error("standard table B." + number + " does not exist");
                }

                table = new HuffmanTable(new List<HuffmanLine>(lines), true);
                StandardTablesCache[number] = table;
                return table;
            }
        }

        // Returns a Tables segment that has been earlier decoded.
        // See 7.4.2.1.6 (symbol dictionary) or 7.4.3.1.6 (text region).
        private static HuffmanTable GetCustomHuffmanTable(int index, List<long> referredTo,
            Dictionary<long, HuffmanTable> customTables)
        {
            int currentIndex = 0;
            for (int i = 0, ii = referredTo.Count; i < ii; i++)
            {
                HuffmanTable table;
                if (customTables != null && customTables.TryGetValue(referredTo[i], out table))
                {
                    if (index == currentIndex)
                    {
                        return table;
                    }
                    currentIndex++;
                }
            }
            throw new Jbig2Error("can't find custom Huffman table");
        }

        public static HuffmanTables GetTextRegionHuffmanTables(TextRegionInfo textRegion, List<long> referredTo,
            Dictionary<long, HuffmanTable> customTables, int numberOfSymbols, Reader reader)
        {
            // 7.4.3.1.7 Symbol ID Huffman table decoding

            // Read code lengths for RUNCODEs 0...34.
            var codes = new List<HuffmanLine>();
            for (int i = 0; i <= 34; i++)
            {
                int codeLength = reader.ReadBits(4);
                codes.Add(new HuffmanLine(i, codeLength, 0, 0));
            }
            // Assign Huffman codes for RUNCODEs.
            var runCodesTable = new HuffmanTable(codes, false);

            // Read a Huffman code using the assignment above.
            // Interpret the RUNCODE codes and the additional bits (if any).
            codes.Clear();
            for (int i = 0; i < numberOfSymbols;)
            {
                long codeLength = runCodesTable.Decode(reader) ?? 0;
                if (codeLength >= 32)
                {
                    int repeatedLength, numberOfRepeats;
                    switch (codeLength)
                    {
                        case 32:
                            if (i == 0)
                            {
                                throw new Jbig2Error("no previous value in symbol ID table");
                            }
                            numberOfRepeats = reader.ReadBits(2) + 3;
                            repeatedLength = codes[i - 1].PrefixLength;
                            break;
                        case 33:
                            numberOfRepeats = reader.ReadBits(3) + 3;
                            repeatedLength = 0;
                            break;
                        case 34:
                            numberOfRepeats = reader.ReadBits(7) + 11;
                            repeatedLength = 0;
                            break;
                        default:
                            throw new Jbig2Error("invalid code length in symbol ID table");
                    }
                    for (int j = 0; j < numberOfRepeats; j++)
                    {
                        codes.Add(new HuffmanLine(i, repeatedLength, 0, 0));
                        i++;
                    }
                }
                else
                {
                    codes.Add(new HuffmanLine(i, (int)codeLength, 0, 0));
                    i++;
                }
            }
            reader.ByteAlign();
            var symbolIDTable = new HuffmanTable(codes, false);

            // 7.4.3.1.6 Text region segment Huffman table selection

            int customIndex = 0;
            HuffmanTable tableFirstS, tableDeltaS, tableDeltaT;

            switch (textRegion.HuffmanFS)
            {
                case 0:
                case 1:
                    tableFirstS = GetStandardTable(textRegion.HuffmanFS + 6);
                    break;
                case 3:
                    tableFirstS = GetCustomHuffmanTable(customIndex, referredTo, customTables);
                    customIndex++;
                    break;
                default:
                    throw new Jbig2Error("invalid Huffman FS selector");
            }

            switch (textRegion.HuffmanDS)
            {
                case 0:
                case 1:
                case 2:
                    tableDeltaS = GetStandardTable(textRegion.HuffmanDS + 8);
                    break;
                case 3:
                    tableDeltaS = GetCustomHuffmanTable(customIndex, referredTo, customTables);
                    customIndex++;
                    break;
                default:
                    throw new Jbig2Error("invalid Huffman DS selector");
            }

            switch (textRegion.HuffmanDT)
            {
                case 0:
                case 1:
                case 2:
                    tableDeltaT = GetStandardTable(textRegion.HuffmanDT + 11);
                    break;
                case 3:
                    tableDeltaT = GetCustomHuffmanTable(customIndex, referredTo, customTables);
                    customIndex++;
                    break;
                default:
                    throw new Jbig2Error("invalid Huffman DT selector");
            }

            if (textRegion.Refinement)
            {
                // Load tables RDW, RDH, RDX and RDY.
                throw new Jbig2Error("refinement with Huffman is not supported");
            }

            return new HuffmanTables
            {
                SymbolIDTable = symbolIDTable,
                TableFirstS = tableFirstS,
                TableDeltaS = tableDeltaS,
                TableDeltaT = tableDeltaT,
            };
        }

        public static HuffmanTables GetSymbolDictionaryHuffmanTables(SymbolDictionaryInfo dictionary,
            List<long> referredTo, Dictionary<long, HuffmanTable> customTables)
        {
            // 7.4.2.1.6 Symbol dictionary segment Huffman table selection

            int customIndex = 0;
            HuffmanTable tableDeltaHeight, tableDeltaWidth;
            switch (dictionary.HuffmanDHSelector)
            {
                case 0:
                case 1:
                    tableDeltaHeight = GetStandardTable(dictionary.HuffmanDHSelector + 4);
                    break;
                case 3:
                    tableDeltaHeight = GetCustomHuffmanTable(customIndex, referredTo, customTables);
                    customIndex++;
                    break;
                default:
                    throw new Jbig2Error("invalid Huffman DH selector");
            }

            switch (dictionary.HuffmanDWSelector)
            {
                case 0:
                case 1:
                    tableDeltaWidth = GetStandardTable(dictionary.HuffmanDWSelector + 2);
                    break;
                case 3:
                    tableDeltaWidth = GetCustomHuffmanTable(customIndex, referredTo, customTables);
                    customIndex++;
                    break;
                default:
                    throw new Jbig2Error("invalid Huffman DW selector");
            }

            HuffmanTable tableBitmapSize, tableAggregateInstances;
            if (dictionary.BitmapSizeSelector != 0)
            {
                tableBitmapSize = GetCustomHuffmanTable(customIndex, referredTo, customTables);
                customIndex++;
            }
            else
            {
                tableBitmapSize = GetStandardTable(1);
            }

            if (dictionary.AggregationInstancesSelector != 0)
            {
                tableAggregateInstances = GetCustomHuffmanTable(customIndex, referredTo, customTables);
            }
            else
            {
                tableAggregateInstances = GetStandardTable(1);
            }

            return new HuffmanTables
            {
                TableDeltaHeight = tableDeltaHeight,
                TableDeltaWidth = tableDeltaWidth,
                TableBitmapSize = tableBitmapSize,
                TableAggregateInstances = tableAggregateInstances,
            };
        }

        // Decodes a Tables segment, i.e., a custom Huffman table. Annex B.2 Code table structure.
        public static HuffmanTable DecodeTablesSegment(byte[] data, int start, int end)
        {
            int flags = Jbig2Util.At(data, start);
            long lowestValue = unchecked((int)Jbig2Util.ReadUint32(data, start + 1));
            long highestValue = unchecked((int)Jbig2Util.ReadUint32(data, start + 5));
            var reader = new Reader(data, start + 9, end);

            int prefixSizeBits = ((flags >> 1) & 7) + 1;
            int rangeSizeBits = ((flags >> 4) & 7) + 1;
            var lines = new List<HuffmanLine>();
            int prefixLength, rangeLength;
            long currentRangeLow = lowestValue;

            // Normal table lines
            do
            {
                prefixLength = reader.ReadBits(prefixSizeBits);
                rangeLength = reader.ReadBits(rangeSizeBits);
                lines.Add(new HuffmanLine(currentRangeLow, prefixLength, rangeLength, 0));
                // A table line covers at least one value; the range is 32 bits wide, so damaged data can ask for billions.
                if (lines.Count > 65536) throw new Jbig2Error("too many lines in the Huffman table");
                currentRangeLow += 1 << rangeLength;
            }
            while (currentRangeLow < highestValue);

            // Lower range table line
            prefixLength = reader.ReadBits(prefixSizeBits);
            lines.Add(new HuffmanLine(lowestValue - 1, prefixLength, 32, 0, true));

            // Upper range table line
            prefixLength = reader.ReadBits(prefixSizeBits);
            lines.Add(new HuffmanLine(highestValue, prefixLength, 32, 0));

            if ((flags & 1) != 0)
            {
                // Out-of-band table line
                prefixLength = reader.ReadBits(prefixSizeBits);
                lines.Add(new HuffmanLine(prefixLength, 0));
            }

            return new HuffmanTable(lines, false);
        }
    }
}
