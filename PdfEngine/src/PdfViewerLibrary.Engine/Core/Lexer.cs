// Ported from pdf.js src/core/parser.js (Lexer, toHexDigit) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Operator metadata used by the lexer/parser to split glued commands and find the end of inline images.</summary>
    public sealed class KnownCommand
    {
        public KnownCommand(int numArgs, bool variableArgs = false)
        {
            NumArgs = numArgs;
            VariableArgs = variableArgs;
        }

        public int NumArgs { get; private set; }
        public bool VariableArgs { get; private set; }
    }

    /// <summary>
    /// Tokenizer. <see cref="GetObj"/> returns: <c>int</c>/<c>double</c> numbers, <c>string</c> (byte chars),
    /// <see cref="Name"/>, <see cref="Cmd"/>, <c>bool</c>, <c>null</c>, or <see cref="Primitives.EOF"/>.
    /// </summary>
    public class Lexer
    {
        // 1 = white space; 1 or 2 = ends a name or command.
        private static readonly byte[] SpecialChars =
        {
            1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 1, 1, 0, 0, // 0x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // 1x
            1, 0, 0, 0, 0, 2, 0, 0, 2, 2, 0, 0, 0, 0, 0, 2, // 2x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0, // 3x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // 4x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0, 0, // 5x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // 6x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 0, 2, 0, 0, // 7x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // 8x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // 9x
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // ax
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // bx
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // cx
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // dx
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // ex
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // fx
        };

        private const int MaxHexStringNumWarn = 5;

        private readonly StringBuilder _strBuf = new StringBuilder();
        private int _hexStringNumWarn;

        public Lexer(BaseStream stream, IDictionary<string, KnownCommand> knownCommands = null)
        {
            Stream = stream;
            NextChar();
            // The PDFs might have "glued" commands, e.g. "q1". knownCommands holds the valid commands and the
            // prefixes of those that are prefixes of other commands or literals ('f' and 'false' -> 'fa', 'fal', 'fals').
            KnownCommands = knownCommands;
            BeginInlineImagePos = -1;
        }

        public BaseStream Stream { get; private set; }
        public IDictionary<string, KnownCommand> KnownCommands { get; private set; }
        public int CurrentChar { get; private set; }
        public int BeginInlineImagePos { get; private set; }

        /// <summary>Suppresses the "invalid character in hex string" diagnostics.</summary>
        public bool SuppressHexStringWarnings { get; set; }

        public int NextChar()
        {
            CurrentChar = Stream.GetByte();
            return CurrentChar;
        }

        public int PeekChar() { return Stream.PeekByte(); }

        private static bool IsSpecial(int ch) { return ch >= 0 && SpecialChars[ch] != 0; }

        public static int ToHexDigit(int ch)
        {
            if (ch >= 0x30 && ch <= 0x39) return ch & 0x0f;
            if ((ch >= 0x41 && ch <= 0x46) || (ch >= 0x61 && ch <= 0x66)) return (ch & 0x0f) + 9;
            return -1;
        }

        /// <summary>Parses a number; returns <c>int</c> when integral and in range, otherwise <c>double</c>.</summary>
        public object GetNumber() { return PdfNumber.Normalize(ParseNumber()); }

        public double ParseNumber()
        {
            int ch = CurrentChar;
            double divideBy = 0; // Non-zero for a floating point value.
            int sign = 1;

            if (ch == 0x2d)
            {
                sign = -1;
                ch = NextChar();
                if (ch == 0x2d)
                {
                    // Ignore double negative (consistent with Adobe Reader).
                    ch = NextChar();
                }
            }
            else if (ch == 0x2b)
            {
                ch = NextChar();
            }
            if (ch == 0x0a || ch == 0x0d)
            {
                // Ignore line-breaks (consistent with Adobe Reader).
                do { ch = NextChar(); } while (ch == 0x0a || ch == 0x0d);
            }
            if (ch == 0x2e)
            {
                divideBy = 10;
                ch = NextChar();
            }
            if (ch < 0x30 || ch > 0x39)
            {
                string msg = "Invalid number: " + (ch >= 0 ? ((char)ch).ToString() : "\uffff") + " (charCode " +
                             ch.ToString(CultureInfo.InvariantCulture) + ")";
                if (CoreUtils.IsWhiteSpace(ch) || ch == 0x28 || ch == 0x3c || ch == -1)
                {
                    // Consistent with Adobe Reader.
                    PdfLog.Information("Lexer.getNumber - \"" + msg + "\".");
                    return 0;
                }
                throw new FormatError(msg);
            }

            double baseValue = ch - 0x30;
            while ((ch = NextChar()) >= 0)
            {
                if (ch >= 0x30 && ch <= 0x39)
                {
                    int currentDigit = ch - 0x30;
                    if (divideBy != 0) divideBy *= 10; // after the point
                    baseValue = baseValue * 10 + currentDigit;
                }
                else if (ch == 0x2e)
                {
                    if (divideBy == 0) divideBy = 1;
                    else break; // only one dot
                }
                else if (ch == 0x2d)
                {
                    // Ignore minus signs in the middle of numbers to match Adobe.
                    PdfLog.Warn("Badly formatted number: minus sign in the middle");
                }
                else
                {
                    break;
                }
            }

            if (divideBy != 0) baseValue /= divideBy;
            return sign * baseValue;
        }

        public string GetString()
        {
            int numParen = 1;
            bool done = false;
            StringBuilder strBuf = _strBuf;
            strBuf.Length = 0;

            int ch = NextChar();
            while (true)
            {
                bool charBuffered = false;
                switch (ch)
                {
                    case -1:
                        PdfLog.Warn("Unterminated string");
                        done = true;
                        break;
                    case 0x28:
                        ++numParen;
                        strBuf.Append('(');
                        break;
                    case 0x29:
                        if (--numParen == 0)
                        {
                            NextChar(); // consume the closing ')'
                            done = true;
                        }
                        else
                        {
                            strBuf.Append(')');
                        }
                        break;
                    case 0x5c:
                        ch = NextChar();
                        switch (ch)
                        {
                            case -1:
                                PdfLog.Warn("Unterminated string");
                                done = true;
                                break;
                            case 0x6e: strBuf.Append('\n'); break;
                            case 0x72: strBuf.Append('\r'); break;
                            case 0x74: strBuf.Append('\t'); break;
                            case 0x62: strBuf.Append('\b'); break;
                            case 0x66: strBuf.Append('\f'); break;
                            case 0x5c: strBuf.Append('\\'); break;
                            case 0x28: strBuf.Append('('); break;
                            case 0x29: strBuf.Append(')'); break;
                            case 0x30: case 0x31: case 0x32: case 0x33:
                            case 0x34: case 0x35: case 0x36: case 0x37:
                                int x = ch & 0x0f;
                                ch = NextChar();
                                charBuffered = true;
                                if (ch >= 0x30 && ch <= 0x37)
                                {
                                    x = (x << 3) + (ch & 0x0f);
                                    ch = NextChar();
                                    if (ch >= 0x30 && ch <= 0x37)
                                    {
                                        charBuffered = false;
                                        x = (x << 3) + (ch & 0x0f);
                                    }
                                }
                                // pdf.js String.fromCharCode(x): values above 255 stay as chars; keep the low byte only
                                // so that strings remain byte strings.
                                strBuf.Append((char)(x & 0xff));
                                break;
                            case 0x0d:
                                if (PeekChar() == 0x0a) NextChar();
                                break;
                            case 0x0a:
                                break;
                            default:
                                strBuf.Append((char)ch);
                                break;
                        }
                        break;
                    default:
                        strBuf.Append((char)ch);
                        break;
                }
                if (done) break;
                if (!charBuffered) ch = NextChar();
            }
            return strBuf.ToString();
        }

        public Name GetName()
        {
            int ch, previousCh;
            StringBuilder strBuf = _strBuf;
            strBuf.Length = 0;

            while ((ch = NextChar()) >= 0 && !IsSpecial(ch))
            {
                if (ch == 0x23)
                {
                    ch = NextChar();
                    if (IsSpecial(ch))
                    {
                        PdfLog.Warn("Lexer_getName: NUMBER SIGN (#) should be followed by a hexadecimal number.");
                        strBuf.Append('#');
                        break;
                    }
                    int x = ToHexDigit(ch);
                    if (x != -1)
                    {
                        previousCh = ch;
                        ch = NextChar();
                        int x2 = ToHexDigit(ch);
                        if (x2 == -1)
                        {
                            PdfLog.Warn("Lexer_getName: Illegal digit (" + (ch >= 0 ? ((char)ch).ToString() : "") +
                                        ") in hexadecimal number.");
                            strBuf.Append('#').Append((char)previousCh);
                            if (IsSpecial(ch)) break;
                            if (ch >= 0) strBuf.Append((char)ch);
                            continue;
                        }
                        strBuf.Append((char)((x << 4) | x2));
                    }
                    else
                    {
                        strBuf.Append('#');
                        if (ch >= 0) strBuf.Append((char)ch);
                    }
                }
                else
                {
                    strBuf.Append((char)ch);
                }
            }
            if (strBuf.Length > 127)
            {
                PdfLog.Warn("Name token is longer than allowed by the spec: " + strBuf.Length);
            }
            return Name.Get(strBuf.ToString());
        }

        private void HexStringWarn(int ch)
        {
            if (SuppressHexStringWarnings) return;
            if (_hexStringNumWarn++ == MaxHexStringNumWarn)
            {
                PdfLog.Warn("getHexString - ignoring additional invalid characters.");
                return;
            }
            if (_hexStringNumWarn > MaxHexStringNumWarn) return;
            PdfLog.Warn("getHexString - ignoring invalid character: " + ch);
        }

        public string GetHexString()
        {
            StringBuilder strBuf = _strBuf;
            strBuf.Length = 0;
            int ch = CurrentChar;
            int firstDigit = -1, digit;
            _hexStringNumWarn = 0;

            while (true)
            {
                if (ch < 0)
                {
                    PdfLog.Warn("Unterminated hex string");
                    break;
                }
                else if (ch == 0x3e)
                {
                    NextChar();
                    break;
                }
                else if (SpecialChars[ch] == 1)
                {
                    ch = NextChar();
                    continue;
                }
                else
                {
                    digit = ToHexDigit(ch);
                    if (digit == -1) HexStringWarn(ch);
                    else if (firstDigit == -1) firstDigit = digit;
                    else
                    {
                        strBuf.Append((char)((firstDigit << 4) | digit));
                        firstDigit = -1;
                    }
                    ch = NextChar();
                }
            }

            // PDF 7.3.4.3: a missing final digit is assumed to be 0.
            if (firstDigit != -1) strBuf.Append((char)(firstDigit << 4));
            return strBuf.ToString();
        }

        private bool IsKnown(string str)
        {
            return KnownCommands != null && KnownCommands.ContainsKey(str);
        }

        public object GetObj()
        {
            // Skip whitespace and comments.
            bool comment = false;
            int ch = CurrentChar;
            while (true)
            {
                if (ch < 0) return Primitives.EOF;
                if (comment)
                {
                    if (ch == 0x0a || ch == 0x0d) comment = false;
                }
                else if (ch == 0x25)
                {
                    comment = true;
                }
                else if (SpecialChars[ch] != 1)
                {
                    break;
                }
                ch = NextChar();
            }

            switch (ch)
            {
                case 0x30: case 0x31: case 0x32: case 0x33: case 0x34:
                case 0x35: case 0x36: case 0x37: case 0x38: case 0x39:
                case 0x2b: case 0x2d: case 0x2e:
                    return GetNumber();
                case 0x28:
                    return GetString();
                case 0x2f:
                    return GetName();
                case 0x5b:
                    NextChar();
                    return Cmd.Get("[");
                case 0x5d:
                    NextChar();
                    return Cmd.Get("]");
                case 0x3c:
                    ch = NextChar();
                    if (ch == 0x3c)
                    {
                        NextChar();
                        return Cmd.Get("<<");
                    }
                    return GetHexString();
                case 0x3e:
                    ch = NextChar();
                    if (ch == 0x3e)
                    {
                        NextChar();
                        return Cmd.Get(">>");
                    }
                    return Cmd.Get(">");
                case 0x7b:
                    NextChar();
                    return Cmd.Get("{");
                case 0x7d:
                    NextChar();
                    return Cmd.Get("}");
                case 0x29:
                    // Consume the character so a caller looping with try/catch cannot hang on it (issue8061.pdf).
                    NextChar();
                    throw new FormatError("Illegal character: " + ch.ToString(CultureInfo.InvariantCulture));
            }

            // Start reading a command.
            string str = ((char)ch).ToString();
            // A valid command cannot start with a non-visible ASCII character,
            // and the next character may be (the start of) a valid command.
            if (ch < 0x20 || ch > 0x7f)
            {
                int nextCh = PeekChar();
                if (nextCh >= 0x20 && nextCh <= 0x7f)
                {
                    NextChar();
                    return Cmd.Get(str);
                }
            }
            bool knownCommandFound = IsKnown(str);
            while ((ch = NextChar()) >= 0 && !IsSpecial(ch))
            {
                // Stop if a known command is found and the next character does not make the string a command.
                string possibleCommand = str + (char)ch;
                if (knownCommandFound && !IsKnown(possibleCommand)) break;
                if (str.Length == 128) throw new FormatError("Command token too long: " + str.Length);
                str = possibleCommand;
                knownCommandFound = IsKnown(str);
            }
            if (str == "true") return true;
            if (str == "false") return false;
            if (str == "null") return null;

            if (str == "BI")
            {
                // Needed to cache inline images; see Parser.MakeInlineImage.
                BeginInlineImagePos = Stream.Pos;
            }
            return Cmd.Get(str);
        }

        public void SkipToNextLine()
        {
            int ch = CurrentChar;
            while (ch >= 0)
            {
                if (ch == 0x0d)
                {
                    ch = NextChar();
                    if (ch == 0x0a) NextChar();
                    break;
                }
                else if (ch == 0x0a)
                {
                    NextChar();
                    break;
                }
                ch = NextChar();
            }
        }
    }
}
