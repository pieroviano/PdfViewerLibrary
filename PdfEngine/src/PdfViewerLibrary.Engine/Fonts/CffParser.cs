// Ported from pdf.js src/core/cff_parser.js (CFFParser) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>One operator of a parsed DICT with its operands.</summary>
    public sealed class CffDictParsedEntry
    {
        public int Key;
        public double[] Operands;
    }

    /// <summary>Result of <see cref="CFFParser.ParseCharStrings"/>.</summary>
    public sealed class CffCharStringsResult
    {
        public CFFIndex CharStrings;
        public Dictionary<int, double[]> Seacs;
        public List<double> Widths;
    }

    /// <summary>State of the charstring validation of one glyph.</summary>
    public sealed class CffCharStringState
    {
        public int CallDepth;
        public int Tokens;
        public int StackSize;
        public double[] Stack = new double[128];
        public int[] ArgStarts = new int[128];
        public int Hints;
        public bool FirstStackClearing = true;
        public double[] Seac;
        public double? Width;
        public bool HasVStems;
    }

    /// <summary>Parses a CFF font program.</summary>
    public class CFFParser
    {
        // Maximum subroutine call depth of type 2 charstrings. Matches OTS.
        private const int MaxSubrNesting = 10;
        // Per-glyph token limit, including subroutines.
        private const int MaxCharstringTokens = 64 * 1024 * 1024;
        // Type 2 operand stack limit (OTS).
        private const int MaxStackSize = 48;
        // CFF FDSelect uses Card8 indices, so only 256 font DICTs are addressable.
        private const int MaxFdArrayCount = 256;

        private sealed class Cursor
        {
            public int ReadStart;
            public int WritePos;
        }

        private sealed class ValidationCommand
        {
            public string Id;
            public int Min;
            public bool StackClearing;
            public bool ResetStack;
            public bool Stem;
            public bool HasStackDelta;
            public int StackDelta;
            public Action<double[], int> StackFn;
        }

        private static ValidationCommand V(string id, int min, bool stackClearing = false, bool resetStack = false, bool stem = false)
        {
            return new ValidationCommand { Id = id, Min = min, StackClearing = stackClearing, ResetStack = resetStack, Stem = stem };
        }

        private static ValidationCommand D(string id, int min, int delta, Action<double[], int> fn = null)
        {
            return new ValidationCommand { Id = id, Min = min, HasStackDelta = true, StackDelta = delta, StackFn = fn };
        }

        private static readonly ValidationCommand[] CharstringValidationData =
        {
            /*  0 */ null,
            /*  1 */ V("hstem", 2, stackClearing: true, stem: true),
            /*  2 */ null,
            /*  3 */ V("vstem", 2, stackClearing: true, stem: true),
            /*  4 */ V("vmoveto", 1, stackClearing: true),
            /*  5 */ V("rlineto", 2, resetStack: true),
            /*  6 */ V("hlineto", 1, resetStack: true),
            /*  7 */ V("vlineto", 1, resetStack: true),
            /*  8 */ V("rrcurveto", 6, resetStack: true),
            /*  9 */ null,
            /* 10 */ V("callsubr", 1),
            /* 11 */ V("return", 0),
            /* 12 */ null,
            /* 13 */ null,
            /* 14 */ V("endchar", 0, stackClearing: true),
            /* 15 */ null,
            /* 16 */ null,
            /* 17 */ null,
            /* 18 */ V("hstemhm", 2, stackClearing: true, stem: true),
            /* 19 */ V("hintmask", 0, stackClearing: true),
            /* 20 */ V("cntrmask", 0, stackClearing: true),
            /* 21 */ V("rmoveto", 2, stackClearing: true),
            /* 22 */ V("hmoveto", 1, stackClearing: true),
            /* 23 */ V("vstemhm", 2, stackClearing: true, stem: true),
            /* 24 */ V("rcurveline", 8, resetStack: true),
            /* 25 */ V("rlinecurve", 8, resetStack: true),
            /* 26 */ V("vvcurveto", 4, resetStack: true),
            /* 27 */ V("hhcurveto", 4, resetStack: true),
            /* 28 */ null, // shortint
            /* 29 */ V("callgsubr", 1),
            /* 30 */ V("vhcurveto", 4, resetStack: true),
            /* 31 */ V("hvcurveto", 4, resetStack: true),
        };

        private static readonly ValidationCommand[] CharstringValidationData12 =
        {
            null,
            null,
            null,
            D("and", 2, -1),
            D("or", 2, -1),
            D("not", 1, 0),
            null,
            null,
            null,
            D("abs", 1, 0),
            D("add", 2, -1, (stack, index) => { stack[index - 2] = stack[index - 2] + stack[index - 1]; }),
            D("sub", 2, -1, (stack, index) => { stack[index - 2] = stack[index - 2] - stack[index - 1]; }),
            D("div", 2, -1, (stack, index) => { stack[index - 2] = stack[index - 2] / stack[index - 1]; }),
            null,
            D("neg", 1, 0, (stack, index) => { stack[index - 1] = -stack[index - 1]; }),
            D("eq", 2, -1),
            null,
            null,
            D("drop", 1, -1),
            null,
            D("put", 2, -2),
            D("get", 1, 0),
            D("ifelse", 4, -3),
            D("random", 0, 1),
            D("mul", 2, -1, (stack, index) => { stack[index - 2] = stack[index - 2] * stack[index - 1]; }),
            null,
            D("sqrt", 1, 0),
            D("dup", 1, 1),
            D("exch", 2, 0),
            D("index", 2, 0),
            D("roll", 3, -2),
            null,
            null,
            null,
            V("hflex", 7, resetStack: true),
            V("flex", 13, resetStack: true),
            V("hflex1", 9, resetStack: true),
            V("flex1", 11, resetStack: true),
        };

        private static readonly string[] FloatLookup = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "E", "E-", null, "-" };

        private readonly Dictionary<string, CFFPrivateDict> _privateDicts = new Dictionary<string, CFFPrivateDict>();
        private int _privateDataLength;
        private readonly Dictionary<int, CFFIndex> _subrsIndexes = new Dictionary<int, CFFIndex>();

        /// <summary>The font data (shifted when the data has leading garbage before the header).</summary>
        public byte[] Bytes;
        public FontProperties Properties;
        public bool SeacAnalysisEnabled;
        public CFF Cff;

        /// <param name="file">The font stream; the remaining bytes are the font program.</param>
        public CFFParser(BaseStream file, FontProperties properties, bool seacAnalysisEnabled)
            : this(file.GetBytes(), properties, seacAnalysisEnabled)
        {
        }

        public CFFParser(byte[] bytes, FontProperties properties, bool seacAnalysisEnabled)
        {
            Bytes = bytes;
            Properties = properties ?? new FontProperties();
            SeacAnalysisEnabled = seacAnalysisEnabled;
        }

        public sealed class CffParsedHeader
        {
            public CFFHeader Obj;
            public int EndPos;
        }

        public sealed class CffParsedIndex
        {
            public CFFIndex Obj;
            public int EndPos;
        }

        private static bool LooksLikeUnsigned16BitNegative(double coord)
        {
            return coord > 0x7fff && coord <= 0xffff;
        }

        private static double[] NormalizeRect(double[] rect)
        {
            double[] r = (double[])rect.Clone();
            if (rect.Length >= 4)
            {
                if (rect[0] > rect[2])
                {
                    r[0] = rect[2];
                    r[2] = rect[0];
                }
                if (rect[1] > rect[3])
                {
                    r[1] = rect[3];
                    r[3] = rect[1];
                }
            }
            return r;
        }

        private static double[] RecoverSigned16BitBBox(double[] bbox, bool onlyLowerLeft = false)
        {
            var mapped = new double[bbox.Length];
            for (int i = 0; i < bbox.Length; i++)
            {
                double coord = bbox[i];
                mapped[i] = (!onlyLowerLeft || i < 2) && LooksLikeUnsigned16BitNegative(coord) ? coord - 0x10000 : coord;
            }
            return NormalizeRect(mapped);
        }

        private static bool AnyNonZero(double[] a)
        {
            foreach (double c in a)
            {
                if (c != 0) return true;
            }
            return false;
        }

        private static bool ArrayEqual(double[] a, double[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private static double At(double[] a, int i)
        {
            return i < a.Length ? a[i] : double.NaN;
        }

        private static int ToOffset(double d)
        {
            if (double.IsNaN(d)) return 0;
            if (d >= int.MaxValue) return int.MaxValue;
            if (d <= int.MinValue) return int.MinValue;
            return (int)d;
        }

        private int U8(int pos)
        {
            return pos >= 0 && pos < Bytes.Length ? Bytes[pos] : 0;
        }

        private static int Byte(byte[] a, int pos)
        {
            return pos >= 0 && pos < a.Length ? a[pos] : 0;
        }

        private static int ReadInt16(byte[] a, int pos)
        {
            return (short)((Byte(a, pos) << 8) | Byte(a, pos + 1));
        }

        private static int ReadInt32(byte[] a, int pos)
        {
            int v = 0;
            for (int i = 0; i < 4; i++) v = (v << 8) | Byte(a, pos + i);
            return v;
        }

        /// <param name="validate">Check the charstrings, which is useless for a font compiled by PDF.js.</param>
        public CFF Parse(bool validate = true)
        {
            FontProperties properties = Properties;
            var cff = new CFF(Bytes.Length);
            Cff = cff;

            // The first five sections must be in order, all the others are reached via offsets contained in one of the below.
            CffParsedHeader header = ParseHeader();
            CffParsedIndex nameIndex = ParseIndex(header.EndPos);
            CffParsedIndex topDictIndex = ParseIndex(nameIndex.EndPos);
            CffParsedIndex stringIndex = ParseIndex(topDictIndex.EndPos);
            CffParsedIndex globalSubrIndex = ParseIndex(stringIndex.EndPos);

            byte[] topDictRaw = topDictIndex.Obj.Get(0);
            if (topDictRaw == null) throw new FormatError("Invalid CFF Top DICT");
            List<CffDictParsedEntry> topDictParsed = ParseDict(topDictRaw);
            var topDict = (CFFTopDict)CreateDict(new CFFTopDict(cff.Strings), topDictParsed);

            cff.Header = header.Obj;
            cff.Names = ParseNameIndex(nameIndex.Obj);
            cff.Strings = ParseStringIndex(stringIndex.Obj);
            cff.TopDict = topDict;
            cff.GlobalSubrIndex = globalSubrIndex.Obj;

            ParsePrivateDict(cff.TopDict);
            if (cff.TopDict.PrivateDict == null) throw new FormatError("Invalid CFF Private DICT");

            cff.IsCIDFont = topDict.HasName("ROS");

            int charStringOffset = ToOffset(topDict.GetNumber("CharStrings"));
            CFFIndex charStringIndex = ParseIndex(charStringOffset).Obj;

            cff.CharStringCount = charStringIndex.Count;

            double[] fontMatrix = topDict.GetArray("FontMatrix");
            if (fontMatrix != null) properties.FontMatrix = fontMatrix;

            double[] fontBBox = topDict.GetArray("FontBBox");
            double[] descriptorBBox = properties.Bbox != null && AnyNonZero(properties.Bbox) ? RecoverSigned16BitBBox(properties.Bbox) : null;
            bool cffBBoxHasUnsignedLowerLeft = false, cffBBoxHasUnsignedCoords = false;
            if (fontBBox != null)
            {
                for (int i = 0; i < Math.Min(2, fontBBox.Length); i++)
                {
                    if (LooksLikeUnsigned16BitNegative(fontBBox[i])) cffBBoxHasUnsignedLowerLeft = true;
                }
                foreach (double c in fontBBox)
                {
                    if (LooksLikeUnsigned16BitNegative(c)) cffBBoxHasUnsignedCoords = true;
                }
            }
            if (fontBBox != null && !AnyNonZero(fontBBox) && descriptorBBox != null)
            {
                // The CFF FontBBox is empty, hence fall back to the FontDescriptor bbox.
                fontBBox = descriptorBBox;
                topDict.SetByName("FontBBox", fontBBox);
            }
            else if (cffBBoxHasUnsignedCoords)
            {
                double[] recoveredFontBBox = RecoverSigned16BitBBox(fontBBox);
                bool descriptorCorroborates = false;
                if (descriptorBBox != null)
                {
                    bool anyNegative = false, anyUnsigned = false;
                    foreach (double c in properties.Bbox)
                    {
                        if (c < 0) anyNegative = true;
                        if (LooksLikeUnsigned16BitNegative(c)) anyUnsigned = true;
                    }
                    descriptorCorroborates = anyNegative && !anyUnsigned && ArrayEqual(recoveredFontBBox, descriptorBBox);
                }

                if (descriptorCorroborates || cffBBoxHasUnsignedLowerLeft)
                {
                    // Some Ghostscript-generated CFF fonts encode negative lower-left coordinates as unsigned 16-bit
                    // values. Preserve large upper-right coordinates unless the descriptor independently confirms the repair.
                    fontBBox = descriptorCorroborates ? recoveredFontBBox : RecoverSigned16BitBBox(fontBBox, true);
                    topDict.SetByName("FontBBox", fontBBox);
                }
            }
            if (fontBBox != null && AnyNonZero(fontBBox))
            {
                // adjusting ascent/descent
                properties.Ascent = Math.Max(At(fontBBox, 3), At(fontBBox, 1));
                properties.Descent = Math.Min(At(fontBBox, 1), At(fontBBox, 3));
                properties.AscentScaled = true;
            }

            CFFCharset charset;
            CFFEncoding encoding;
            if (cff.IsCIDFont)
            {
                CFFIndex fdArrayIndex = ParseIndex(ToOffset(topDict.GetNumber("FDArray"))).Obj;
                int fdArrayCount = fdArrayIndex.Count;
                if (fdArrayCount > MaxFdArrayCount)
                {
                    PdfLog.Warn("CFFParser.parse: too many FDArray entries (" + fdArrayCount + ").");
                    fdArrayCount = MaxFdArrayCount;
                }
                for (int i = 0; i < fdArrayCount; ++i)
                {
                    byte[] dictRaw = fdArrayIndex.Get(i);
                    var fontDict = (CFFTopDict)CreateDict(new CFFTopDict(cff.Strings), ParseDict(dictRaw));
                    ParsePrivateDict(fontDict);
                    cff.FdArray.Add(fontDict);
                }
                // cid fonts don't have an encoding
                encoding = null;
                charset = ParseCharsets(ToOffset(topDict.GetNumber("charset")), charStringIndex.Count, cff.Strings, true);
                cff.FdSelect = ParseFDSelect(ToOffset(topDict.GetNumber("FDSelect")), charStringIndex.Count);
            }
            else
            {
                charset = ParseCharsets(ToOffset(topDict.GetNumber("charset")), charStringIndex.Count, cff.Strings, false);
                encoding = ParseEncoding(ToOffset(topDict.GetNumber("Encoding")), properties, cff.Strings, charset.GetGlyphNames());
            }

            cff.Charset = charset;
            cff.Encoding = encoding;

            if (!validate)
            {
                cff.CharStrings = charStringIndex;
                return cff;
            }
            CffCharStringsResult charStringsAndSeacs = ParseCharStrings(charStringIndex, topDict.PrivateDict,
                topDict.PrivateDict.SubrsIndex, globalSubrIndex.Obj, cff.FdSelect, cff.FdArray);
            cff.CharStrings = charStringsAndSeacs.CharStrings;
            cff.Seacs = charStringsAndSeacs.Seacs;
            cff.Widths = charStringsAndSeacs.Widths;

            return cff;
        }

        public CffParsedHeader ParseHeader()
        {
            byte[] bytes = Bytes;
            int bytesLength = bytes.Length;
            int offset = 0;

            // Prevent an infinite loop, by checking that the offset is within the bounds of the bytes array.
            // Necessary in empty, or invalid, font files.
            while (offset < bytesLength && bytes[offset] != 1) ++offset;
            if (offset >= bytesLength) throw new FormatError("Invalid CFF header");
            if (offset != 0)
            {
                PdfLog.Information("cff data is shifted");
                var shifted = new byte[bytesLength - offset];
                Buffer.BlockCopy(bytes, offset, shifted, 0, shifted.Length);
                Bytes = shifted;
            }
            int major = U8(0);
            int minor = U8(1);
            int hdrSize = U8(2);
            int offSize = U8(3);
            return new CffParsedHeader { Obj = new CFFHeader(major, minor, hdrSize, offSize), EndPos = hdrSize };
        }

        private static double ParseDictFloat(byte[] dict, ref int pos)
        {
            var str = new StringBuilder();
            const int eof = 15;
            int length = dict.Length;
            while (pos < length)
            {
                int b = dict[pos++];
                int b1 = b >> 4;
                int b2 = b & 15;

                if (b1 == eof) break;
                str.Append(FloatLookup[b1] ?? "null");

                if (b2 == eof) break;
                str.Append(FloatLookup[b2] ?? "null");
            }
            return JsNumber.ParseFloat(str.ToString());
        }

        private static double ParseDictOperand(byte[] dict, ref int pos)
        {
            int value = Byte(dict, pos++);
            if (value == 30) return ParseDictFloat(dict, ref pos);
            if (value == 28)
            {
                double v = ReadInt16(dict, pos);
                pos += 2;
                return v;
            }
            if (value == 29)
            {
                double v = ReadInt32(dict, pos);
                pos += 4;
                return v;
            }
            if (value >= 32 && value <= 246) return value - 139;
            if (value >= 247 && value <= 250) return (value - 247) * 256 + Byte(dict, pos++) + 108;
            if (value >= 251 && value <= 254) return -((value - 251) * 256) - Byte(dict, pos++) - 108;
            PdfLog.Warn("CFFParser.parseDict: \"" + value + "\" is a reserved command.");
            return double.NaN;
        }

        public List<CffDictParsedEntry> ParseDict(byte[] dict)
        {
            var operands = new List<double>();
            var entries = new List<CffDictParsedEntry>();

            int pos = 0;
            int end = dict.Length;
            while (pos < end)
            {
                int b = dict[pos];
                if (b <= 21)
                {
                    if (b == 12) b = (b << 8) | Byte(dict, ++pos);
                    entries.Add(new CffDictParsedEntry { Key = b, Operands = operands.ToArray() });
                    operands = new List<double>();
                    ++pos;
                }
                else
                {
                    operands.Add(ParseDictOperand(dict, ref pos));
                }
            }
            return entries;
        }

        public CffParsedIndex ParseIndex(int pos)
        {
            var cffIndex = new CFFIndex();
            byte[] bytes = Bytes;
            int count = (U8(pos++) << 8) | U8(pos++);
            var offsets = new List<int>();
            int end = pos;

            if (count != 0)
            {
                int offsetSize = U8(pos++);
                if (offsetSize < 1 || offsetSize > 4)
                {
                    throw new FormatError("Invalid CFF INDEX offset size: " + offsetSize.ToString(CultureInfo.InvariantCulture));
                }
                // Offsets are relative to the byte before the object data.
                long startPos = (long)pos + (long)(count + 1) * offsetSize - 1;
                int bytesLength = bytes.Length;
                // Clamp offsets to prevent out-of-bounds or overlapping entries.
                long prevOffset = startPos;

                for (int i = 0, ii = count + 1; i < ii; ++i)
                {
                    int offset = 0;
                    for (int j = 0; j < offsetSize; ++j) offset = (offset << 8) | U8(pos++);
                    prevOffset = Math.Min(Math.Max(startPos + offset, prevOffset), bytesLength);
                    offsets.Add((int)prevOffset);
                }
                end = offsets[count];
            }
            for (int i = 0, ii = offsets.Count - 1; i < ii; ++i)
            {
                int offsetStart = offsets[i];
                int offsetEnd = offsets[i + 1];
                int len = Math.Max(offsetEnd - offsetStart, 0);
                var data = new byte[len];
                if (len > 0) Buffer.BlockCopy(bytes, offsetStart, data, 0, len);
                cffIndex.Add(data);
            }
            return new CffParsedIndex { Obj = cffIndex, EndPos = end };
        }

        public List<string> ParseNameIndex(CFFIndex index)
        {
            var names = new List<string>();
            for (int i = 0, ii = index.Count; i < ii; ++i) names.Add(CoreUtils.BytesToString(index.Get(i)));
            return names;
        }

        public CFFStrings ParseStringIndex(CFFIndex index)
        {
            var strings = new CFFStrings();
            for (int i = 0, ii = index.Count; i < ii; ++i) strings.Add(CoreUtils.BytesToString(index.Get(i)));
            return strings;
        }

        public CFFDict CreateDict(CFFDict cffDict, List<CffDictParsedEntry> dict)
        {
            foreach (CffDictParsedEntry entry in dict) cffDict.SetByKey(entry.Key, entry.Operands);
            return cffDict;
        }

        /// <summary>Validates and repairs one charstring (in place); false when the glyph must be replaced by endchar.</summary>
        public bool ParseCharString(CffCharStringState state, byte[] data, CFFIndex localSubrIndex, CFFIndex globalSubrIndex)
        {
            if (data == null || state.CallDepth > MaxSubrNesting) return false;
            var cursor = new Cursor();
            try
            {
                return ParseCharStringCore(state, data, localSubrIndex, globalSubrIndex, cursor);
            }
            finally
            {
                int readStart = cursor.ReadStart;
                int writePos = cursor.WritePos;
                if (readStart > 0)
                {
                    if (readStart < data.Length) Buffer.BlockCopy(data, readStart, data, writePos, data.Length - readStart);
                    for (int k = Math.Max(data.Length - readStart + writePos, 0); k < data.Length; k++) data[k] = 14;
                }
            }
        }

        private static void RemoveCharStringBytes(Cursor cursor, byte[] data, int start, int end)
        {
            int readStart = cursor.ReadStart;
            if (start > readStart)
            {
                Buffer.BlockCopy(data, readStart, data, cursor.WritePos, start - readStart);
                cursor.WritePos += start - readStart;
            }
            cursor.ReadStart = end;
        }

        private bool ParseCharStringCore(CffCharStringState state, byte[] data, CFFIndex localSubrIndex, CFFIndex globalSubrIndex, Cursor cursor)
        {
            int stackSize = state.StackSize;
            double[] stack = state.Stack;
            int[] argStarts = state.ArgStarts;

            int length = data.Length;

            for (int j = 0; j < length;)
            {
                // Track operand byte offsets, including the following operator.
                // A negative first offset marks operands unsafe to remove.
                argStarts[stackSize] = j;
                int value = data[j++];
                if (++state.Tokens > MaxCharstringTokens || stackSize > MaxStackSize)
                {
                    PdfLog.Warn("Charstring exceeds the execution limits.");
                    return false;
                }
                ValidationCommand validationCommand = null;
                if (value == 12)
                {
                    int q = j < length ? data[j] : -1;
                    j++;
                    if (q == 0)
                    {
                        // The CFF specification state that the 'dotsection' command (12, 0) is deprecated and treated as
                        // a no-op, but all Type2 charstrings processors should support them. Unfortunately the font
                        // sanitizer don't. As a workaround the sequence (12, 0) is replaced by a useless (0, hmoveto).
                        data[j - 2] = 139;
                        data[j - 1] = 22;
                        stackSize = 0;
                    }
                    else if (q > 0 && q < CharstringValidationData12.Length)
                    {
                        validationCommand = CharstringValidationData12[q];
                    }
                }
                else if (value == 28)
                {
                    // number (16 bit)
                    stack[stackSize] = ReadInt16(data, j);
                    j += 2;
                    stackSize++;
                }
                else if (value == 14)
                {
                    if (stackSize >= 4)
                    {
                        stackSize -= 4;
                        if (SeacAnalysisEnabled)
                        {
                            var seac = new double[4];
                            Array.Copy(stack, stackSize, seac, 0, 4);
                            state.Seac = seac;
                            return false;
                        }
                    }
                    validationCommand = CharstringValidationData[value];
                }
                else if (value >= 32 && value <= 246)
                {
                    // number
                    stack[stackSize] = value - 139;
                    stackSize++;
                }
                else if (value >= 247 && value <= 254)
                {
                    // number (+1 bytes)
                    if (j >= length)
                    {
                        stack[stackSize] = double.NaN;
                    }
                    else
                    {
                        stack[stackSize] = value < 251
                            ? ((value - 247) << 8) + data[j] + 108
                            : -((value - 251) << 8) - data[j] - 108;
                    }
                    j++;
                    stackSize++;
                }
                else if (value == 255)
                {
                    // number (32 bit)
                    stack[stackSize] = ReadInt32(data, j) / 65536.0;
                    j += 4;
                    stackSize++;
                }
                else if (value == 19 || value == 20)
                {
                    state.Hints += stackSize >> 1;
                    if (state.Hints == 0)
                    {
                        // Not a valid value (see bug 1529502): just remove it.
                        RemoveCharStringBytes(cursor, data, j - 1, j);
                        continue;
                    }
                    // skipping right amount of hints flag data
                    j += (state.Hints + 7) >> 3;
                    stackSize %= 2;
                    validationCommand = CharstringValidationData[value];
                }
                else if (value == 10 || value == 29)
                {
                    CFFIndex subrsIndex = value == 10 ? localSubrIndex : globalSubrIndex;
                    if (subrsIndex == null)
                    {
                        validationCommand = CharstringValidationData[value];
                        PdfLog.Warn("Missing subrsIndex for " + validationCommand.Id);
                        return false;
                    }
                    int bias = 32768;
                    if (subrsIndex.Count < 1240) bias = 107;
                    else if (subrsIndex.Count < 33900) bias = 1131;
                    double subrNumber = (stackSize > 0 ? stack[stackSize - 1] : double.NaN) + bias;
                    --stackSize;
                    if (subrNumber < 0 || subrNumber >= subrsIndex.Count || double.IsNaN(subrNumber))
                    {
                        validationCommand = CharstringValidationData[value];
                        PdfLog.Warn("Out of bounds subrIndex for " + validationCommand.Id);
                        return false;
                    }
                    state.StackSize = stackSize;
                    state.CallDepth++;
                    byte[] subr = subrNumber == Math.Floor(subrNumber) ? subrsIndex.Get((int)subrNumber) : null;
                    bool valid = ParseCharString(state, subr, localSubrIndex, globalSubrIndex);
                    if (!valid) return false;
                    state.CallDepth--;
                    stackSize = state.StackSize;
                    argStarts[0] = -1;
                    continue;
                }
                else if (value == 11)
                {
                    state.StackSize = stackSize;
                    return true;
                }
                else if (value == 0 && j == data.Length)
                {
                    // Operator 0 is not used according to the current spec and it's the last char and consequently
                    // it's likely a terminator. So just replace it by endchar command to make OTS happy.
                    data[j - 1] = 14;
                    validationCommand = CharstringValidationData[14];
                }
                else if (value == 9)
                {
                    // Not a valid value.
                    RemoveCharStringBytes(cursor, data, j - 1, j);
                    continue;
                }
                else
                {
                    validationCommand = CharstringValidationData[value];
                }
                if (validationCommand != null)
                {
                    if (validationCommand.Stem)
                    {
                        state.Hints += stackSize >> 1;
                        if (value == 3 || value == 23)
                        {
                            // vstem or vstemhm.
                            state.HasVStems = true;
                        }
                        else if (state.HasVStems && (value == 1 || value == 18))
                        {
                            // Some browsers don't draw glyphs that specify vstems before hstems. As a workaround, replace
                            // hstem (1) and hstemhm (18) with a pointless vstem (3) or vstemhm (23).
                            PdfLog.Warn("CFF stem hints are in wrong order");
                            data[j - 1] = (byte)(value == 1 ? 3 : 23);
                        }
                    }
                    if (stackSize < validationCommand.Min)
                    {
                        PdfLog.Warn("Not enough parameters for " + validationCommand.Id + "; actual: " + stackSize + ", expected: " + validationCommand.Min);

                        if (stackSize == 0)
                        {
                            // Just "fix" the outline in replacing command by a endchar: it could lead to wrong rendering
                            // of some glyphs or not. For example, the pdf in #6132 is well-rendered.
                            data[j - 1] = 14;
                            return true;
                        }
                        return false;
                    }
                    if (validationCommand.StackClearing)
                    {
                        // Stem operands come in pairs.
                        int extraArgs = validationCommand.Stem ? stackSize % 2 : stackSize - validationCommand.Min;
                        if (state.FirstStackClearing && extraArgs > 0)
                        {
                            // Use the last extra operand as a width delta from nominalWidthX.
                            state.Width = stack[--extraArgs];
                        }
                        state.FirstStackClearing = false;
                        if (extraArgs > 0 && state.CallDepth == 0 && argStarts[0] >= cursor.ReadStart)
                        {
                            // OTS rejects the repeated rmoveto widths in issue 10175; FreeType ignores them. Preserve
                            // shared subroutines, where an operand may be another glyph's width.
                            RemoveCharStringBytes(cursor, data, argStarts[0], argStarts[extraArgs]);
                        }
                    }
                    if (validationCommand.HasStackDelta)
                    {
                        if (validationCommand.StackFn != null) validationCommand.StackFn(stack, stackSize);
                        stackSize += validationCommand.StackDelta;
                        argStarts[0] = -1;
                    }
                    else if (validationCommand.StackClearing || validationCommand.ResetStack)
                    {
                        stackSize = 0;
                    }
                }
            }
            state.StackSize = stackSize;
            return true;
        }

        public CffCharStringsResult ParseCharStrings(CFFIndex charStrings, CFFPrivateDict privateDict, CFFIndex localSubrIndex = null,
            CFFIndex globalSubrIndex = null, CFFFDSelect fdSelect = null, List<CFFTopDict> fdArray = null)
        {
            var seacs = new Dictionary<int, double[]>();
            var widths = new List<double>();
            int count = charStrings.Count;
            for (int i = 0; i < count; i++)
            {
                byte[] charstring = charStrings.Get(i);
                var state = new CffCharStringState();
                bool valid = true;
                CFFIndex localSubrToUse = null;
                CFFPrivateDict privateDictToUse = privateDict;
                if (fdSelect != null && fdArray != null && fdArray.Count > 0)
                {
                    int fdIndex = fdSelect.GetFDIndex(i);
                    if (fdIndex == -1)
                    {
                        PdfLog.Warn("Glyph index is not in fd select.");
                        valid = false;
                    }
                    if (fdIndex >= fdArray.Count)
                    {
                        PdfLog.Warn("Invalid fd index for glyph index.");
                        valid = false;
                    }
                    if (valid)
                    {
                        privateDictToUse = fdArray[fdIndex].PrivateDict;
                        localSubrToUse = privateDictToUse.SubrsIndex;
                    }
                }
                else if (localSubrIndex != null)
                {
                    localSubrToUse = localSubrIndex;
                }
                valid = valid && ParseCharString(state, charstring, localSubrToUse, globalSubrIndex);
                if (state.Width.HasValue)
                {
                    double nominalWidth = privateDictToUse.GetNumber("nominalWidthX");
                    CffUtil.SetAt(widths, i, nominalWidth + state.Width.Value);
                }
                else
                {
                    double defaultWidth = privateDictToUse.GetNumber("defaultWidthX");
                    CffUtil.SetAt(widths, i, defaultWidth);
                }
                if (state.Seac != null) seacs[i] = state.Seac;
                if (!valid)
                {
                    // resetting invalid charstring to single 'endchar'
                    charStrings.Set(i, new byte[] { 14 });
                }
            }
            return new CffCharStringsResult { CharStrings = charStrings, Seacs = seacs, Widths = widths };
        }

        public void EmptyPrivateDictionary(CFFTopDict parentDict)
        {
            var privateDict = (CFFPrivateDict)CreateDict(new CFFPrivateDict(parentDict.Strings), new List<CffDictParsedEntry>());
            parentDict.SetByKey(18, new double[] { 0, 0 });
            parentDict.PrivateDict = privateDict;
        }

        private void AddPrivateDataLength(int length)
        {
            _privateDataLength += length;
            if (_privateDataLength > Bytes.Length) throw new FormatError("CFF Private DICT data exceeds the font length");
        }

        public void ParsePrivateDict(CFFTopDict parentDict)
        {
            // no private dict, do nothing
            if (!parentDict.HasName("Private"))
            {
                EmptyPrivateDictionary(parentDict);
                return;
            }
            // make sure the params are formatted correctly
            var privateOffset = parentDict.GetByName("Private") as double[];
            if (privateOffset == null || privateOffset.Length != 2)
            {
                parentDict.RemoveByName("Private");
                return;
            }
            double sizeD = privateOffset[0];
            double offsetD = privateOffset[1];
            // remove empty dicts or ones that refer to invalid location
            if (sizeD == 0 || offsetD >= Bytes.Length)
            {
                EmptyPrivateDictionary(parentDict);
                return;
            }
            // The Private DICT extends past the end of the font data, which means the embedded font is truncated;
            // abort so the caller can substitute a system font instead of rendering blank glyphs (issue 7625).
            if (offsetD + sizeD > Bytes.Length) throw new FormatError("CFF Private DICT extends past end of font");

            int size = ToOffset(sizeD);
            int offset = ToOffset(offsetD);
            string cacheKey = offset.ToString(CultureInfo.InvariantCulture) + "_" + size.ToString(CultureInfo.InvariantCulture);
            CFFPrivateDict cachedDict;
            if (_privateDicts.TryGetValue(cacheKey, out cachedDict))
            {
                parentDict.PrivateDict = cachedDict;
                return;
            }

            int privateDictEnd = offset + size;
            byte[] dictData = Subarray(Bytes, offset, privateDictEnd);
            AddPrivateDataLength(dictData.Length);
            List<CffDictParsedEntry> dict = ParseDict(dictData);
            var privateDict = (CFFPrivateDict)CreateDict(new CFFPrivateDict(parentDict.Strings), dict);
            parentDict.PrivateDict = privateDict;
            _privateDicts[cacheKey] = privateDict;

            double blueScale = privateDict.GetNumber("BlueScale");
            double blueShift = privateDict.GetNumber("BlueShift");
            double blueFuzz = privateDict.GetNumber("BlueFuzz");
            double expansionFactor = privateDict.GetNumber("ExpansionFactor");
            if (blueScale == 0 && blueShift == 0 && blueFuzz == 0 && expansionFactor == 0)
            {
                // Ghostscript can fail to initialize Private DICT defaults before writing them, which leaves omitted
                // blue zone values as explicit zeroes. This has been seen in FDArray entries.
                privateDict.SetByName("BlueScale", CffUtil.DefaultBlueScale);
                privateDict.SetByName("BlueShift", CffUtil.DefaultBlueShift);
                privateDict.SetByName("BlueFuzz", CffUtil.DefaultBlueFuzz);
            }

            if (expansionFactor == 0)
            {
                // Firefox doesn't render correctly such a font on Windows (see issue 15289), hence we just reset it to
                // its default value.
                privateDict.SetByName("ExpansionFactor", CffUtil.DefaultExpansionFactor);
            }
            if (blueScale > 0)
            {
                // Adobe's font validator (AFDKO) flags BlueScale as out-of-range when `BlueScale * maxZoneHeight` is
                // below 0.5 or above 1. The lower clamp is only applied when it does not exceed the default BlueScale
                // (fonts with small zones and a near-default BlueScale render as intended); the upper clamp matches
                // what FreeType already enforces.
                double maxZoneHeight = 0;
                foreach (string zoneName in new[] { "BlueValues", "OtherBlues" })
                {
                    double[] zones = privateDict.GetArray(zoneName);
                    if (zones == null) continue;
                    // BlueValues/OtherBlues are stored as deltas where the odd-indexed entries are the heights of each zone.
                    for (int i = 1; i < zones.Length; i += 2)
                    {
                        if (zones[i] > maxZoneHeight) maxZoneHeight = zones[i];
                    }
                }
                if (maxZoneHeight > 0)
                {
                    // Round the bound in order to avoid too long operand (issue 21466).
                    const double precision = 1e5;
                    double lowerBound = 0.5 / maxZoneHeight;
                    double minBlueScale = lowerBound <= CffUtil.DefaultBlueScale
                        ? Math.Ceiling(lowerBound * precision) / precision
                        : double.NegativeInfinity;
                    double maxBlueScale = Math.Floor(precision / maxZoneHeight) / precision;
                    double clamped = Math.Min(Math.Max(blueScale, minBlueScale), maxBlueScale);
                    if (clamped != blueScale) privateDict.SetByName("BlueScale", clamped);
                }
            }

            // Parse the Subrs index also since it's relative to the private dict.
            object subrsOffsetValue = privateDict.GetByName("Subrs");
            if (!(subrsOffsetValue is double) || (double)subrsOffsetValue == 0) return;
            double relativeOffsetD = offset + (double)subrsOffsetValue;
            // Validate the offset.
            if (relativeOffsetD >= Bytes.Length)
            {
                EmptyPrivateDictionary(parentDict);
                _privateDicts[cacheKey] = parentDict.PrivateDict;
                return;
            }
            int relativeOffset = ToOffset(relativeOffsetD);
            CFFIndex subrs;
            if (!_subrsIndexes.TryGetValue(relativeOffset, out subrs))
            {
                CffParsedIndex parsed = ParseIndex(relativeOffset);
                AddPrivateDataLength(Math.Max(parsed.EndPos - relativeOffset, parsed.Obj.Count));
                subrs = parsed.Obj;
                _subrsIndexes[relativeOffset] = subrs;
            }
            privateDict.SubrsIndex = subrs;
        }

        /// <summary>JS <c>Uint8Array.prototype.subarray</c> semantics (negative indexes count from the end), as a copy.</summary>
        private static byte[] Subarray(byte[] bytes, int start, int end)
        {
            int len = bytes.Length;
            int s = start < 0 ? Math.Max(len + start, 0) : Math.Min(start, len);
            int e = end < 0 ? Math.Max(len + end, 0) : Math.Min(end, len);
            int n = Math.Max(e - s, 0);
            var result = new byte[n];
            if (n > 0) Buffer.BlockCopy(bytes, s, result, 0, n);
            return result;
        }

        private static List<object> PredefinedCharset(string[] names)
        {
            var list = new List<object>(names.Length);
            foreach (string n in names) list.Add(n);
            return list;
        }

        public CFFCharset ParseCharsets(int pos, int length, CFFStrings strings, bool cid)
        {
            if (pos == 0) return new CFFCharset(true, CFFCharsetPredefinedTypes.ISO_ADOBE, PredefinedCharset(CffTables.ISOAdobeCharset));
            if (pos == 1) return new CFFCharset(true, CFFCharsetPredefinedTypes.EXPERT, PredefinedCharset(CffTables.ExpertCharset));
            if (pos == 2) return new CFFCharset(true, CFFCharsetPredefinedTypes.EXPERT_SUBSET, PredefinedCharset(CffTables.ExpertSubsetCharset));

            byte[] bytes = Bytes;
            int format = pos >= 0 && pos < bytes.Length ? bytes[pos] : -1;
            pos++;
            var charset = new List<object>();
            charset.Add(cid ? (object)0 : ".notdef");
            int id, count, i;

            // subtract 1 for the .notdef glyph
            length -= 1;

            switch (format)
            {
                case 0:
                    for (i = 0; i < length; i++)
                    {
                        id = (U8(pos++) << 8) | U8(pos++);
                        charset.Add(cid ? (object)id : strings.Get(id));
                    }
                    break;
                case 1:
                    while (charset.Count <= length)
                    {
                        if (pos + 3 > bytes.Length)
                        {
                            PdfLog.Warn("parseCharsets: Truncated charset.");
                            break;
                        }
                        id = (U8(pos++) << 8) | U8(pos++);
                        count = U8(pos++);
                        for (i = 0; i <= count; i++)
                        {
                            charset.Add(cid ? (object)id : strings.Get(id));
                            id++;
                        }
                    }
                    break;
                case 2:
                    while (charset.Count <= length)
                    {
                        id = (U8(pos++) << 8) | U8(pos++);
                        count = (U8(pos++) << 8) | U8(pos++);
                        for (i = 0; i <= count; i++)
                        {
                            charset.Add(cid ? (object)id : strings.Get(id));
                            id++;
                        }
                    }
                    break;
                default:
                    throw new FormatError("Unknown charset format");
            }

            return new CFFCharset(false, format, charset);
        }

        public CFFEncoding ParseEncoding(int pos, FontProperties properties, CFFStrings strings, IList<string> charset)
        {
            var encoding = new Dictionary<int, int>();
            byte[] bytes = Bytes;
            bool predefined = false;
            int format;
            byte[] raw = null;

            if (pos == 0 || pos == 1)
            {
                predefined = true;
                format = pos;
                string[] baseEncoding = pos != 0 ? CffTables.ExpertEncoding : CffTables.StandardEncoding;
                for (int i = 0, ii = charset.Count; i < ii; i++)
                {
                    int index = Array.IndexOf(baseEncoding, charset[i]);
                    if (index != -1) encoding[index] = i;
                }
            }
            else
            {
                int dataStart = pos;
                format = U8(pos++);
                switch (format & 0x7f)
                {
                    case 0:
                        int glyphsCount = U8(pos++);
                        for (int i = 1; i <= glyphsCount; i++)
                        {
                            int p = pos++;
                            if (p < bytes.Length) encoding[bytes[p]] = i;
                        }
                        break;

                    case 1:
                        int rangesCount = U8(pos++);
                        int gid = 1;
                        for (int i = 0; i < rangesCount; i++)
                        {
                            int start = U8(pos++);
                            int left = U8(pos++);
                            for (int j = start; j <= start + left; j++) encoding[j] = gid++;
                        }
                        break;

                    default:
                        throw new FormatError("Unknown encoding format: " + format + " in CFF");
                }
                int dataEnd = pos;
                if ((format & 0x80) != 0)
                {
                    // hasSupplement
                    // The font sanitizer does not support CFF encoding with a supplement, since the encoding is not
                    // really used to map between gid to glyph, let's overwrite what is declared in the top dictionary
                    // to let the sanitizer think the font use StandardEncoding, that's a lie but that's ok.
                    if (dataStart >= 0 && dataStart < bytes.Length) bytes[dataStart] &= 0x7f;
                    int supplementsCount = U8(pos++);
                    for (int i = 0; i < supplementsCount; i++)
                    {
                        int code = U8(pos++);
                        int sid = (U8(pos++) << 8) + (U8(pos++) & 0xff);
                        encoding[code] = charset == null ? -1 : charset.IndexOf(strings.Get(sid));
                    }
                }
                raw = Subarray(bytes, dataStart, dataEnd);
            }
            format &= 0x7f;
            return new CFFEncoding(predefined, format, encoding, raw);
        }

        public CFFFDSelect ParseFDSelect(int pos, int length)
        {
            byte[] bytes = Bytes;
            int format = pos >= 0 && pos < bytes.Length ? bytes[pos] : -1;
            pos++;
            var fdSelect = new List<int>();
            int i;

            switch (format)
            {
                case 0:
                    for (i = 0; i < length; ++i) fdSelect.Add(U8(pos++));
                    break;
                case 3:
                    int rangesCount = (U8(pos++) << 8) | U8(pos++);
                    for (i = 0; i < rangesCount; ++i)
                    {
                        int first = (U8(pos++) << 8) | U8(pos++);
                        if (i == 0 && first != 0)
                        {
                            PdfLog.Warn("parseFDSelect: The first range must have a first GID of 0 -- trying to recover.");
                            first = 0;
                        }
                        int fdIndex = U8(pos++);
                        int next = (U8(pos) << 8) | U8(pos + 1);
                        // Reject ranges that would expand FDSelect past the glyph count.
                        if (next - first > length - fdSelect.Count) throw new FormatError("parseFDSelect: Invalid font data.");
                        for (int j = first; j < next; ++j) fdSelect.Add(fdIndex);
                    }
                    // Advance past the sentinel(next).
                    pos += 2;
                    break;
                default:
                    throw new FormatError("parseFDSelect: Unknown format \"" + format + "\".");
            }
            if (fdSelect.Count != length) throw new FormatError("parseFDSelect: Invalid font data.");

            return new CFFFDSelect(format, fdSelect);
        }
    }
}
