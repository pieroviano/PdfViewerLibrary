// Ported from FreeType 2.4.3 src/psaux/psobjs.c (PS_Parser: ps_parser_skip_PS_token, ps_parser_to_token, tocoordarray,
// tofixedarray, load_field), src/psaux/psconv.c (PS_Conv_ToInt, PS_Conv_ToFixed, PS_Conv_Strtol, PS_Conv_ASCIIHexDecode,
// PS_Conv_EexecDecode) and include/freetype/internal/psaux.h (IS_PS_xxx macros)
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The PostScript tokenizer used to read Type 1 fonts. Pointers of the C code are indices into a byte array. The
// ASCII-only branch of psconv.c (`'A' == 65`) is the one compiled. Only the pieces needed by the Type 1 loader are ported;
// the generic field loader is replaced by the typed readers below.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    internal enum PsTokenType
    {
        None = 0,
        Any = 1,
        String = 2,
        Array = 3,
        Key = 4,
    }

    internal struct PsToken
    {
        public int Start;
        public int Limit;
        public PsTokenType Type;
    }

    internal static class PsChars
    {
        public static bool IsNewline(int ch) { return ch == '\r' || ch == '\n'; }

        public static bool IsSpace(int ch)
        {
            return ch == ' ' || IsNewline(ch) || ch == '\t' || ch == '\f' || ch == '\0';
        }

        public static bool IsSpecial(int ch)
        {
            return ch == '/' || ch == '(' || ch == ')' || ch == '<' || ch == '>' || ch == '[' || ch == ']' || ch == '{' ||
                ch == '}' || ch == '%';
        }

        public static bool IsDelim(int ch) { return IsSpace(ch) || IsSpecial(ch); }

        public static bool IsDigit(int ch) { return ch >= '0' && ch <= '9'; }

        public static bool IsXDigit(int ch)
        {
            return IsDigit(ch) || (ch >= 'A' && ch <= 'F') || (ch >= 'a' && ch <= 'f');
        }
    }

    /// <summary>PS_ParserRec over a byte array.</summary>
    internal sealed class PsParser
    {
        public byte[] Base;
        public int Cursor;
        public int Limit;
        public int Error;

        private static readonly sbyte[] CharTable = BuildCharTable();

        private static sbyte[] BuildCharTable()
        {
            var t = new sbyte[128];
            for (int i = 0; i < 128; i++) t[i] = -1;
            for (int i = 0; i < 10; i++) t['0' + i] = (sbyte)i;
            for (int i = 0; i < 26; i++)
            {
                t['A' + i] = (sbyte)(10 + i);
                t['a' + i] = (sbyte)(10 + i);
            }
            return t;
        }

        public PsParser(byte[] data, int cursor, int limit)
        {
            Base = data;
            Cursor = cursor;
            Limit = limit;
        }

        // ---- psconv.c ----

        /// <summary>PS_Conv_Strtol.</summary>
        public static int ConvStrtol(byte[] d, ref int cursor, int limit, int bas)
        {
            unchecked
            {
                int p = cursor;
                int num = 0;
                bool sign = false;

                if (p == limit || bas < 2 || bas > 36) return 0;

                if (d[p] == '-' || d[p] == '+')
                {
                    sign = d[p] == '-';
                    p++;
                    if (p == limit) return 0;
                }

                for (; p < limit; p++)
                {
                    if (PsChars.IsSpace(d[p]) || d[p] >= 0x80) break;
                    int c = CharTable[d[p] & 0x7f];
                    if (c < 0 || c >= bas) break;
                    num = num * bas + c;
                }

                if (sign) num = -num;

                cursor = p;
                return num;
            }
        }

        /// <summary>PS_Conv_ToInt.</summary>
        public static int ConvToInt(byte[] d, ref int cursor, int limit)
        {
            int num = ConvStrtol(d, ref cursor, limit, 10);
            int p = cursor;
            if (p < limit && d[p] == '#')
            {
                cursor = p + 1;
                return ConvStrtol(d, ref cursor, limit, num);
            }
            return num;
        }

        /// <summary>PS_Conv_ToFixed.</summary>
        public static int ConvToFixed(byte[] d, ref int cursor, int limit, int powerTen)
        {
            unchecked
            {
                int p = cursor;
                int integral;
                int decimalv = 0, divider = 1;
                bool sign = false;

                if (p == limit) return 0;

                if (d[p] == '-' || d[p] == '+')
                {
                    sign = d[p] == '-';
                    p++;
                    if (p == limit) return 0;
                }

                if (d[p] != '.') integral = ConvToInt(d, ref p, limit) << 16;
                else integral = 0;

                if (p < limit && d[p] == '.')
                {
                    p++;

                    for (; p < limit; p++)
                    {
                        if (PsChars.IsSpace(d[p]) || d[p] >= 0x80) break;
                        int c = CharTable[d[p] & 0x7f];
                        if (c < 0 || c >= 10) break;

                        if (integral == 0 && powerTen > 0)
                        {
                            powerTen--;
                            decimalv = decimalv * 10 + c;
                        }
                        else
                        {
                            if (divider < 10000000)
                            {
                                decimalv = decimalv * 10 + c;
                                divider *= 10;
                            }
                        }
                    }
                }

                if (p + 1 < limit && (d[p] == 'e' || d[p] == 'E'))
                {
                    p++;
                    powerTen += ConvToInt(d, ref p, limit);
                }

                while (powerTen > 0)
                {
                    integral *= 10;
                    decimalv *= 10;
                    powerTen--;
                }

                while (powerTen < 0)
                {
                    integral /= 10;
                    divider *= 10;
                    powerTen++;
                }

                if (decimalv != 0) integral += FtCalc.FT_DivFix(decimalv, divider);

                if (sign) integral = -integral;

                cursor = p;
                return integral;
            }
        }

        /// <summary>PS_Conv_ASCIIHexDecode; returns the number of bytes written.</summary>
        public static int ConvAsciiHexDecode(byte[] d, ref int cursor, int limit, byte[] buffer, int n)
        {
            unchecked
            {
                int r = 0;
                int w = 0;
                uint pad = 0x01;
                n *= 2;
                int p = cursor;
                if (n > limit - p) n = limit - p;

                for (; r < n; r++)
                {
                    uint c = d[p + r];

                    if (PsChars.IsSpace((int)c)) continue;
                    if (c >= 0x80) break;

                    int cc = CharTable[c & 0x7F];
                    if ((uint)cc >= 16) break;

                    pad = (pad << 4) | (uint)cc;
                    if ((pad & 0x100) != 0)
                    {
                        buffer[w++] = (byte)pad;
                        pad = 0x01;
                    }
                }

                if (pad != 0x01) buffer[w++] = (byte)(pad << 4);

                cursor = p + r;
                return w;
            }
        }

        /// <summary>PS_Conv_EexecDecode (in place).</summary>
        public static void EexecDecode(byte[] buffer, int offset, int n, ushort seed)
        {
            unchecked
            {
                uint s = seed;
                for (int r = 0; r < n; r++)
                {
                    uint val = buffer[offset + r];
                    uint b = val ^ (s >> 8);
                    s = ((val + s) * 52845u + 22719) & 0xFFFFu;
                    buffer[offset + r] = (byte)b;
                }
            }
        }

        // ---- psobjs.c ----

        private static void SkipComment(byte[] d, ref int cur, int limit)
        {
            while (cur < limit)
            {
                if (PsChars.IsNewline(d[cur])) break;
                cur++;
            }
        }

        private static void SkipSpaces(byte[] d, ref int cur, int limit)
        {
            while (cur < limit)
            {
                if (!PsChars.IsSpace(d[cur]))
                {
                    if (d[cur] == '%') SkipComment(d, ref cur, limit);
                    else break;
                }
                cur++;
            }
        }

        private static bool IsOctalDigit(int c) { return '0' <= c && c <= '7'; }

        private static int SkipLiteralString(byte[] d, ref int cur, int limit)
        {
            int embed = 0;
            int error = FtErr.Invalid_File_Format;

            while (cur < limit)
            {
                byte c = d[cur];
                ++cur;

                if (c == '\\')
                {
                    if (cur == limit) break;

                    switch ((char)d[cur])
                    {
                        case 'n':
                        case 'r':
                        case 't':
                        case 'b':
                        case 'f':
                        case '\\':
                        case '(':
                        case ')':
                            ++cur;
                            break;

                        default:
                            for (int i = 0; i < 3 && cur < limit; ++i)
                            {
                                if (!IsOctalDigit(d[cur])) break;
                                ++cur;
                            }
                            break;
                    }
                }
                else if (c == '(')
                {
                    embed++;
                }
                else if (c == ')')
                {
                    embed--;
                    if (embed == 0)
                    {
                        error = FtErr.Ok;
                        break;
                    }
                }
            }

            return error;
        }

        private static int SkipString(byte[] d, ref int cur, int limit)
        {
            int err = FtErr.Ok;

            while (++cur < limit)
            {
                SkipSpaces(d, ref cur, limit);
                if (cur >= limit) break;

                if (!PsChars.IsXDigit(d[cur])) break;
            }

            if (cur < limit && d[cur] != '>') err = FtErr.Invalid_File_Format;
            else cur++;

            return err;
        }

        private static int SkipProcedure(byte[] d, ref int cur, int limit)
        {
            int embed = 0;
            int error = FtErr.Ok;

            for (; cur < limit && error == FtErr.Ok; ++cur)
            {
                switch ((char)d[cur])
                {
                    case '{':
                        ++embed;
                        break;

                    case '}':
                        --embed;
                        if (embed == 0)
                        {
                            ++cur;
                            goto end;
                        }
                        break;

                    case '(':
                        error = SkipLiteralString(d, ref cur, limit);
                        break;

                    case '<':
                        error = SkipString(d, ref cur, limit);
                        break;

                    case '%':
                        SkipComment(d, ref cur, limit);
                        break;
                }
            }

        end:
            if (embed != 0) error = FtErr.Invalid_File_Format;
            return error;
        }

        /// <summary>ps_parser_skip_PS_token.</summary>
        public void SkipPsToken()
        {
            int cur = Cursor;
            int limit = Limit;
            int error = FtErr.Ok;
            byte[] d = Base;

            SkipSpaces(d, ref cur, limit);
            if (cur >= limit) goto Exit;

            if (d[cur] == '[' || d[cur] == ']')
            {
                cur++;
                goto Exit;
            }

            if (d[cur] == '{')
            {
                error = SkipProcedure(d, ref cur, limit);
                goto Exit;
            }

            if (d[cur] == '(')
            {
                error = SkipLiteralString(d, ref cur, limit);
                goto Exit;
            }

            if (d[cur] == '<')
            {
                if (cur + 1 < limit && d[cur + 1] == '<')
                {
                    cur++;
                    cur++;
                }
                else
                {
                    error = SkipString(d, ref cur, limit);
                }
                goto Exit;
            }

            if (d[cur] == '>')
            {
                cur++;
                if (cur >= limit || d[cur] != '>')
                {
                    error = FtErr.Invalid_File_Format;
                    goto Exit;
                }
                cur++;
                goto Exit;
            }

            if (d[cur] == '/') cur++;

            while (cur < limit)
            {
                if (PsChars.IsDelim(d[cur])) break;
                cur++;
            }

        Exit:
            if (cur == Cursor) error = FtErr.Invalid_File_Format;

            Error = error;
            Cursor = cur;
        }

        /// <summary>ps_parser_skip_spaces.</summary>
        public void SkipSpacesP()
        {
            int c = Cursor;
            SkipSpaces(Base, ref c, Limit);
            Cursor = c;
        }

        /// <summary>ps_parser_to_token.</summary>
        public PsToken ToToken()
        {
            var token = new PsToken { Type = PsTokenType.None, Start = 0, Limit = 0 };
            SkipSpacesP();

            int cur = Cursor;
            int limit = Limit;
            byte[] d = Base;

            if (cur >= limit) return token;

            switch ((char)d[cur])
            {
                case '(':
                    token.Type = PsTokenType.String;
                    token.Start = cur;
                    if (SkipLiteralString(d, ref cur, limit) == FtErr.Ok) token.Limit = cur;
                    break;

                case '{':
                    token.Type = PsTokenType.Array;
                    token.Start = cur;
                    if (SkipProcedure(d, ref cur, limit) == FtErr.Ok) token.Limit = cur;
                    break;

                case '[':
                {
                    int embed = 1;
                    token.Type = PsTokenType.Array;
                    token.Start = cur++;

                    Cursor = cur;
                    SkipSpacesP();
                    cur = Cursor;

                    while (cur < limit && Error == 0)
                    {
                        if (d[cur] == '[')
                        {
                            embed++;
                        }
                        else if (d[cur] == ']')
                        {
                            embed--;
                            if (embed <= 0)
                            {
                                token.Limit = ++cur;
                                break;
                            }
                        }

                        Cursor = cur;
                        SkipPsToken();
                        SkipSpacesP();
                        cur = Cursor;
                    }
                    break;
                }

                default:
                    token.Start = cur;
                    token.Type = (d[cur] == '/' ? PsTokenType.Key : PsTokenType.Any);

                    SkipPsToken();
                    cur = Cursor;

                    if (Error == 0) token.Limit = cur;
                    break;
            }

            if (token.Limit == 0)
            {
                token.Start = 0;
                token.Type = PsTokenType.None;
            }

            Cursor = cur;
            return token;
        }

        /// <summary>ps_parser_to_token_array; returns -1 when the next token is not an array.</summary>
        public int ToTokenArray(PsToken[] tokens, int maxTokens)
        {
            int numTokens = -1;
            PsToken master = ToToken();

            if (master.Type == PsTokenType.Array)
            {
                int oldCursor = Cursor;
                int oldLimit = Limit;
                int cur = 0;

                Cursor = master.Start + 1;
                Limit = master.Limit - 1;

                while (Cursor < Limit)
                {
                    PsToken token = ToToken();
                    if (token.Type == PsTokenType.None) break;

                    if (tokens != null && cur < maxTokens) tokens[cur] = token;
                    cur++;
                }

                numTokens = cur;

                Cursor = oldCursor;
                Limit = oldLimit;
            }

            return numTokens;
        }

        /// <summary>ps_tocoordarray: integer array; the values are truncated 16.16 values (>> 16).</summary>
        public static int ToCoordArray(byte[] d, ref int acur, int limit, int maxCoords, short[] coords)
        {
            int cur = acur;
            int count = 0;
            byte ender = 0;

            if (cur >= limit) goto Exit;

            byte c = d[cur];
            if (c == '[') ender = (byte)']';
            else if (c == '{') ender = (byte)'}';

            if (ender != 0) cur++;

            while (cur < limit)
            {
                SkipSpaces(d, ref cur, limit);
                if (cur >= limit) goto Exit;

                if (d[cur] == ender)
                {
                    cur++;
                    break;
                }

                int oldCur = cur;

                if (coords != null && count >= maxCoords) break;

                int v = (short)(ConvToFixed(d, ref cur, limit, 0) >> 16);
                if (coords != null) coords[count] = (short)v;

                if (oldCur == cur)
                {
                    count = -1;
                    goto Exit;
                }
                else
                {
                    count++;
                }

                if (ender == 0) break;
            }

        Exit:
            acur = cur;
            return count;
        }

        /// <summary>ps_tofixedarray.</summary>
        public static int ToFixedArray(byte[] d, ref int acur, int limit, int maxValues, int[] values, int powerTen)
        {
            int cur = acur;
            int count = 0;
            byte ender = 0;

            if (cur >= limit) goto Exit;

            byte c = d[cur];
            if (c == '[') ender = (byte)']';
            else if (c == '{') ender = (byte)'}';

            if (ender != 0) cur++;

            while (cur < limit)
            {
                SkipSpaces(d, ref cur, limit);
                if (cur >= limit) goto Exit;

                if (d[cur] == ender)
                {
                    cur++;
                    break;
                }

                int oldCur = cur;

                if (values != null && count >= maxValues) break;

                int v = ConvToFixed(d, ref cur, limit, powerTen);
                if (values != null) values[count] = v;

                if (oldCur == cur)
                {
                    count = -1;
                    goto Exit;
                }
                else
                {
                    count++;
                }

                if (ender == 0) break;
            }

        Exit:
            acur = cur;
            return count;
        }

        /// <summary>ps_parser_to_int.</summary>
        public int ToInt()
        {
            SkipSpacesP();
            int c = Cursor;
            int v = ConvToInt(Base, ref c, Limit);
            Cursor = c;
            return v;
        }

        /// <summary>ps_parser_to_fixed_array.</summary>
        public int ToFixedArrayP(int maxValues, int[] values, int powerTen)
        {
            SkipSpacesP();
            int c = Cursor;
            int n = ToFixedArray(Base, ref c, Limit, maxValues, values, powerTen);
            Cursor = c;
            return n;
        }

        /// <summary>Skip spaces at an arbitrary cursor (used by the field readers).</summary>
        public static void SkipSpacesAt(byte[] d, ref int cur, int limit)
        {
            SkipSpaces(d, ref cur, limit);
        }
    }
}
