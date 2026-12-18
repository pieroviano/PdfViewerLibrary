// Ported from pdf.js v3.11.174 src/core/ccitt.js (commit ce871674), Apache-2.0. Copyright Mozilla Foundation.
// Original code Copyright 1996-2003 Glyph & Cog, LLC (relicensed Apache-2.0 within pdf.js).
using System;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Filters
{
    /// <summary>Options of <see cref="CcittFaxDecoder"/> (the /DecodeParms of a CCITTFaxDecode filter).</summary>
    public sealed class CcittFaxOptions
    {
        public CcittFaxOptions()
        {
            Columns = 1728;
            EndOfBlock = true;
        }

        /// <summary>Negative: Group 4 (2D); zero: Group 3 1D; positive: Group 3 mixed 1D/2D.</summary>
        public int K { get; set; }

        public bool EndOfLine { get; set; }
        public bool EncodedByteAlign { get; set; }

        /// <summary>Row width in pixels; 0 or less than 0 selects the default (1728 for zero).</summary>
        public int Columns { get; set; }

        public int Rows { get; set; }
        public bool EndOfBlock { get; set; }
        public bool BlackIs1 { get; set; }
    }

    /// <summary>
    /// CCITT Group 3 / Group 4 fax decoder. <see cref="ReadNextChar"/> returns the next byte of the packed 1-bit
    /// image (0 = black unless BlackIs1), or -1 at the end of the data.
    /// </summary>
    public sealed class CcittFaxDecoder
    {
        private const int Eof = CcittTables.Eof;

        private readonly Func<int> _source;
        private bool _eof;
        private readonly int _encoding;
        private readonly bool _eoline;
        private readonly bool _byteAlign;
        private readonly int _columns;
        private readonly int _rows;
        private readonly bool _eoblock;
        private readonly bool _black;
        private readonly int[] _codingLine;
        private readonly int[] _refLine;
        private int _codingPos;
        private int _row;
        private bool _nextLine2D;
        private int _inputBits;
        private int _inputBuf;
        private int _outputBits;
        private bool _rowsDone;
        private bool _err;

        /// <param name="source">Returns the next byte of encoded data, or -1 at the end.</param>
        public CcittFaxDecoder(Func<int> source, CcittFaxOptions options = null)
        {
            if (source == null) throw new ArgumentException("CCITTFaxDecoder - invalid \"source\" parameter.");
            if (options == null) options = new CcittFaxOptions();
            _source = source;
            _eof = false;

            _encoding = options.K;
            _eoline = options.EndOfLine;
            _byteAlign = options.EncodedByteAlign;
            _columns = options.Columns != 0 ? options.Columns : 1728;
            _rows = options.Rows;
            _eoblock = options.EndOfBlock;
            _black = options.BlackIs1;

            if (_columns < 0 || _columns > int.MaxValue - 2)
            {
                throw new FormatException("Invalid /CCITTFaxDecode /Columns value.");
            }
            _codingLine = new int[_columns + 1];
            _refLine = new int[_columns + 2];

            _codingLine[0] = _columns;
            _codingPos = 0;

            _row = 0;
            _nextLine2D = _encoding < 0;
            _inputBits = 0;
            _inputBuf = 0;
            _outputBits = 0;
            _rowsDone = false;

            int code1;
            while ((code1 = LookBits(12)) == 0)
            {
                EatBits(1);
            }
            if (code1 == 1)
            {
                EatBits(12);
            }
            if (_encoding > 0)
            {
                _nextLine2D = LookBits(1) == 0;
                EatBits(1);
            }
        }

        public int ReadNextChar()
        {
            try
            {
                return ReadNextCharCore();
            }
            catch (IndexOutOfRangeException)
            {
                // Damaged data can move a position past the line buffers. pdf.js reads "undefined" there, which turns
                // outputBits into NaN and raises this error.
                throw new FormatException("Invalid /CCITTFaxDecode data, \"outputBits\" must be a number.");
            }
        }

        private int ReadNextCharCore()
        {
            if (_eof) return -1;
            int[] refLine = _refLine;
            int[] codingLine = _codingLine;
            int columns = _columns;

            int refPos, blackPixels, bits, i;

            if (_outputBits == 0)
            {
                if (_rowsDone) _eof = true;
                if (_eof) return -1;
                _err = false;

                int code1, code2, code3;
                if (_nextLine2D)
                {
                    for (i = 0; codingLine[i] < columns; ++i)
                    {
                        refLine[i] = codingLine[i];
                    }
                    refLine[i++] = columns;
                    refLine[i] = columns;
                    codingLine[0] = 0;
                    _codingPos = 0;
                    refPos = 0;
                    blackPixels = 0;

                    while (codingLine[_codingPos] < columns)
                    {
                        code1 = GetTwoDimCode();
                        switch (code1)
                        {
                            case CcittTables.TwoDimPass:
                                AddPixels(refLine[refPos + 1], blackPixels);
                                if (refLine[refPos + 1] < columns) refPos += 2;
                                break;
                            case CcittTables.TwoDimHoriz:
                                code1 = code2 = 0;
                                if (blackPixels != 0)
                                {
                                    do { code1 += code3 = GetBlackCode(); } while (code3 >= 64);
                                    do { code2 += code3 = GetWhiteCode(); } while (code3 >= 64);
                                }
                                else
                                {
                                    do { code1 += code3 = GetWhiteCode(); } while (code3 >= 64);
                                    do { code2 += code3 = GetBlackCode(); } while (code3 >= 64);
                                }
                                AddPixels(codingLine[_codingPos] + code1, blackPixels);
                                if (codingLine[_codingPos] < columns)
                                {
                                    AddPixels(codingLine[_codingPos] + code2, blackPixels ^ 1);
                                }
                                while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                {
                                    refPos += 2;
                                }
                                break;
                            case CcittTables.TwoDimVertR3:
                                AddPixels(refLine[refPos] + 3, blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case CcittTables.TwoDimVertR2:
                                AddPixels(refLine[refPos] + 2, blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case CcittTables.TwoDimVertR1:
                                AddPixels(refLine[refPos] + 1, blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case CcittTables.TwoDimVert0:
                                AddPixels(refLine[refPos], blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case CcittTables.TwoDimVertL3:
                                AddPixelsNeg(refLine[refPos] - 3, blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    if (refPos > 0) --refPos; else ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case CcittTables.TwoDimVertL2:
                                AddPixelsNeg(refLine[refPos] - 2, blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    if (refPos > 0) --refPos; else ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case CcittTables.TwoDimVertL1:
                                AddPixelsNeg(refLine[refPos] - 1, blackPixels);
                                blackPixels ^= 1;
                                if (codingLine[_codingPos] < columns)
                                {
                                    if (refPos > 0) --refPos; else ++refPos;
                                    while (refLine[refPos] <= codingLine[_codingPos] && refLine[refPos] < columns)
                                    {
                                        refPos += 2;
                                    }
                                }
                                break;
                            case Eof:
                                AddPixels(columns, 0);
                                _eof = true;
                                break;
                            default:
                                PdfLog.Information("bad 2d code");
                                AddPixels(columns, 0);
                                _err = true;
                                break;
                        }
                    }
                }
                else
                {
                    codingLine[0] = 0;
                    _codingPos = 0;
                    blackPixels = 0;
                    while (codingLine[_codingPos] < columns)
                    {
                        code1 = 0;
                        if (blackPixels != 0)
                        {
                            do { code1 += code3 = GetBlackCode(); } while (code3 >= 64);
                        }
                        else
                        {
                            do { code1 += code3 = GetWhiteCode(); } while (code3 >= 64);
                        }
                        AddPixels(codingLine[_codingPos] + code1, blackPixels);
                        blackPixels ^= 1;
                    }
                }

                bool gotEol = false;

                if (_byteAlign) _inputBits &= ~7;

                if (!_eoblock && _row == _rows - 1)
                {
                    _rowsDone = true;
                }
                else
                {
                    code1 = LookBits(12);
                    if (_eoline)
                    {
                        while (code1 != Eof && code1 != 1)
                        {
                            EatBits(1);
                            code1 = LookBits(12);
                        }
                    }
                    else
                    {
                        while (code1 == 0)
                        {
                            EatBits(1);
                            code1 = LookBits(12);
                        }
                    }
                    if (code1 == 1)
                    {
                        EatBits(12);
                        gotEol = true;
                    }
                    else if (code1 == Eof)
                    {
                        _eof = true;
                    }
                }

                if (!_eof && _encoding > 0 && !_rowsDone)
                {
                    _nextLine2D = LookBits(1) == 0;
                    EatBits(1);
                }

                if (_eoblock && gotEol && _byteAlign)
                {
                    code1 = LookBits(12);
                    if (code1 == 1)
                    {
                        EatBits(12);
                        if (_encoding > 0)
                        {
                            LookBits(1);
                            EatBits(1);
                        }
                        if (_encoding >= 0)
                        {
                            for (i = 0; i < 4; ++i)
                            {
                                code1 = LookBits(12);
                                if (code1 != 1) PdfLog.Information("bad rtc code: " + code1);
                                EatBits(12);
                                if (_encoding > 0)
                                {
                                    LookBits(1);
                                    EatBits(1);
                                }
                            }
                        }
                        _eof = true;
                    }
                }
                else if (_err && _eoline)
                {
                    while (true)
                    {
                        code1 = LookBits(13);
                        if (code1 == Eof)
                        {
                            _eof = true;
                            return -1;
                        }
                        if ((code1 >> 1) == 1) break;
                        EatBits(1);
                    }
                    EatBits(12);
                    if (_encoding > 0)
                    {
                        EatBits(1);
                        _nextLine2D = (code1 & 1) == 0;
                    }
                }

                _codingPos = codingLine[0] > 0 ? 0 : 1;
                _outputBits = codingLine[_codingPos];
                _row++;
            }

            int c;
            if (_outputBits >= 8)
            {
                c = (_codingPos & 1) != 0 ? 0 : 0xff;
                _outputBits -= 8;
                if (_outputBits == 0 && codingLine[_codingPos] < columns)
                {
                    _codingPos++;
                    _outputBits = codingLine[_codingPos] - codingLine[_codingPos - 1];
                }
            }
            else
            {
                bits = 8;
                c = 0;
                do
                {
                    if (_outputBits > bits)
                    {
                        c <<= bits;
                        if ((_codingPos & 1) == 0) c |= 0xff >> (8 - bits);
                        _outputBits -= bits;
                        bits = 0;
                    }
                    else
                    {
                        c <<= _outputBits;
                        if ((_codingPos & 1) == 0) c |= 0xff >> (8 - _outputBits);
                        bits -= _outputBits;
                        _outputBits = 0;
                        if (codingLine[_codingPos] < columns)
                        {
                            _codingPos++;
                            _outputBits = codingLine[_codingPos] - codingLine[_codingPos - 1];
                        }
                        else if (bits > 0)
                        {
                            c <<= bits;
                            bits = 0;
                        }
                    }
                } while (bits != 0);
            }
            if (_black) c ^= 0xff;
            return c;
        }

        private void AddPixels(int a1, int blackPixels)
        {
            int[] codingLine = _codingLine;
            int codingPos = _codingPos;

            if (a1 > codingLine[codingPos])
            {
                if (a1 > _columns)
                {
                    PdfLog.Information("row is wrong length");
                    _err = true;
                    a1 = _columns;
                }
                if (((codingPos & 1) ^ blackPixels) != 0) ++codingPos;
                codingLine[codingPos] = a1;
            }
            _codingPos = codingPos;
        }

        private void AddPixelsNeg(int a1, int blackPixels)
        {
            int[] codingLine = _codingLine;
            int codingPos = _codingPos;

            if (a1 > codingLine[codingPos])
            {
                if (a1 > _columns)
                {
                    PdfLog.Information("row is wrong length");
                    _err = true;
                    a1 = _columns;
                }
                if (((codingPos & 1) ^ blackPixels) != 0) ++codingPos;
                codingLine[codingPos] = a1;
            }
            else if (a1 < codingLine[codingPos])
            {
                if (a1 < 0)
                {
                    PdfLog.Information("invalid code");
                    _err = true;
                    a1 = 0;
                }
                while (codingPos > 0 && a1 < codingLine[codingPos - 1]) --codingPos;
                codingLine[codingPos] = a1;
            }
            _codingPos = codingPos;
        }

        // pdf.js returns [valid, code, found]; here the result is "valid" and the others are out parameters.
        // A table index past the end of the table (an undefined entry that makes pdf.js throw) counts as no match.
        private bool FindTableCode(int start, int end, int[] table, int limit, out int value, out bool found)
        {
            for (int i = start; i <= end; ++i)
            {
                int code = LookBits(i);
                if (code == Eof)
                {
                    value = 1;
                    found = false;
                    return true;
                }
                if (i < end) code <<= end - i;
                if (limit == 0 || code >= limit)
                {
                    int index = (code - limit) * 2;
                    if (index + 1 < table.Length && table[index] == i)
                    {
                        EatBits(i);
                        value = table[index + 1];
                        found = true;
                        return true;
                    }
                }
            }
            value = 0;
            found = false;
            return false;
        }

        private int GetTwoDimCode()
        {
            if (_eoblock)
            {
                int code = LookBits(7);
                if (code >= 0)
                {
                    int len = CcittTables.TwoDim[code * 2];
                    if (len > 0)
                    {
                        EatBits(len);
                        return CcittTables.TwoDim[code * 2 + 1];
                    }
                }
            }
            else
            {
                int value;
                bool found;
                if (FindTableCode(1, 7, CcittTables.TwoDim, 0, out value, out found) && found) return value;
            }
            PdfLog.Information("Bad two dim code");
            return Eof;
        }

        private int GetWhiteCode()
        {
            if (_eoblock)
            {
                int code = LookBits(12);
                if (code == Eof) return 1;
                int[] table = (code >> 5) == 0 ? CcittTables.White1 : CcittTables.White2;
                int index = ((code >> 5) == 0 ? code : code >> 3) * 2;
                if (table[index] > 0)
                {
                    EatBits(table[index]);
                    return table[index + 1];
                }
            }
            else
            {
                int value;
                bool found;
                if (FindTableCode(1, 9, CcittTables.White2, 0, out value, out found)) return value;
                if (FindTableCode(11, 12, CcittTables.White1, 0, out value, out found)) return value;
            }
            PdfLog.Information("bad white code");
            EatBits(1);
            return 1;
        }

        private int GetBlackCode()
        {
            if (_eoblock)
            {
                int code = LookBits(13);
                if (code == Eof) return 1;
                int[] table;
                int index;
                if ((code >> 7) == 0)
                {
                    table = CcittTables.Black1;
                    index = code;
                }
                else if ((code >> 9) == 0)
                {
                    table = CcittTables.Black2;
                    index = (code >> 1) - 64;
                }
                else
                {
                    table = CcittTables.Black3;
                    index = code >> 7;
                }
                index *= 2;
                if (table[index] > 0)
                {
                    EatBits(table[index]);
                    return table[index + 1];
                }
            }
            else
            {
                int value;
                bool found;
                if (FindTableCode(2, 6, CcittTables.Black3, 0, out value, out found)) return value;
                if (FindTableCode(7, 12, CcittTables.Black2, 64, out value, out found)) return value;
                if (FindTableCode(10, 13, CcittTables.Black1, 0, out value, out found)) return value;
            }
            PdfLog.Information("bad black code");
            EatBits(1);
            return 1;
        }

        private int LookBits(int n)
        {
            int c;
            while (_inputBits < n)
            {
                if ((c = _source()) == -1)
                {
                    if (_inputBits == 0) return Eof;
                    return (_inputBuf << (n - _inputBits)) & (0xffff >> (16 - n));
                }
                _inputBuf = (_inputBuf << 8) | c;
                _inputBits += 8;
            }
            return (_inputBuf >> (_inputBits - n)) & (0xffff >> (16 - n));
        }

        private void EatBits(int n)
        {
            if ((_inputBits -= n) < 0) _inputBits = 0;
        }
    }
}
