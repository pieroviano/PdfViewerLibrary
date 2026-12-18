// Ported from FreeType 2.4.3 src/cff/cffparse.c, src/cff/cfftoken.h, src/cff/cffload.c (INDEX, DICT, Private dict,
// FDArray, FDSelect, charset loading) and the face setup of src/cff/cffobjs.c (cff_face_init: font matrix and units per
// em normalization; cff_make_private_dict) (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Reads a bare CFF font program (the contents of a PDF /FontFile3 Type1C or CIDFontType0C stream) the way FreeType's cff
// driver does, keeping the integer view of the Private dictionary and the charstrings that the hinter needs. The engine's
// own CFFParser is not used: it converts the charstrings to Type 2 and keeps the numbers as doubles.
//
// Left out: OpenType wrapped CFF (OTTO), the encoding table (a malformed Encoding does not fail loading here, it does in
// FreeType), the string index and glyph names, the name index and style names, the stream-backed (non memory) access
// paths. All FT_ULong and FT_Pos values are 32 bit like the Win64 build of the C code.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>A font program read as FreeType's CFF driver does.</summary>
    public sealed class PsCffFont
    {
        internal const int MaxCidFonts = 32;
        private const int MaxStackDepth = 96;

        internal sealed class CffIndex
        {
            public int Count;
            public int OffSize;
            public uint Start;
            public uint DataOffset;
            public uint DataSize;
            public bool Loaded;
            public uint BytesPos; // idx->bytes (position in the data) when Loaded
            public uint[] Offsets;
        }

        internal sealed class CffDict
        {
            public int CharstringType = 2;
            public FtMatrix FontMatrix = new FtMatrix(0x10000, 0, 0, 0x10000);
            public int UnitsPerEm;
            public FtVector FontOffset;
            public FtBBox FontBBox;
            public uint CharsetOffset;
            public uint EncodingOffset;
            public uint CharstringsOffset;
            public uint PrivateOffset;
            public uint PrivateSize;
            public uint CidRegistry = 0xFFFF;
            public uint FdArrayOffset;
            public uint FdSelectOffset;
        }

        internal sealed class CffPrivate
        {
            public int NumBlueValues, NumOtherBlues, NumFamilyBlues, NumFamilyOtherBlues;
            public int[] BlueValues = new int[14];
            public int[] OtherBlues = new int[10];
            public int[] FamilyBlues = new int[14];
            public int[] FamilyOtherBlues = new int[10];
            public int BlueScale;
            public int BlueShift;
            public int BlueFuzz;
            public int StandardWidth;
            public int StandardHeight;
            public int NumSnapWidths, NumSnapHeights;
            public int[] SnapWidths = new int[13];
            public int[] SnapHeights = new int[13];
            public uint LocalSubrsOffset;
            public int DefaultWidth;
            public int NominalWidth;
        }

        internal sealed class SubFont
        {
            public CffDict FontDict = new CffDict();
            public CffPrivate Private = new CffPrivate();
            public CffIndex LocalSubrsIndex;
            public int[] LocalSubrs; // absolute positions, Count + 1 entries
            public int NumLocals;
        }

        internal byte[] Data;
        internal SubFont TopFont = new SubFont();
        internal SubFont[] SubFonts = new SubFont[0];
        internal int[] GlobalSubrs;
        internal int NumGlobals;
        internal CffIndex CharStrings;
        internal ushort[] Sids;
        internal ushort[] Cids;
        internal int MaxCid;
        private int _fdFormat;
        private int _fdDataPos;
        private int _fdDataSize;

        /// <summary>The number of glyphs of the CharStrings INDEX.</summary>
        public int NumGlyphs;

        /// <summary>True for a CID-keyed font: glyph indices passed to the loader are CIDs.</summary>
        public bool IsCidKeyed;

        /// <summary>The face level metrics (cff_face_init for a pure CFF).</summary>
        public FtFaceInfo FaceInfo;

        /// <summary>The number of glyphs of the face (max CID + 1 for a CID-keyed font).</summary>
        public int FaceNumGlyphs;

        private uint _pos;

        private PsCffFont()
        {
        }

        // ---- stream helpers (memory stream semantics) ----

        private bool Seek(uint p)
        {
            if (p > (uint)Data.Length) return false;
            _pos = p;
            return true;
        }

        private bool ReadByte(out int v)
        {
            v = 0;
            if (_pos >= (uint)Data.Length) return false;
            v = Data[_pos++];
            return true;
        }

        private bool ReadUShort(out int v)
        {
            v = 0;
            if (_pos + 1 >= (uint)Data.Length) return false;
            v = (Data[_pos] << 8) | Data[_pos + 1];
            _pos += 2;
            return true;
        }

        private bool EnterFrame(uint count)
        {
            return _pos < (uint)Data.Length && (uint)Data.Length - _pos >= count;
        }

        // ---- INDEX ----

        private bool ReadOffset(CffIndex idx, out uint result)
        {
            result = 0;
            if (_pos >= (uint)Data.Length || (uint)idx.OffSize > (uint)Data.Length - _pos) return false;
            for (int nn = 0; nn < idx.OffSize; nn++) result = (result << 8) | Data[_pos + nn];
            _pos += (uint)idx.OffSize;
            return true;
        }

        private int IndexInit(CffIndex idx, bool load)
        {
            unchecked
            {
                int error = FtErr.Ok;
                int count;

                idx.Start = _pos;
                if (!ReadUShort(out count)) return PsErr.InvalidStreamOperation;

                if (count > 0)
                {
                    int offsize;
                    uint size;

                    if (!ReadByte(out offsize)) return PsErr.InvalidStreamOperation;

                    if (offsize < 1 || offsize > 4) return FtErr.Invalid_Table;

                    idx.Count = count;
                    idx.OffSize = offsize;

                    size = (uint)(count + 1) * (uint)offsize;

                    idx.DataOffset = idx.Start + 3 + size;

                    if (!Seek(_pos + size - (uint)offsize)) return PsErr.InvalidStreamOperation;

                    if (!ReadOffset(idx, out size)) return PsErr.InvalidStreamOperation;

                    if (size == 0) return FtErr.Invalid_Table;

                    idx.DataSize = --size;

                    if (load)
                    {
                        if (!EnterFrame(size)) return PsErr.InvalidStreamOperation;
                        idx.Loaded = true;
                        idx.BytesPos = _pos;
                        _pos += size;
                    }
                    else
                    {
                        if (!Seek(_pos + size)) return PsErr.InvalidStreamOperation;
                    }
                }
                return error;
            }
        }

        private int IndexLoadOffsets(CffIndex idx)
        {
            unchecked
            {
                if (idx.Count > 0 && idx.Offsets == null)
                {
                    int offsize = idx.OffSize;
                    uint dataSize = (uint)(idx.Count + 1) * (uint)offsize;

                    if (!Seek(idx.Start + 3) || !EnterFrame(dataSize)) return PsErr.InvalidStreamOperation;

                    var offs = new uint[idx.Count + 1];
                    uint p = _pos;
                    for (int i = 0; i < offs.Length; i++, p += (uint)offsize)
                    {
                        uint v = 0;
                        for (int k = 0; k < offsize; k++) v = (v << 8) | Data[p + k];
                        offs[i] = v;
                    }
                    idx.Offsets = offs;
                }
                return FtErr.Ok;
            }
        }

        /// <summary>cff_index_get_pointers without a pool: absolute positions of the elements (Count + 1 entries).</summary>
        private int IndexGetPointers(CffIndex idx, out int[] table)
        {
            unchecked
            {
                table = null;
                if (idx.Offsets == null)
                {
                    int e = IndexLoadOffsets(idx);
                    if (e != 0) return e;
                }

                if (idx.Count > 0)
                {
                    var t = new int[idx.Count + 1];
                    uint orgBytes = idx.BytesPos;
                    uint curOffset = idx.Offsets[0] - 1;

                    if (curOffset >= idx.DataSize) curOffset = 0;

                    t[0] = (int)(orgBytes + curOffset);

                    for (int n = 1; n <= idx.Count; n++)
                    {
                        uint nextOffset = idx.Offsets[n] - 1;

                        if (nextOffset == 0 || nextOffset < curOffset || (nextOffset >= idx.DataSize && n < idx.Count))
                            nextOffset = curOffset;

                        t[n] = (int)(orgBytes + nextOffset);
                        curOffset = nextOffset;
                    }
                    table = t;
                }
                return FtErr.Ok;
            }
        }

        /// <summary>cff_index_access_element for an index that is not loaded (the stream based path).</summary>
        private int IndexAccessElement(CffIndex idx, int element, out int pos, out int len)
        {
            unchecked
            {
                pos = 0;
                len = 0;
                if (idx == null || idx.Count <= element) return FtErr.Invalid_Argument;

                uint off1, off2 = 0;

                if (idx.Offsets == null)
                {
                    uint p = (uint)element * (uint)idx.OffSize;
                    if (!Seek(idx.Start + 3 + p)) return PsErr.InvalidStreamOperation;

                    if (!ReadOffset(idx, out off1)) return PsErr.InvalidStreamOperation;

                    if (off1 != 0)
                    {
                        do
                        {
                            element++;
                            if (!ReadOffset(idx, out off2)) return PsErr.InvalidStreamOperation;
                        } while (off2 == 0 && element < idx.Count);
                    }
                }
                else
                {
                    off1 = idx.Offsets[element];
                    if (off1 != 0)
                    {
                        do
                        {
                            element++;
                            off2 = idx.Offsets[element];
                        } while (off2 == 0 && element < idx.Count);
                    }
                }

                uint size = (uint)Data.Length;
                if (off2 > size + 1 || idx.DataOffset > size - off2 + 1) off2 = size - idx.DataOffset + 1;

                if (off1 != 0 && off2 > off1)
                {
                    len = (int)(off2 - off1);
                    if (idx.Loaded)
                    {
                        pos = (int)(idx.BytesPos + off1 - 1);
                    }
                    else
                    {
                        if (!Seek(idx.DataOffset + off1 - 1) || !EnterFrame(off2 - off1))
                            return PsErr.InvalidStreamOperation;
                        pos = (int)_pos;
                    }
                }
                return FtErr.Ok;
            }
        }

        /// <summary>The bytes of a glyph charstring (cff_get_glyph_data): position and length in the font data.</summary>
        internal int GetGlyphData(int glyphIndex, out int pos, out int len)
        {
            return IndexAccessElement(CharStrings, glyphIndex, out pos, out len);
        }

        // ---- number parsing (cffparse.c) ----

        private static readonly int[] PowerTens =
        {
            1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000
        };

        private static int PowerTen(int i)
        {
            return i >= 0 && i < PowerTens.Length ? PowerTens[i] : 1;
        }

        private static int ParseInteger(byte[] d, int start, int limit)
        {
            unchecked
            {
                int p = start;
                int v = d[p++];
                int val;

                if (v == 28)
                {
                    if (p + 2 > limit) return 0;
                    val = (short)((d[p] << 8) | d[p + 1]);
                }
                else if (v == 29)
                {
                    if (p + 4 > limit) return 0;
                    val = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3];
                }
                else if (v < 247)
                {
                    val = v - 139;
                }
                else if (v < 251)
                {
                    if (p + 1 > limit) return 0;
                    val = (v - 247) * 256 + d[p] + 108;
                }
                else
                {
                    if (p + 1 > limit) return 0;
                    val = -(v - 251) * 256 - d[p] - 108;
                }
                return val;
            }
        }

        private static int ParseReal(byte[] d, int start, int limit, int powerTen, bool wantScaling, out int scaling)
        {
            unchecked
            {
                int p = start;
                uint nib;
                uint phase;
                int result, number, exponent;
                int sign = 0, exponentSign = 0;
                int exponentAdd, integerLength, fractionLength;

                scaling = 0;
                result = 0;
                number = 0;
                exponent = 0;
                exponentAdd = 0;
                integerLength = 0;
                fractionLength = 0;

                phase = 4;
                for (;;)
                {
                    if (phase != 0)
                    {
                        p++;
                        if (p >= limit) return result;
                    }

                    nib = ((uint)d[p] >> (int)phase) & 0xF;
                    phase = 4 - phase;

                    if (nib == 0xE) sign = 1;
                    else if (nib > 9) break;
                    else
                    {
                        if (number >= 0xCCCCCCC) exponentAdd++;
                        else if (nib != 0 || number != 0)
                        {
                            integerLength++;
                            number = number * 10 + (int)nib;
                        }
                    }
                }

                if (nib == 0xa)
                {
                    for (;;)
                    {
                        if (phase != 0)
                        {
                            p++;
                            if (p >= limit) return result;
                        }

                        nib = ((uint)d[p] >> (int)phase) & 0xF;
                        phase = 4 - phase;

                        if (nib >= 10) break;

                        if (nib == 0 && number == 0) exponentAdd--;
                        else if (number < 0xCCCCCCC && fractionLength < 9)
                        {
                            fractionLength++;
                            number = number * 10 + (int)nib;
                        }
                    }
                }

                if (nib == 12)
                {
                    exponentSign = 1;
                    nib = 11;
                }

                if (nib == 11)
                {
                    for (;;)
                    {
                        if (phase != 0)
                        {
                            p++;
                            if (p >= limit) return result;
                        }

                        nib = ((uint)d[p] >> (int)phase) & 0xF;
                        phase = 4 - phase;

                        if (nib >= 10) break;

                        exponent = exponent * 10 + (int)nib;

                        if (exponent > 1000) return result;
                    }

                    if (exponentSign != 0) exponent = -exponent;
                }

                exponent += powerTen + exponentAdd;

                if (wantScaling)
                {
                    fractionLength += integerLength;
                    exponent += integerLength;

                    if (fractionLength <= 5)
                    {
                        if (number > 0x7FFF)
                        {
                            result = FtCalc.FT_DivFix(number, 10);
                            scaling = exponent - fractionLength + 1;
                        }
                        else
                        {
                            if (exponent > 0)
                            {
                                int newFractionLength, shift;

                                newFractionLength = Math.Min(exponent, 5);
                                exponent -= newFractionLength;
                                shift = newFractionLength - fractionLength;

                                number *= PowerTen(shift);

                                if (number > 0x7FFF)
                                {
                                    number /= 10;
                                    exponent += 1;
                                }
                            }
                            else
                            {
                                exponent -= fractionLength;
                            }

                            result = number << 16;
                            scaling = exponent;
                        }
                    }
                    else
                    {
                        if ((number / PowerTen(fractionLength - 5)) > 0x7FFF)
                        {
                            result = FtCalc.FT_DivFix(number, PowerTen(fractionLength - 4));
                            scaling = exponent - 4;
                        }
                        else
                        {
                            result = FtCalc.FT_DivFix(number, PowerTen(fractionLength - 5));
                            scaling = exponent - 5;
                        }
                    }
                }
                else
                {
                    integerLength += exponent;
                    fractionLength -= exponent;

                    if (Math.Abs(integerLength) > 5) return result;

                    if (integerLength < 0)
                    {
                        number /= PowerTen(-integerLength);
                        fractionLength += integerLength;
                    }

                    if (fractionLength == 10)
                    {
                        number /= 10;
                        fractionLength -= 1;
                    }

                    if (fractionLength > 0)
                    {
                        if ((number / PowerTen(fractionLength)) > 0x7FFF) return result;

                        result = FtCalc.FT_DivFix(number, PowerTen(fractionLength));
                    }
                    else
                    {
                        number *= PowerTen(-fractionLength);

                        if (number > 0x7FFF) return result;

                        result = number << 16;
                    }
                }

                if (sign != 0) result = -result;

                return result;
            }
        }

        private static int ParseNum(byte[] d, int start, int limit)
        {
            int s;
            return d[start] == 30 ? (ParseReal(d, start, limit, 0, false, out s) >> 16) : ParseInteger(d, start, limit);
        }

        private static int ParseFixed(byte[] d, int start, int limit)
        {
            int s;
            return d[start] == 30 ? ParseReal(d, start, limit, 0, false, out s) : ParseInteger(d, start, limit) << 16;
        }

        private static int ParseFixedScaled(byte[] d, int start, int limit, int scaling)
        {
            unchecked
            {
                int s;
                return d[start] == 30
                    ? ParseReal(d, start, limit, scaling, false, out s)
                    : (ParseInteger(d, start, limit) * PowerTen(scaling)) << 16;
            }
        }

        private static int ParseFixedDynamic(byte[] d, int start, int limit, out int scaling)
        {
            unchecked
            {
                scaling = 0;
                if (d[start] == 30) return ParseReal(d, start, limit, 0, true, out scaling);

                int number = ParseInteger(d, start, limit);
                int integerLength;

                if (number > 0x7FFF)
                {
                    for (integerLength = 5; integerLength < 10; integerLength++)
                        if (number < PowerTen(integerLength)) break;

                    if ((number / PowerTen(integerLength - 5)) > 0x7FFF)
                    {
                        scaling = integerLength - 4;
                        return FtCalc.FT_DivFix(number, PowerTen(integerLength - 4));
                    }

                    scaling = integerLength - 5;
                    return FtCalc.FT_DivFix(number, PowerTen(integerLength - 5));
                }

                scaling = 0;
                return number << 16;
            }
        }

        // ---- DICT parsing (cff_parser_run) ----

        private enum Kind { Num, Fixed, Fixed1000, Delta, Callback }

        private sealed class FieldDef
        {
            public Kind Kind;
            public int Id;
            public int ArrayMax;
        }

        private const int CodeTopDict = 0x1000;
        private const int CodePrivate = 0x2000;

        private const int FCharstringType = 1, FFontMatrix = 2, FFontBBox = 3, FCharsetOffset = 4, FEncodingOffset = 5,
            FCharstringsOffset = 6, FPrivateDict = 7, FCidRos = 8, FFdArrayOffset = 9, FFdSelectOffset = 10,
            FBlueValues = 11, FOtherBlues = 12, FFamilyBlues = 13, FFamilyOtherBlues = 14, FBlueScale = 15,
            FBlueShift = 16, FBlueFuzz = 17, FStdWidth = 18, FStdHeight = 19, FSnapWidths = 20, FSnapHeights = 21,
            FLocalSubrs = 22, FDefaultWidth = 23, FNominalWidth = 24;

        private static readonly Dictionary<int, FieldDef> Fields = BuildFields();

        private static Dictionary<int, FieldDef> BuildFields()
        {
            var f = new Dictionary<int, FieldDef>();
            Action<int, Kind, int, int> add = delegate (int code, Kind k, int id, int max)
            {
                f[code] = new FieldDef { Kind = k, Id = id, ArrayMax = max };
            };

            int[] strs = { 0, 1, 0x100, 2, 3, 4, 0x115, 0x126 };
            foreach (int c in strs) add(CodeTopDict | c, Kind.Num, 0, 0);
            add(CodeTopDict | 0x101, Kind.Num, 0, 0);
            add(CodeTopDict | 0x102, Kind.Fixed, 0, 0);
            add(CodeTopDict | 0x103, Kind.Fixed, 0, 0);
            add(CodeTopDict | 0x104, Kind.Fixed, 0, 0);
            add(CodeTopDict | 0x105, Kind.Num, 0, 0);
            add(CodeTopDict | 0x106, Kind.Num, FCharstringType, 0);
            add(CodeTopDict | 0x107, Kind.Callback, FFontMatrix, 0);
            add(CodeTopDict | 13, Kind.Num, 0, 0);
            add(CodeTopDict | 5, Kind.Callback, FFontBBox, 0);
            add(CodeTopDict | 0x108, Kind.Num, 0, 0);
            add(CodeTopDict | 15, Kind.Num, FCharsetOffset, 0);
            add(CodeTopDict | 16, Kind.Num, FEncodingOffset, 0);
            add(CodeTopDict | 17, Kind.Num, FCharstringsOffset, 0);
            add(CodeTopDict | 18, Kind.Callback, FPrivateDict, 0);
            add(CodeTopDict | 0x114, Kind.Num, 0, 0);
            add(CodeTopDict | 0x11E, Kind.Callback, FCidRos, 0);
            add(CodeTopDict | 0x11F, Kind.Num, 0, 0);
            add(CodeTopDict | 0x120, Kind.Num, 0, 0);
            add(CodeTopDict | 0x121, Kind.Num, 0, 0);
            add(CodeTopDict | 0x122, Kind.Num, 0, 0);
            add(CodeTopDict | 0x123, Kind.Num, 0, 0);
            add(CodeTopDict | 0x124, Kind.Num, FFdArrayOffset, 0);
            add(CodeTopDict | 0x125, Kind.Num, FFdSelectOffset, 0);

            add(CodePrivate | 6, Kind.Delta, FBlueValues, 14);
            add(CodePrivate | 7, Kind.Delta, FOtherBlues, 10);
            add(CodePrivate | 8, Kind.Delta, FFamilyBlues, 14);
            add(CodePrivate | 9, Kind.Delta, FFamilyOtherBlues, 10);
            add(CodePrivate | 0x109, Kind.Fixed1000, FBlueScale, 0);
            add(CodePrivate | 0x10A, Kind.Num, FBlueShift, 0);
            add(CodePrivate | 0x10B, Kind.Num, FBlueFuzz, 0);
            add(CodePrivate | 10, Kind.Num, FStdWidth, 0);
            add(CodePrivate | 11, Kind.Num, FStdHeight, 0);
            add(CodePrivate | 0x10C, Kind.Delta, FSnapWidths, 13);
            add(CodePrivate | 0x10D, Kind.Delta, FSnapHeights, 13);
            add(CodePrivate | 0x10E, Kind.Num, 0, 0);
            add(CodePrivate | 0x10F, Kind.Fixed, 0, 0);
            add(CodePrivate | 0x110, Kind.Num, 0, 0);
            add(CodePrivate | 0x111, Kind.Num, 0, 0);
            add(CodePrivate | 0x112, Kind.Fixed, 0, 0);
            add(CodePrivate | 0x113, Kind.Num, 0, 0);
            add(CodePrivate | 19, Kind.Num, FLocalSubrs, 0);
            add(CodePrivate | 20, Kind.Num, FDefaultWidth, 0);
            add(CodePrivate | 21, Kind.Num, FNominalWidth, 0);
            return f;
        }

        private void StoreNumber(int id, CffDict dict, CffPrivate priv, int val)
        {
            switch (id)
            {
                case FCharstringType: dict.CharstringType = val; break;
                case FCharsetOffset: dict.CharsetOffset = (uint)val; break;
                case FEncodingOffset: dict.EncodingOffset = (uint)val; break;
                case FCharstringsOffset: dict.CharstringsOffset = (uint)val; break;
                case FFdArrayOffset: dict.FdArrayOffset = (uint)val; break;
                case FFdSelectOffset: dict.FdSelectOffset = (uint)val; break;
                case FBlueScale: priv.BlueScale = val; break;
                case FBlueShift: priv.BlueShift = val; break;
                case FBlueFuzz: priv.BlueFuzz = val; break;
                case FStdWidth: priv.StandardWidth = val; break;
                case FStdHeight: priv.StandardHeight = val; break;
                case FLocalSubrs: priv.LocalSubrsOffset = (uint)val; break;
                case FDefaultWidth: priv.DefaultWidth = val; break;
                case FNominalWidth: priv.NominalWidth = val; break;
            }
        }

        private int ParserRun(int objectCode, CffDict dict, CffPrivate priv, int start, int limit)
        {
            unchecked
            {
                byte[] d = Data;
                int p = start;
                var stack = new int[MaxStackDepth + 1];
                int top = 0;

                while (p < limit)
                {
                    int v = d[p];

                    if (v >= 27 && v != 31)
                    {
                        if (top >= MaxStackDepth) return FtErr.Invalid_Argument;

                        stack[top++] = p;

                        if (v == 30)
                        {
                            p++;
                            for (;;)
                            {
                                if (p >= limit) return FtErr.Ok;

                                v = d[p] >> 4;
                                if (v == 15) break;
                                v = d[p] & 0xF;
                                if (v == 15) break;
                                p++;
                            }
                        }
                        else if (v == 28) p += 2;
                        else if (v == 29) p += 4;
                        else if (v > 246) p += 1;
                    }
                    else
                    {
                        int numArgs = top;
                        int code;
                        stack[top] = p;

                        code = v;
                        if (v == 12)
                        {
                            p++;
                            if (p >= limit) return FtErr.Invalid_Argument;
                            code = 0x100 | d[p];
                        }

                        code |= objectCode;

                        FieldDef field;
                        if (Fields.TryGetValue(code, out field))
                        {
                            if (field.Kind != Kind.Delta && numArgs < 1) return FtErr.Invalid_Argument;

                            switch (field.Kind)
                            {
                                case Kind.Num:
                                    StoreNumber(field.Id, dict, priv, ParseNum(d, stack[0], stack[1]));
                                    break;

                                case Kind.Fixed:
                                    StoreNumber(field.Id, dict, priv, ParseFixed(d, stack[0], stack[1]));
                                    break;

                                case Kind.Fixed1000:
                                    StoreNumber(field.Id, dict, priv, ParseFixedScaled(d, stack[0], stack[1], 3));
                                    break;

                                case Kind.Delta:
                                {
                                    if (numArgs > field.ArrayMax) numArgs = field.ArrayMax;

                                    int[] arr = null;
                                    switch (field.Id)
                                    {
                                        case FBlueValues: arr = priv.BlueValues; priv.NumBlueValues = (byte)numArgs; break;
                                        case FOtherBlues: arr = priv.OtherBlues; priv.NumOtherBlues = (byte)numArgs; break;
                                        case FFamilyBlues: arr = priv.FamilyBlues; priv.NumFamilyBlues = (byte)numArgs; break;
                                        case FFamilyOtherBlues:
                                            arr = priv.FamilyOtherBlues;
                                            priv.NumFamilyOtherBlues = (byte)numArgs;
                                            break;
                                        case FSnapWidths: arr = priv.SnapWidths; priv.NumSnapWidths = (byte)numArgs; break;
                                        case FSnapHeights: arr = priv.SnapHeights; priv.NumSnapHeights = (byte)numArgs; break;
                                    }

                                    int val = 0;
                                    for (int i = 0; i < numArgs; i++)
                                    {
                                        val += ParseNum(d, stack[i], stack[i + 1]);
                                        arr[i] = val;
                                    }
                                    break;
                                }

                                default:
                                {
                                    int error = RunCallback(field.Id, dict, stack, top);
                                    if (error != 0) return error;
                                    break;
                                }
                            }
                        }

                        top = 0;
                    }

                    p++;
                }
                return FtErr.Ok;
            }
        }

        private int RunCallback(int id, CffDict dict, int[] stack, int top)
        {
            unchecked
            {
                byte[] d = Data;
                switch (id)
                {
                    case FFontMatrix:
                    {
                        if (top < 6) return FtErr.Stack_Underflow;

                        int di = 0;
                        int scaling;
                        dict.FontMatrix.Xx = ParseFixedDynamic(d, stack[di], stack[di + 1], out scaling);
                        di++;
                        scaling = -scaling;

                        if (scaling < 0 || scaling > 9)
                        {
                            dict.FontMatrix.Xx = 0x10000;
                            dict.FontMatrix.Yx = 0;
                            dict.FontMatrix.Yx = 0;
                            dict.FontMatrix.Yy = 0x10000;
                            dict.FontOffset.X = 0;
                            dict.FontOffset.Y = 0;
                            dict.UnitsPerEm = 1;
                            return FtErr.Ok;
                        }

                        dict.FontMatrix.Yx = ParseFixedScaled(d, stack[di], stack[di + 1], scaling); di++;
                        dict.FontMatrix.Xy = ParseFixedScaled(d, stack[di], stack[di + 1], scaling); di++;
                        dict.FontMatrix.Yy = ParseFixedScaled(d, stack[di], stack[di + 1], scaling); di++;
                        dict.FontOffset.X = ParseFixedScaled(d, stack[di], stack[di + 1], scaling); di++;
                        dict.FontOffset.Y = ParseFixedScaled(d, stack[di], stack[di + 1], scaling);
                        dict.UnitsPerEm = PowerTen(scaling);
                        return FtErr.Ok;
                    }

                    case FFontBBox:
                        if (top < 4) return FtErr.Stack_Underflow;
                        dict.FontBBox.XMin = FtCalc.FT_RoundFix(ParseFixed(d, stack[0], stack[1]));
                        dict.FontBBox.YMin = FtCalc.FT_RoundFix(ParseFixed(d, stack[1], stack[2]));
                        dict.FontBBox.XMax = FtCalc.FT_RoundFix(ParseFixed(d, stack[2], stack[3]));
                        dict.FontBBox.YMax = FtCalc.FT_RoundFix(ParseFixed(d, stack[3], stack[4]));
                        return FtErr.Ok;

                    case FPrivateDict:
                        if (top < 2) return FtErr.Stack_Underflow;
                        dict.PrivateSize = (uint)ParseNum(d, stack[0], stack[1]);
                        dict.PrivateOffset = (uint)ParseNum(d, stack[1], stack[2]);
                        return FtErr.Ok;

                    case FCidRos:
                        if (top < 3) return FtErr.Stack_Underflow;
                        dict.CidRegistry = (uint)ParseNum(d, stack[0], stack[1]);
                        return FtErr.Ok;
                }
                return FtErr.Ok;
            }
        }

        // ---- sub fonts, charset, FDSelect ----

        private int SubfontLoad(SubFont font, CffIndex idx, int fontIndex, uint baseOffset)
        {
            unchecked
            {
                CffDict top = font.FontDict;
                CffPrivate priv = font.Private;
                int pos, len;

                int error = IndexAccessElement(idx, fontIndex, out pos, out len);
                if (error == 0) error = ParserRun(CodeTopDict, top, null, pos, pos + len);
                if (error != 0) return error;

                if (top.CidRegistry != 0xFFFF) return FtErr.Ok;

                if (top.PrivateOffset != 0 && top.PrivateSize != 0)
                {
                    priv.BlueShift = 7;
                    priv.BlueFuzz = 1;
                    priv.BlueScale = (int)(0.039625 * 0x10000L * 1000);

                    uint at = baseOffset + top.PrivateOffset;
                    if (!Seek(at) || !EnterFrame(top.PrivateSize)) return PsErr.InvalidStreamOperation;

                    error = ParserRun(CodePrivate, top, priv, (int)_pos, (int)(_pos + top.PrivateSize));
                    if (error != 0) return error;

                    priv.NumBlueValues &= ~1;
                }

                if (priv.LocalSubrsOffset != 0)
                {
                    if (!Seek(baseOffset + top.PrivateOffset + priv.LocalSubrsOffset))
                        return PsErr.InvalidStreamOperation;

                    font.LocalSubrsIndex = new CffIndex();
                    error = IndexInit(font.LocalSubrsIndex, true);
                    if (error != 0) return error;

                    error = IndexGetPointers(font.LocalSubrsIndex, out font.LocalSubrs);
                    if (error != 0) return error;
                    font.NumLocals = font.LocalSubrsIndex.Count;
                }
                return FtErr.Ok;
            }
        }

        private int LoadCharset(uint baseOffset, uint offset, bool invert)
        {
            unchecked
            {
                int numGlyphs = NumGlyphs;
                int error = FtErr.Ok;
                Sids = null;

                if (offset > 2)
                {
                    if (!Seek(baseOffset + offset)) return PsErr.InvalidStreamOperation;
                    int format;
                    if (!ReadByte(out format)) return PsErr.InvalidStreamOperation;

                    Sids = new ushort[numGlyphs];
                    Sids[0] = 0;

                    switch (format)
                    {
                        case 0:
                            if (numGlyphs > 0)
                            {
                                if (!EnterFrame((uint)(numGlyphs - 1) * 2)) { Sids = null; return PsErr.InvalidStreamOperation; }
                                for (int j = 1; j < numGlyphs; j++)
                                {
                                    Sids[j] = (ushort)((Data[_pos] << 8) | Data[_pos + 1]);
                                    _pos += 2;
                                }
                            }
                            break;

                        case 1:
                        case 2:
                        {
                            int j = 1;
                            while (j < numGlyphs)
                            {
                                int glyphSid, nleft;

                                if (!ReadUShort(out glyphSid)) { Sids = null; return PsErr.InvalidStreamOperation; }

                                if (format == 2)
                                {
                                    if (!ReadUShort(out nleft)) { Sids = null; return PsErr.InvalidStreamOperation; }
                                }
                                else
                                {
                                    if (!ReadByte(out nleft)) { Sids = null; return PsErr.InvalidStreamOperation; }
                                }

                                if (glyphSid > 0xFFFF - nleft) nleft = 0xFFFF - glyphSid;

                                for (int i = 0; j < numGlyphs && i <= nleft; i++, j++, glyphSid++)
                                    Sids[j] = (ushort)glyphSid;
                            }
                            break;
                        }

                        default:
                            Sids = null;
                            return FtErr.Invalid_File_Format;
                    }
                }
                else
                {
                    ushort[] table;
                    switch ((int)offset)
                    {
                        case 0:
                            if (numGlyphs > 229) return FtErr.Invalid_File_Format;
                            table = PsCffTables.IsoAdobeCharset;
                            break;
                        case 1:
                            if (numGlyphs > 166) return FtErr.Invalid_File_Format;
                            table = PsCffTables.ExpertCharset;
                            break;
                        default:
                            if (numGlyphs > 87) return FtErr.Invalid_File_Format;
                            table = PsCffTables.ExpertSubsetCharset;
                            break;
                    }
                    Sids = new ushort[numGlyphs];
                    Array.Copy(table, Sids, numGlyphs);
                }

                if (invert)
                {
                    int maxCid = 0;
                    if (MaxCid <= 0)
                    {
                        for (int i = 0; i < numGlyphs; i++)
                            if (Sids[i] > maxCid) maxCid = Sids[i];

                        Cids = new ushort[maxCid + 1];
                        for (int j = numGlyphs - 1; j >= 0; j--) Cids[Sids[j]] = (ushort)j;
                        MaxCid = maxCid;
                    }
                }
                return error;
            }
        }

        private int LoadFdSelect(int numGlyphs, uint offset)
        {
            unchecked
            {
                int format;
                if (!Seek(offset) || !ReadByte(out format)) return PsErr.InvalidStreamOperation;

                _fdFormat = format;
                switch (format)
                {
                    case 0:
                        _fdDataSize = numGlyphs;
                        break;
                    case 3:
                    {
                        int numRanges;
                        if (!ReadUShort(out numRanges)) return PsErr.InvalidStreamOperation;
                        _fdDataSize = numRanges * 3 + 2;
                        break;
                    }
                    default:
                        return FtErr.Invalid_File_Format;
                }

                if (!EnterFrame((uint)_fdDataSize)) return PsErr.InvalidStreamOperation;
                _fdDataPos = (int)_pos;
                _pos += (uint)_fdDataSize;
                return FtErr.Ok;
            }
        }

        /// <summary>cff_fd_select_get.</summary>
        internal int FdSelectGet(int glyphIndex)
        {
            unchecked
            {
                int fd = 0;
                switch (_fdFormat)
                {
                    case 0:
                        fd = Data[_fdDataPos + glyphIndex];
                        break;

                    case 3:
                    {
                        int p = _fdDataPos;
                        int pLimit = p + _fdDataSize;
                        int first, limit;
                        int fd2;

                        first = (Data[p] << 8) | Data[p + 1];
                        p += 2;
                        do
                        {
                            if (glyphIndex < first) break;

                            fd2 = Data[p++];
                            limit = (Data[p] << 8) | Data[p + 1];
                            p += 2;

                            if (glyphIndex < limit)
                            {
                                fd = fd2;
                                break;
                            }
                            first = limit;
                        } while (p < pLimit);
                        break;
                    }
                }
                return fd;
            }
        }

        /// <summary>cff_lookup_glyph_by_stdcharcode.</summary>
        internal int LookupGlyphByStdCharCode(int charcode)
        {
            if (Sids == null) return -1;
            if (charcode < 0 || charcode > 255) return -1;

            ushort glyphSid = PsCffTables.StandardEncoding[charcode];
            for (int n = 0; n < NumGlyphs; n++)
                if (Sids[n] == glyphSid) return n;
            return -1;
        }

        /// <summary>cff_charset_cid_to_gindex.</summary>
        internal int CidToGIndex(int cid)
        {
            return cid <= MaxCid ? Cids[cid] : 0;
        }

        // ---- loading ----

        /// <summary>The Private dictionary of a sub font as the hinter's PS_Private (cff_make_private_dict).</summary>
        internal static PsPrivate MakePrivateDict(SubFont subfont)
        {
            CffPrivate c = subfont.Private;
            var p = new PsPrivate();
            p.NumBlueValues = c.NumBlueValues;
            for (int n = 0; n < c.NumBlueValues; n++) p.BlueValues[n] = (short)c.BlueValues[n];
            p.NumOtherBlues = c.NumOtherBlues;
            for (int n = 0; n < c.NumOtherBlues; n++) p.OtherBlues[n] = (short)c.OtherBlues[n];
            p.NumFamilyBlues = c.NumFamilyBlues;
            for (int n = 0; n < c.NumFamilyBlues; n++) p.FamilyBlues[n] = (short)c.FamilyBlues[n];
            p.NumFamilyOtherBlues = c.NumFamilyOtherBlues;
            for (int n = 0; n < c.NumFamilyOtherBlues; n++) p.FamilyOtherBlues[n] = (short)c.FamilyOtherBlues[n];
            p.BlueScale = c.BlueScale;
            p.BlueShift = c.BlueShift;
            p.BlueFuzz = c.BlueFuzz;
            p.StandardWidth = (ushort)c.StandardWidth;
            p.StandardHeight = (ushort)c.StandardHeight;
            p.NumSnapWidths = c.NumSnapWidths;
            for (int n = 0; n < c.NumSnapWidths; n++) p.SnapWidths[n] = (short)c.SnapWidths[n];
            p.NumSnapHeights = c.NumSnapHeights;
            for (int n = 0; n < c.NumSnapHeights; n++) p.SnapHeights[n] = (short)c.SnapHeights[n];
            return p;
        }

        /// <summary>
        /// Loads a bare CFF font program (face index 0).
        /// </summary>
        /// <param name="data">The CFF data (the whole stream).</param>
        /// <param name="error">FtErr.Ok or the FreeType error code.</param>
        /// <returns>The font, or null on error.</returns>
        public static PsCffFont Load(byte[] data, out int error)
        {
            unchecked
            {
                var f = new PsCffFont();
                error = f.LoadInternal(data);
                return error == 0 ? f : null;
            }
        }

        private int LoadInternal(byte[] data)
        {
            unchecked
            {
                if (data == null) return FtErr.Invalid_Argument;
                Data = data;
                _pos = 0;
                uint baseOffset = 0;

                int major, minor, headerSize, absOffsize;
                if (!ReadByte(out major) || !ReadByte(out minor) || !ReadByte(out headerSize) ||
                    !ReadByte(out absOffsize))
                    return PsErr.InvalidStreamOperation;

                if (major != 1 || headerSize < 4 || absOffsize > 4) return FtErr.Unknown_File_Format;

                if (!Seek(_pos + (uint)(headerSize - 4))) return PsErr.InvalidStreamOperation;

                var nameIndex = new CffIndex();
                var fontDictIndex = new CffIndex();
                var stringIndex = new CffIndex();
                var globalSubrsIndex = new CffIndex();
                int error;

                if ((error = IndexInit(nameIndex, false)) != 0) return error;
                if ((error = IndexInit(fontDictIndex, false)) != 0) return error;
                if ((error = IndexInit(stringIndex, true)) != 0) return error;
                if ((error = IndexInit(globalSubrsIndex, true)) != 0) return error;
                int[] strings;
                if ((error = IndexGetPointers(stringIndex, out strings)) != 0) return error;

                error = SubfontLoad(TopFont, fontDictIndex, 0, baseOffset);
                if (error != 0) return error;

                CffDict dict = TopFont.FontDict;

                if (!Seek(baseOffset + dict.CharstringsOffset)) return PsErr.InvalidStreamOperation;

                CharStrings = new CffIndex();
                error = IndexInit(CharStrings, false);
                if (error != 0) return error;

                if (dict.CidRegistry != 0xFFFF)
                {
                    if (!Seek(baseOffset + dict.FdArrayOffset)) return PsErr.InvalidStreamOperation;

                    var fdIndex = new CffIndex();
                    error = IndexInit(fdIndex, false);
                    if (error != 0) return error;

                    if (fdIndex.Count <= MaxCidFonts)
                    {
                        SubFonts = new SubFont[fdIndex.Count];
                        for (int i = 0; i < fdIndex.Count; i++) SubFonts[i] = new SubFont();

                        for (int i = 0; i < fdIndex.Count; i++)
                        {
                            error = SubfontLoad(SubFonts[i], fdIndex, i, baseOffset);
                            if (error != 0) return error;
                        }

                        error = LoadFdSelect(CharStrings.Count, baseOffset + dict.FdSelectOffset);
                        if (error != 0) return error;
                    }
                }

                if (dict.CharstringsOffset == 0) return FtErr.Unknown_File_Format;

                NumGlyphs = CharStrings.Count;

                error = IndexGetPointers(globalSubrsIndex, out GlobalSubrs);
                if (error != 0) return error;
                NumGlobals = globalSubrsIndex.Count;

                IsCidKeyed = dict.CidRegistry != 0xFFFF;

                if (NumGlyphs > 0)
                {
                    error = LoadCharset(baseOffset, dict.CharsetOffset, IsCidKeyed);
                    if (error != 0) return error;
                }

                SetupFace();
                return FtErr.Ok;
            }
        }

        /// <summary>The font matrix, offset and units per em normalization of cff_face_init, and the face metrics.</summary>
        private void SetupFace()
        {
            unchecked
            {
                CffDict dict = TopFont.FontDict;

                if (dict.UnitsPerEm == 0) dict.UnitsPerEm = 1000;

                {
                    int temp = Math.Abs(dict.FontMatrix.Yy);

                    if (temp != 0x10000)
                    {
                        dict.UnitsPerEm = FtCalc.FT_DivFix(dict.UnitsPerEm, temp);

                        dict.FontMatrix.Xx = FtCalc.FT_DivFix(dict.FontMatrix.Xx, temp);
                        dict.FontMatrix.Yx = FtCalc.FT_DivFix(dict.FontMatrix.Yx, temp);
                        dict.FontMatrix.Xy = FtCalc.FT_DivFix(dict.FontMatrix.Xy, temp);
                        dict.FontMatrix.Yy = FtCalc.FT_DivFix(dict.FontMatrix.Yy, temp);
                        dict.FontOffset.X = FtCalc.FT_DivFix(dict.FontOffset.X, temp);
                        dict.FontOffset.Y = FtCalc.FT_DivFix(dict.FontOffset.Y, temp);
                    }

                    dict.FontOffset.X >>= 16;
                    dict.FontOffset.Y >>= 16;
                }

                for (int i = SubFonts.Length; i > 0; i--)
                {
                    CffDict sub = SubFonts[i - 1].FontDict;
                    CffDict top = dict;

                    if (sub.UnitsPerEm != 0)
                    {
                        int scaling;

                        if (top.UnitsPerEm > 1 && sub.UnitsPerEm > 1) scaling = Math.Min(top.UnitsPerEm, sub.UnitsPerEm);
                        else scaling = 1;

                        FtCalc.FT_Matrix_Multiply_Scaled(ref top.FontMatrix, ref sub.FontMatrix, scaling);
                        FtCalc.FT_Vector_Transform_Scaled(ref sub.FontOffset, ref top.FontMatrix, scaling);
                        sub.UnitsPerEm = FtCalc.FT_MulDiv(sub.UnitsPerEm, top.UnitsPerEm, scaling);
                    }
                    else
                    {
                        sub.FontMatrix = top.FontMatrix;
                        sub.FontOffset = top.FontOffset;
                        sub.UnitsPerEm = top.UnitsPerEm;
                    }

                    int temp = Math.Abs(sub.FontMatrix.Yy);

                    if (temp != 0x10000)
                    {
                        sub.UnitsPerEm = FtCalc.FT_DivFix(sub.UnitsPerEm, temp);

                        if ((uint)sub.UnitsPerEm > 100u * 1000u) sub.UnitsPerEm = (sub.UnitsPerEm + 500) / 1000;

                        sub.FontMatrix.Xx = FtCalc.FT_DivFix(sub.FontMatrix.Xx, temp);
                        sub.FontMatrix.Yx = FtCalc.FT_DivFix(sub.FontMatrix.Yx, temp);
                        sub.FontMatrix.Xy = FtCalc.FT_DivFix(sub.FontMatrix.Xy, temp);
                        sub.FontMatrix.Yy = FtCalc.FT_DivFix(sub.FontMatrix.Yy, temp);
                        sub.FontOffset.X = FtCalc.FT_DivFix(sub.FontOffset.X, temp);
                        sub.FontOffset.Y = FtCalc.FT_DivFix(sub.FontOffset.Y, temp);
                    }

                    sub.FontOffset.X >>= 16;
                    sub.FontOffset.Y >>= 16;
                }

                FtFaceInfo info = new FtFaceInfo();
                FaceNumGlyphs = dict.CidRegistry != 0xFFFF ? MaxCid + 1 : CharStrings.Count;

                info.BBox.XMin = dict.FontBBox.XMin >> 16;
                info.BBox.YMin = dict.FontBBox.YMin >> 16;
                info.BBox.XMax = (dict.FontBBox.XMax + 0xFFFF) >> 16;
                info.BBox.YMax = (dict.FontBBox.YMax + 0xFFFF) >> 16;

                info.UnitsPerEM = (ushort)dict.UnitsPerEm;
                info.Ascender = (short)info.BBox.YMax;
                info.Descender = (short)info.BBox.YMin;
                info.Height = (short)((info.UnitsPerEM * 12) / 10);
                if (info.Height < info.Ascender - info.Descender) info.Height = (short)(info.Ascender - info.Descender);
                info.MaxAdvanceWidth = 0;
                FaceInfo = info;
            }
        }
    }
}

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>FreeType error codes not present in FtErr.</summary>
    internal static class PsErr
    {
        public const int InvalidStreamOperation = 0x55;
    }
}
