// Ported from FreeType 2.4.3 src/type1/t1load.c (T1_Open_Face, parse_dict, parse_private, parse_font_matrix,
// parse_encoding, parse_subrs, parse_charstrings), src/type1/t1parse.c (T1_New_Parser, T1_Get_Private_Dict),
// src/type1/t1tokens.h (the field table) and src/type1/t1objs.c (T1_Face_Init: units and bbox)
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Loads the parts of a Type 1 font program that the glyph loader and the hinter need: the decrypted Subrs and
// CharStrings, the glyph names, the FontMatrix and FontBBox and the Private dictionary hinting values. The engine's own
// Type1Parser is not used for this on purpose: it converts the charstrings to Type 2, drops the blue values and keeps the
// numbers as doubles, whereas the hinter must see FreeType's integer view of the font program.
//
// Left out: multiple master support (BlendDesignPositions/BlendDesignMap/BlendAxisTypes/WeightVector/BuildCharArray are
// skipped like any unknown keyword; MM-only othersubrs then raise a syntax error in the decoder), the font info strings
// (FamilyName, Weight...: only parsed for their token), the encoding tables (the Encoding array is consumed but not
// stored), AFM attachment, incremental loading and PFB data after the first ASCII segment other than the private dict.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    /// <summary>The Type 1 font data used by the glyph loader (the T1_FontRec / T1_FaceRec parts of FreeType).</summary>
    public sealed class PsType1Font
    {
        internal byte[][] Subrs = new byte[0][];
        internal int NumSubrs;
        internal byte[][] CharStrings = new byte[0][];
        internal string[] GlyphNames = new string[0];
        internal int LenIV = 4;

        /// <summary>The number of glyphs (T1_FontRec.num_glyphs).</summary>
        public int NumGlyphs;
        public PsPrivate Private = new PsPrivate();
        public FtMatrix FontMatrix = new FtMatrix(0x10000, 0, 0, 0x10000);
        public FtVector FontOffset;
        /// <summary>root->units_per_EM (1000 unless the FontMatrix says otherwise).</summary>
        public int UnitsPerEM;
        /// <summary>The FontBBox rounded to 16.16 integers (as T1_FontRec.font_bbox).</summary>
        public FtBBox FontBBox;

        /// <summary>The face bbox, ascender, descender, height, max advance (T1_Face_Init).</summary>
        public FtFaceInfo FaceInfo;

        public string GetGlyphName(int glyphIndex)
        {
            return glyphIndex >= 0 && glyphIndex < NumGlyphs ? GlyphNames[glyphIndex] : null;
        }

        /// <summary>The glyph index of a glyph name, or -1.</summary>
        public int GetGlyphIndex(string name)
        {
            for (int i = 0; i < NumGlyphs; i++)
                if (GlyphNames[i] == name) return i;
            return -1;
        }

        // ---- loader ----

        private const int DictFontDict = 1;
        private const int DictPrivate = 2;
        private const int KeywordPrivate = 1;
        private const int KeywordFontDirAfterPrivate = 2;
        private const int TableExtend = 5;

        private enum FieldType
        {
            Bool, Fixed, Fixed1000, Integer, String, Key, BBox, Table, Callback,
        }

        private sealed class Field
        {
            public string Ident;
            public FieldType Type;
            public int Dict;
            public int ArrayMax;
            public int Id;
        }

        private const int IdFontMatrix = 1, IdEncoding = 2, IdSubrs = 3, IdCharStrings = 4, IdPrivate = 5, IdLenIV = 6,
            IdBlueScale = 7, IdBlueShift = 8, IdBlueFuzz = 9, IdBlueValues = 10, IdOtherBlues = 11, IdFamilyBlues = 12,
            IdFamilyOtherBlues = 13, IdStdHW = 14, IdStdVW = 15, IdStemSnapH = 16, IdStemSnapV = 17, IdFontBBox = 18;

        private static readonly Field[] Keywords = BuildKeywords();

        private static Field[] BuildKeywords()
        {
            var l = new List<Field>();
            Action<string, FieldType, int, int, int> add = delegate (string n, FieldType t, int dict, int max, int id)
            {
                l.Add(new Field { Ident = n, Type = t, Dict = dict, ArrayMax = max, Id = id });
            };
            add("version", FieldType.String, DictFontDict, 0, 0);
            add("Notice", FieldType.String, DictFontDict, 0, 0);
            add("FullName", FieldType.String, DictFontDict, 0, 0);
            add("FamilyName", FieldType.String, DictFontDict, 0, 0);
            add("Weight", FieldType.String, DictFontDict, 0, 0);
            add("ItalicAngle", FieldType.Integer, DictFontDict, 0, 0);
            add("isFixedPitch", FieldType.Bool, DictFontDict, 0, 0);
            add("UnderlinePosition", FieldType.Integer, DictFontDict, 0, 0);
            add("UnderlineThickness", FieldType.Integer, DictFontDict, 0, 0);
            add("FSType", FieldType.Integer, DictFontDict, 0, 0);
            add("UniqueID", FieldType.Integer, DictFontDict | DictPrivate, 0, 0);
            add("lenIV", FieldType.Integer, DictPrivate, 0, IdLenIV);
            add("LanguageGroup", FieldType.Integer, DictPrivate, 0, 0);
            add("password", FieldType.Integer, DictPrivate, 0, 0);
            add("BlueScale", FieldType.Fixed1000, DictPrivate, 0, IdBlueScale);
            add("BlueShift", FieldType.Integer, DictPrivate, 0, IdBlueShift);
            add("BlueFuzz", FieldType.Integer, DictPrivate, 0, IdBlueFuzz);
            add("BlueValues", FieldType.Table, DictPrivate, 14, IdBlueValues);
            add("OtherBlues", FieldType.Table, DictPrivate, 10, IdOtherBlues);
            add("FamilyBlues", FieldType.Table, DictPrivate, 14, IdFamilyBlues);
            add("FamilyOtherBlues", FieldType.Table, DictPrivate, 10, IdFamilyOtherBlues);
            add("StdHW", FieldType.Table, DictPrivate, 1, IdStdHW);
            add("StdVW", FieldType.Table, DictPrivate, 1, IdStdVW);
            add("MinFeature", FieldType.Table, DictPrivate, 2, 0);
            add("StemSnapH", FieldType.Table, DictPrivate, 12, IdStemSnapH);
            add("StemSnapV", FieldType.Table, DictPrivate, 12, IdStemSnapV);
            add("ExpansionFactor", FieldType.Fixed, DictPrivate, 0, 0);
            add("ForceBold", FieldType.Bool, DictPrivate, 0, 0);
            add("FontName", FieldType.Key, DictFontDict, 0, 0);
            add("PaintType", FieldType.Integer, DictFontDict, 0, 0);
            add("FontType", FieldType.Integer, DictFontDict, 0, 0);
            add("StrokeWidth", FieldType.Fixed, DictFontDict, 0, 0);
            add("FontBBox", FieldType.BBox, DictFontDict, 0, IdFontBBox);
            add("FontMatrix", FieldType.Callback, DictFontDict, 0, IdFontMatrix);
            add("Encoding", FieldType.Callback, DictFontDict, 0, IdEncoding);
            add("Subrs", FieldType.Callback, DictPrivate, 0, IdSubrs);
            add("CharStrings", FieldType.Callback, DictPrivate, 0, IdCharStrings);
            add("Private", FieldType.Callback, DictFontDict, 0, IdPrivate);
            return l.ToArray();
        }

        private sealed class Table
        {
            public byte[][] Elements;
            public int MaxElems;

            public Table(int max)
            {
                MaxElems = max;
                Elements = new byte[max][];
            }

            public int Add(int idx, byte[] src, int offset, int length)
            {
                if (idx < 0 || idx >= MaxElems) return FtErr.Invalid_Argument;
                if (length < 0) return FtErr.Invalid_Argument;
                var copy = new byte[length];
                Array.Copy(src, offset, copy, 0, length);
                Elements[idx] = copy;
                return FtErr.Ok;
            }
        }

        private sealed class Loader
        {
            public PsParser Parser;
            public PsType1Font Font;
            public int NumGlyphs;
            public int NumSubrs;
            public int KeywordsEncountered;
            public Table Subrs;
            public Table CharStrings;
            public string[] GlyphNamesTable;
            public int EncodingCount;
        }

        private PsType1Font()
        {
        }

        private static int ReadBinaryData(PsParser parser, out int size, out int baseOffset)
        {
            size = 0;
            baseOffset = 0;
            parser.SkipSpacesP();
            int cur = parser.Cursor;
            int limit = parser.Limit;
            if (cur < limit && PsChars.IsDigit(parser.Base[cur]))
            {
                size = parser.ToInt();
                parser.SkipPsToken();
                baseOffset = parser.Cursor + 1;
                parser.Cursor += size + 1;
                return parser.Error == 0 ? 1 : 0;
            }

            parser.Error = FtErr.Invalid_File_Format;
            return 0;
        }

        private static void ParseFontMatrix(PsType1Font font, PsParser parser)
        {
            unchecked
            {
                var temp = new int[6];
                int result = parser.ToFixedArrayP(6, temp, 3);
                if (result < 0)
                {
                    parser.Error = FtErr.Invalid_File_Format;
                    return;
                }

                int tempScale = temp[3] < 0 ? -temp[3] : temp[3];

                if (tempScale == 0)
                {
                    parser.Error = FtErr.Invalid_File_Format;
                    return;
                }

                font.UnitsPerEM = (ushort)(FtCalc.FT_DivFix(1000 * 0x10000, tempScale) >> 16);

                if (tempScale != 0x10000)
                {
                    temp[0] = FtCalc.FT_DivFix(temp[0], tempScale);
                    temp[1] = FtCalc.FT_DivFix(temp[1], tempScale);
                    temp[2] = FtCalc.FT_DivFix(temp[2], tempScale);
                    temp[4] = FtCalc.FT_DivFix(temp[4], tempScale);
                    temp[5] = FtCalc.FT_DivFix(temp[5], tempScale);
                    temp[3] = 0x10000;
                }

                font.FontMatrix.Xx = temp[0];
                font.FontMatrix.Yx = temp[1];
                font.FontMatrix.Xy = temp[2];
                font.FontMatrix.Yy = temp[3];

                font.FontOffset.X = temp[4] >> 16;
                font.FontOffset.Y = temp[5] >> 16;
            }
        }

        private static void ParseEncoding(PsParser parser, Loader loader)
        {
            // Consumes the Encoding like parse_encoding; the tables themselves are not kept.
            byte[] d = parser.Base;
            int limit = parser.Limit;

            parser.SkipSpacesP();
            int cur = parser.Cursor;

            if (cur >= limit)
            {
                parser.Error = FtErr.Invalid_File_Format;
                return;
            }

            if (PsChars.IsDigit(d[cur]) || d[cur] == '[')
            {
                int count, n;
                bool onlyImmediates = false;

                if (d[cur] == '[')
                {
                    count = 256;
                    onlyImmediates = true;
                    parser.Cursor++;
                }
                else
                {
                    count = parser.ToInt();
                }

                parser.SkipSpacesP();

                if (parser.Cursor >= limit) return;

                loader.EncodingCount = count;

                n = 0;

                parser.SkipSpacesP();

                while (parser.Cursor < limit)
                {
                    cur = parser.Cursor;

                    if (d[cur] == 'd' && cur + 3 < limit)
                    {
                        if (d[cur + 1] == 'e' && d[cur + 2] == 'f' && PsChars.IsDelim(d[cur + 3]))
                        {
                            cur += 3;
                            break;
                        }
                    }

                    if (d[cur] == ']')
                    {
                        cur++;
                        break;
                    }

                    if (PsChars.IsDigit(d[cur]) || onlyImmediates)
                    {
                        int charcode;

                        if (onlyImmediates)
                        {
                            charcode = n;
                        }
                        else
                        {
                            charcode = parser.ToInt();
                            parser.SkipSpacesP();
                        }

                        cur = parser.Cursor;

                        if (cur < limit && d[cur] == '/' && cur + 2 < limit && n < count)
                        {
                            cur++;
                            parser.Cursor = cur;
                            parser.SkipPsToken();
                            if (parser.Error != 0) return;

                            // T1_Add_Table( char_table, charcode, ...) fails for an out-of-range code.
                            if (charcode < 0 || charcode >= count)
                            {
                                parser.Error = FtErr.Invalid_Argument;
                                return;
                            }
                            n++;
                        }
                        else if (onlyImmediates)
                        {
                            parser.Error = FtErr.Unknown_File_Format;
                            return;
                        }
                    }
                    else
                    {
                        parser.SkipPsToken();
                        if (parser.Error != 0) return;
                    }

                    parser.SkipSpacesP();
                }

                parser.Cursor = cur;
            }
            else
            {
                // StandardEncoding / ExpertEncoding / ISOLatin1Encoding, or an error that parse_dict ignores.
                string s = Ascii(d, cur, Math.Min(limit - cur, 17));
                bool known = (cur + 17 < limit && s.StartsWith("StandardEncoding", StringComparison.Ordinal)) ||
                    (cur + 15 < limit && s.StartsWith("ExpertEncoding", StringComparison.Ordinal)) ||
                    (cur + 18 < limit && Ascii(d, cur, Math.Min(limit - cur, 18)).StartsWith("ISOLatin1Encoding", StringComparison.Ordinal));
                if (!known) parser.Error = FtErr.Ignore;
            }
        }

        private static string Ascii(byte[] d, int start, int len)
        {
            var c = new char[len];
            for (int i = 0; i < len; i++) c[i] = (char)d[start + i];
            return new string(c);
        }

        private static bool StrNCmp(byte[] d, int pos, int limit, string s)
        {
            if (pos + s.Length > limit) return false;
            for (int i = 0; i < s.Length; i++)
                if (d[pos + i] != s[i]) return false;
            return true;
        }

        private static void ParseSubrs(PsType1Font font, Loader loader)
        {
            PsParser parser = loader.Parser;
            byte[] d = parser.Base;
            int numSubrs;

            parser.SkipSpacesP();

            if (parser.Cursor < parser.Limit && d[parser.Cursor] == '[')
            {
                parser.SkipPsToken();
                parser.SkipSpacesP();
                if (parser.Cursor >= parser.Limit || d[parser.Cursor] != ']') parser.Error = FtErr.Invalid_File_Format;
                return;
            }

            numSubrs = parser.ToInt();
            parser.SkipPsToken();
            if (parser.Error != 0) return;
            parser.SkipSpacesP();

            if (loader.NumSubrs == 0)
            {
                if (numSubrs < 0) { parser.Error = FtErr.Invalid_Argument; return; }
                loader.Subrs = new Table(numSubrs);
            }

            for (;;)
            {
                int idx, size, baseOff;

                if (!StrNCmp(d, parser.Cursor, parser.Limit, "dup")) break;

                parser.SkipPsToken();
                idx = parser.ToInt();

                if (ReadBinaryData(parser, out size, out baseOff) == 0) return;

                parser.SkipPsToken();
                if (parser.Error != 0) return;

                parser.SkipSpacesP();

                if (StrNCmp(d, parser.Cursor, parser.Limit, "put"))
                {
                    parser.SkipPsToken();
                    parser.SkipSpacesP();
                }

                if (loader.NumSubrs != 0) continue;

                int error;
                if (loader.Font.Private_LenIV() >= 0)
                {
                    if (size < loader.Font.LenIV)
                    {
                        parser.Error = FtErr.Invalid_File_Format;
                        return;
                    }

                    if (baseOff + size > parser.Limit) size = Math.Max(0, parser.Limit - baseOff);
                    var temp = new byte[size];
                    Array.Copy(d, baseOff, temp, 0, size);
                    DecryptCharString(temp);
                    size -= loader.Font.LenIV;
                    error = loader.Subrs.Add(idx, temp, loader.Font.LenIV, size);
                }
                else
                {
                    if (baseOff + size > parser.Limit) size = Math.Max(0, parser.Limit - baseOff);
                    error = loader.Subrs.Add(idx, d, baseOff, size);
                }

                if (error != 0)
                {
                    parser.Error = error;
                    return;
                }
            }

            if (loader.NumSubrs == 0) loader.NumSubrs = numSubrs;
        }

        private int Private_LenIV()
        {
            return LenIV;
        }

        private static void DecryptCharString(byte[] buffer)
        {
            PsParser.EexecDecode(buffer, 0, buffer.Length, 4330);
        }

        private static void ParseCharStrings(PsType1Font font, Loader loader)
        {
            PsParser parser = loader.Parser;
            byte[] d = parser.Base;
            int limit = parser.Limit;
            int numGlyphs;
            uint notdefIndex = 0;
            bool notdefFound = false;
            int error;

            numGlyphs = parser.ToInt();
            if (numGlyphs == 0 || parser.Error != 0) return;

            Table codeTable = null;
            string[] nameTable = null;

            if (loader.NumGlyphs == 0)
            {
                if (numGlyphs < 0 || numGlyphs > 0x1000000) { parser.Error = FtErr.Invalid_Argument; return; }
                loader.CharStrings = new Table(numGlyphs + 1 + TableExtend);
                loader.GlyphNamesTable = new string[numGlyphs + 1 + TableExtend];
            }
            codeTable = loader.CharStrings;
            nameTable = loader.GlyphNamesTable;
            int maxElems = nameTable != null ? nameTable.Length : 0;

            int n = 0;
            for (;;)
            {
                int size, baseOff;

                parser.SkipSpacesP();
                int cur = parser.Cursor;
                if (cur >= limit) break;

                if (cur + 3 < limit && PsChars.IsDelim(d[cur + 3]))
                {
                    if (d[cur] == 'd' && d[cur + 1] == 'e' && d[cur + 2] == 'f')
                    {
                        if (n != 0) break;
                    }

                    if (d[cur] == 'e' && d[cur + 1] == 'n' && d[cur + 2] == 'd') break;
                }

                parser.SkipPsToken();
                if (parser.Error != 0) return;

                if (d[cur] == '/')
                {
                    int len;

                    if (cur + 1 >= limit)
                    {
                        parser.Error = FtErr.Invalid_File_Format;
                        return;
                    }

                    cur++;
                    len = parser.Cursor - cur;

                    if (ReadBinaryData(parser, out size, out baseOff) == 0) return;

                    if (loader.NumGlyphs != 0) continue;

                    if (n < 0 || n >= maxElems)
                    {
                        parser.Error = FtErr.Invalid_Argument;
                        return;
                    }

                    string name = Ascii(d, cur, len);
                    nameTable[n] = name;

                    if (d[cur] == '.' && name == ".notdef")
                    {
                        notdefIndex = (uint)n;
                        notdefFound = true;
                    }

                    if (baseOff + size > limit) size = Math.Max(0, limit - baseOff);

                    if (loader.Font.LenIV >= 0 && n < numGlyphs + TableExtend)
                    {
                        if (size <= loader.Font.LenIV)
                        {
                            parser.Error = FtErr.Invalid_File_Format;
                            return;
                        }

                        var temp = new byte[size];
                        Array.Copy(d, baseOff, temp, 0, size);
                        DecryptCharString(temp);
                        size -= loader.Font.LenIV;
                        error = codeTable.Add(n, temp, loader.Font.LenIV, size);
                    }
                    else
                    {
                        error = codeTable.Add(n, d, baseOff, size);
                    }

                    if (error != 0)
                    {
                        parser.Error = error;
                        return;
                    }

                    n++;
                }
            }

            loader.NumGlyphs = n;

            if (notdefFound && nameTable[0] != ".notdef")
            {
                string swapName0 = nameTable[0];
                byte[] swapCode0 = codeTable.Elements[0];
                string swapName1 = nameTable[notdefIndex];
                byte[] swapCode1 = codeTable.Elements[notdefIndex];

                nameTable[notdefIndex] = swapName0;
                codeTable.Elements[notdefIndex] = swapCode0;
                nameTable[0] = swapName1;
                codeTable.Elements[0] = swapCode1;
            }
            else if (!notdefFound)
            {
                byte[] notdefGlyph = { 0x8B, 0xF7, 0xE1, 0x0D, 0x0E };
                string swapName = nameTable[0];
                byte[] swapCode = codeTable.Elements[0];

                nameTable[0] = ".notdef";
                codeTable.Elements[0] = (byte[])notdefGlyph.Clone();

                if (n >= maxElems)
                {
                    parser.Error = FtErr.Invalid_Argument;
                    return;
                }
                nameTable[n] = swapName;
                codeTable.Elements[n] = swapCode;

                loader.NumGlyphs += 1;
            }
        }

        private static void LoadKeyword(PsType1Font font, Loader loader, Field field)
        {
            PsParser parser = loader.Parser;
            byte[] d = parser.Base;
            PsPrivate priv = font.Private;

            if (field.Type == FieldType.Callback)
            {
                switch (field.Id)
                {
                    case IdFontMatrix: ParseFontMatrix(font, parser); break;
                    case IdEncoding: ParseEncoding(parser, loader); break;
                    case IdSubrs: ParseSubrs(font, loader); break;
                    case IdCharStrings: ParseCharStrings(font, loader); break;
                    case IdPrivate: loader.KeywordsEncountered |= KeywordPrivate; break;
                }
                return;
            }

            if (field.Type == FieldType.Table)
            {
                // ps_parser_load_field_table
                var elements = new PsToken[32];
                int numElements = parser.ToTokenArray(elements, 32);
                if (numElements < 0)
                {
                    parser.Error = FtErr.Ignore;
                    return;
                }

                if (numElements > field.ArrayMax) numElements = field.ArrayMax;

                int count = numElements;
                var vals = new short[Math.Max(numElements, 1)];
                for (int i = 0; i < numElements; i++)
                {
                    PsToken t = elements[i];
                    int c = t.Start;
                    // ps_parser_load_field with an INTEGER field on the single-token range
                    var sub = new PsParser(d, t.Start, t.Limit);
                    PsToken tok = sub.ToToken();
                    if (tok.Type == PsTokenType.None || tok.Type == PsTokenType.Array) continue;
                    c = tok.Start;
                    PsParser.SkipSpacesAt(d, ref c, tok.Limit);
                    vals[i] = (short)PsParser.ConvToInt(d, ref c, tok.Limit);
                }

                switch (field.Id)
                {
                    case IdBlueValues: Copy(vals, priv.BlueValues, numElements); priv.NumBlueValues = count; break;
                    case IdOtherBlues: Copy(vals, priv.OtherBlues, numElements); priv.NumOtherBlues = count; break;
                    case IdFamilyBlues: Copy(vals, priv.FamilyBlues, numElements); priv.NumFamilyBlues = count; break;
                    case IdFamilyOtherBlues:
                        Copy(vals, priv.FamilyOtherBlues, numElements);
                        priv.NumFamilyOtherBlues = count;
                        break;
                    case IdStdHW:
                        // standard_width[0] is StdHW in the T1 token table: T1_FIELD_NUM_TABLE2( "StdHW", standard_width, 1 )
                        if (numElements > 0) priv.StandardWidth = (ushort)vals[0];
                        break;
                    case IdStdVW:
                        if (numElements > 0) priv.StandardHeight = (ushort)vals[0];
                        break;
                    case IdStemSnapH: Copy(vals, priv.SnapWidths, numElements); priv.NumSnapWidths = count; break;
                    case IdStemSnapV: Copy(vals, priv.SnapHeights, numElements); priv.NumSnapHeights = count; break;
                }
                return;
            }

            // ps_parser_load_field for a single value
            PsToken token = parser.ToToken();
            if (token.Type == PsTokenType.None)
            {
                parser.Error = FtErr.Invalid_File_Format;
                return;
            }

            int cur = token.Start;
            int lim = token.Limit;

            if (field.Type == FieldType.BBox)
            {
                int oldCur = parser.Cursor, oldLimit = parser.Limit;
                parser.Cursor = token.Start + 1;
                parser.Limit = token.Limit - 1;
                PsToken token2 = parser.ToToken();
                parser.Cursor = oldCur;
                parser.Limit = oldLimit;
                if (token2.Type == PsTokenType.Array)
                {
                    parser.Error = FtErr.Invalid_File_Format;
                    return;
                }

                PsParser.SkipSpacesAt(d, ref cur, lim);
                var temp = new int[4];
                int result = PsParser.ToFixedArray(d, ref cur, lim, 4, temp, 0);
                if (result < 0)
                {
                    parser.Error = FtErr.Invalid_File_Format;
                    return;
                }
                font.FontBBox.XMin = FtCalc.FT_RoundFix(temp[0]);
                font.FontBBox.YMin = FtCalc.FT_RoundFix(temp[1]);
                font.FontBBox.XMax = FtCalc.FT_RoundFix(temp[2]);
                font.FontBBox.YMax = FtCalc.FT_RoundFix(temp[3]);
                return;
            }

            if (token.Type == PsTokenType.Array)
            {
                parser.Error = FtErr.Invalid_File_Format;
                return;
            }

            PsParser.SkipSpacesAt(d, ref cur, lim);

            switch (field.Type)
            {
                case FieldType.Bool:
                case FieldType.Integer:
                {
                    int val = field.Type == FieldType.Integer ? PsParser.ConvToInt(d, ref cur, lim) : 0;
                    switch (field.Id)
                    {
                        case IdLenIV: font.LenIV = val; break;
                        case IdBlueShift: priv.BlueShift = val; break;
                        case IdBlueFuzz: priv.BlueFuzz = val; break;
                    }
                    break;
                }

                case FieldType.Fixed:
                    PsParser.ConvToFixed(d, ref cur, lim, 0);
                    break;

                case FieldType.Fixed1000:
                {
                    int val = PsParser.ConvToFixed(d, ref cur, lim, 3);
                    if (field.Id == IdBlueScale) priv.BlueScale = val;
                    break;
                }

                case FieldType.String:
                case FieldType.Key:
                    if (cur >= lim) break;
                    if (token.Type != PsTokenType.Key && token.Type != PsTokenType.String)
                    {
                        parser.Error = FtErr.Invalid_File_Format;
                        return;
                    }
                    break;
            }
        }

        private static void Copy(short[] src, short[] dst, int n)
        {
            for (int i = 0; i < n && i < dst.Length; i++) dst[i] = src[i];
        }

        private static int ParseDict(PsType1Font font, Loader loader, byte[] data, int baseOff, int size)
        {
            PsParser parser = loader.Parser;
            parser.Base = data;
            parser.Cursor = baseOff;
            parser.Limit = baseOff + size;
            parser.Error = FtErr.Ok;

            int limit = parser.Limit;
            int startBinary = 0;
            bool haveInteger = false;
            byte[] d = data;

            parser.SkipSpacesP();

            while (parser.Cursor < limit)
            {
                int cur = parser.Cursor;

                if (IsPsToken(d, cur, limit, "eexec")) break;
                else if (IsPsToken(d, cur, limit, "closefile")) break;
                else if (IsPsToken(d, cur, limit, "FontDirectory"))
                {
                    if ((loader.KeywordsEncountered & KeywordPrivate) != 0)
                        loader.KeywordsEncountered |= KeywordFontDirAfterPrivate;
                    parser.Cursor += 13;
                }
                else if (PsChars.IsDigit(d[cur]))
                {
                    startBinary = cur;
                    parser.SkipPsToken();
                    if (parser.Error != 0) goto Exit;
                    haveInteger = true;
                }
                else if (d[cur] == 'R' && cur + 6 < limit && d[cur + 1] == 'D' && haveInteger)
                {
                    int s, b;
                    parser.Cursor = startBinary;
                    if (ReadBinaryData(parser, out s, out b) == 0) return FtErr.Invalid_File_Format;
                    haveInteger = false;
                }
                else if (d[cur] == '-' && cur + 6 < limit && d[cur + 1] == '|' && haveInteger)
                {
                    int s, b;
                    parser.Cursor = startBinary;
                    if (ReadBinaryData(parser, out s, out b) == 0) return FtErr.Invalid_File_Format;
                    haveInteger = false;
                }
                else if (d[cur] == '/' && cur + 2 < limit)
                {
                    int len;

                    cur++;

                    parser.Cursor = cur;
                    parser.SkipPsToken();
                    if (parser.Error != 0) goto Exit;

                    len = parser.Cursor - cur;

                    if (len > 0 && len < 22 && parser.Cursor < limit)
                    {
                        foreach (Field keyword in Keywords)
                        {
                            string name = keyword.Ident;
                            if (d[cur] == name[0] && len == name.Length && StrNCmp(d, cur, limit, name))
                            {
                                int dict = (loader.KeywordsEncountered & KeywordPrivate) != 0 ? DictPrivate : DictFontDict;

                                if ((dict & keyword.Dict) == 0) break;

                                if ((loader.KeywordsEncountered & KeywordFontDirAfterPrivate) == 0 || name == "CharStrings")
                                {
                                    parser.Error = FtErr.Ok;
                                    LoadKeyword(font, loader, keyword);

                                    if (parser.Error != FtErr.Ok)
                                    {
                                        if (parser.Error == FtErr.Ignore) parser.Error = FtErr.Ok;
                                        else return parser.Error;
                                    }
                                }
                                break;
                            }
                        }
                    }

                    haveInteger = false;
                }
                else
                {
                    parser.SkipPsToken();
                    if (parser.Error != 0) goto Exit;

                    haveInteger = false;
                }

                parser.SkipSpacesP();
            }

        Exit:
            return parser.Error;
        }

        private static bool IsPsToken(byte[] d, int cur, int limit, string token)
        {
            int n = token.Length;
            return d[cur] == token[0] &&
                (cur + n + 1 == limit || (cur + n + 1 < limit && PsChars.IsDelim(d[cur + n]))) &&
                StrNCmp(d, cur, limit, token);
        }

        /// <summary>
        /// Loads a Type 1 font program (the contents of a PDF /FontFile stream, or a PFA/PFB file).
        /// </summary>
        /// <param name="data">The font program bytes.</param>
        /// <param name="error">FtErr.Ok or the FreeType error code.</param>
        /// <returns>The font, or null on error.</returns>
        public static PsType1Font Load(byte[] data, out int error)
        {
            unchecked
            {
                error = FtErr.Ok;
                if (data == null) { error = FtErr.Invalid_Argument; return null; }

                var font = new PsType1Font();
                var loader = new Loader { Font = font };
                PsPrivate priv = font.Private;

                priv.BlueShift = 7;
                priv.BlueFuzz = 1;
                font.LenIV = 4;
                priv.BlueScale = (int)(0.039625 * 0x10000L * 1000);

                // T1_New_Parser
                int pos = 0;
                bool inPfb = false;
                int baseLen;

                if (!CheckType1Format(data, "%!PS-AdobeFont") && !CheckType1Format(data, "%!FontType"))
                {
                    error = FtErr.Unknown_File_Format;
                    return null;
                }

                int tag = ReadPfbTag(data, ref pos, out baseLen);
                if (tag != 0x8001)
                {
                    pos = 0;
                    baseLen = data.Length;
                }
                else
                {
                    inPfb = true;
                }

                if (pos + baseLen > data.Length) baseLen = Math.Max(0, data.Length - pos);

                byte[] baseDict = new byte[baseLen];
                Array.Copy(data, pos, baseDict, 0, baseLen);
                pos += baseLen;

                loader.Parser = new PsParser(baseDict, 0, baseLen);

                error = ParseDict(font, loader, baseDict, 0, baseLen);
                if (error != 0) return null;

                // T1_Get_Private_Dict
                byte[] privateDict;
                int privateLen;
                error = GetPrivateDict(data, pos, inPfb, baseDict, baseLen, loader.Parser, out privateDict, out privateLen);
                if (error != 0) return null;

                error = ParseDict(font, loader, privateDict, 0, privateLen);
                if (error != 0) return null;

                priv.NumBlueValues &= ~1;

                font.NumGlyphs = loader.NumGlyphs;
                if (loader.Subrs != null)
                {
                    font.NumSubrs = loader.NumSubrs;
                    font.Subrs = loader.Subrs.Elements;
                }

                if (loader.CharStrings == null)
                {
                    error = FtErr.Invalid_File_Format;
                    return null;
                }

                font.CharStrings = loader.CharStrings.Elements;
                font.GlyphNames = loader.GlyphNamesTable;

                // T1_Face_Init: face metrics
                {
                    FtFaceInfo info = new FtFaceInfo();
                    info.BBox.XMin = font.FontBBox.XMin >> 16;
                    info.BBox.YMin = font.FontBBox.YMin >> 16;
                    info.BBox.XMax = (font.FontBBox.XMax + 0xFFFF) >> 16;
                    info.BBox.YMax = (font.FontBBox.YMax + 0xFFFF) >> 16;
                    if (font.UnitsPerEM == 0) font.UnitsPerEM = 1000;
                    info.UnitsPerEM = font.UnitsPerEM;
                    info.Ascender = (short)info.BBox.YMax;
                    info.Descender = (short)info.BBox.YMin;
                    info.Height = (short)((info.UnitsPerEM * 12) / 10);
                    if (info.Height < info.Ascender - info.Descender) info.Height = (short)(info.Ascender - info.Descender);
                    info.MaxAdvanceWidth = (short)info.BBox.XMax;
                    font.FaceInfo = info;
                }

                return font;
            }
        }

        private static bool CheckType1Format(byte[] data, string header)
        {
            int pos = 0;
            int size;
            int tag = ReadPfbTag(data, ref pos, out size);
            if (tag != 0x8001) pos = 0;
            if (pos + header.Length > data.Length) return false;
            for (int i = 0; i < header.Length; i++)
                if (data[pos + i] != header[i]) return false;
            return true;
        }

        private static int ReadPfbTag(byte[] data, ref int pos, out int size)
        {
            size = 0;
            if (pos + 2 > data.Length) return 0;
            int tag = (data[pos] << 8) | data[pos + 1];
            pos += 2;
            if (tag == 0x8001 || tag == 0x8002)
            {
                if (pos + 4 > data.Length) return 0;
                size = data[pos] | (data[pos + 1] << 8) | (data[pos + 2] << 16) | (data[pos + 3] << 24);
                pos += 4;
            }
            return tag;
        }

        private static int GetPrivateDict(byte[] data, int streamPos, bool inPfb, byte[] baseDict, int baseLen,
            PsParser parser, out byte[] privateDict, out int privateLen)
        {
            privateDict = null;
            privateLen = 0;

            if (inPfb)
            {
                int pos = streamPos;
                int startPos = pos;
                int tag, size;

                privateLen = 0;
                for (;;)
                {
                    tag = ReadPfbTag(data, ref pos, out size);
                    if (tag != 0x8002) break;
                    privateLen += size;
                    pos += size;
                }

                if (privateLen == 0) return FtErr.Invalid_File_Format;

                privateDict = new byte[privateLen + 1];
                pos = startPos;
                privateLen = 0;
                for (;;)
                {
                    tag = ReadPfbTag(data, ref pos, out size);
                    if (tag != 0x8002) break;
                    if (pos + size > data.Length) return FtErr.Invalid_File_Format;
                    Array.Copy(data, pos, privateDict, privateLen, size);
                    pos += size;
                    privateLen += size;
                }
            }
            else
            {
                int cur = 0;
                int limit = baseLen;
                byte[] d = baseDict;
                parser.Base = d;

            Again:
                for (;;)
                {
                    if (cur >= d.Length) return FtErr.Invalid_File_Format;
                    byte c = d[cur];

                    if (c == 'e' && cur + 9 < limit)
                    {
                        if (d[cur + 1] == 'e' && d[cur + 2] == 'x' && d[cur + 3] == 'e' && d[cur + 4] == 'c') break;
                    }

                    cur++;
                    if (cur >= limit) return FtErr.Invalid_File_Format;
                }

                parser.Cursor = 0;
                parser.Limit = cur + 9;
                cur = parser.Cursor;
                limit = parser.Limit;

                while (cur < limit)
                {
                    if (d[cur] == 'e' && StrNCmp(d, cur, limit, "eexec")) goto Found;

                    parser.SkipPsToken();
                    if (parser.Error != 0) break;
                    parser.SkipSpacesP();
                    cur = parser.Cursor;
                }

                cur = limit;
                limit = baseLen;
                goto Again;

            Found:
                parser.Limit = baseLen;

                parser.SkipPsToken();
                cur = parser.Cursor;

                while (cur < limit && (d[cur] == ' ' || d[cur] == '\t' || d[cur] == '\r' || d[cur] == '\n')) ++cur;

                if (cur >= limit) return FtErr.Invalid_File_Format;

                int size2 = baseLen - cur;
                privateDict = new byte[size2 + 1];
                privateLen = size2;

                if (cur + 3 < baseLen && PsChars.IsXDigit(d[cur]) && PsChars.IsXDigit(d[cur + 1]) &&
                    PsChars.IsXDigit(d[cur + 2]) && PsChars.IsXDigit(d[cur + 3]))
                {
                    int c2 = cur;
                    int len = PsParser.ConvAsciiHexDecode(d, ref c2, parser.Limit, privateDict, privateLen);
                    privateLen = len;
                    privateDict[len] = 0;
                }
                else
                {
                    Array.Copy(d, cur, privateDict, 0, size2);
                }
            }

            PsParser.EexecDecode(privateDict, 0, privateLen, 55665);
            for (int i = 0; i < 4 && i < privateDict.Length; i++) privateDict[i] = (byte)' ';
            return FtErr.Ok;
        }
    }
}
