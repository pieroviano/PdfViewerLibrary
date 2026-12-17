// Ported from pdf.js src/core/type1_parser.js (Type1CharString, Type1Parser, eexec/charstring decryption)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>A glyph of a Type 1 font with its charstring converted to Type 2.</summary>
    public sealed class Type1Glyph
    {
        public string GlyphName;

        /// <summary>The Type 2 charstring.</summary>
        public byte[] Charstring;

        public double Width;
        public double Lsb;

        /// <summary>(adx, ady, bchar, achar) when the glyph uses seac and seac analysis is enabled; otherwise null.</summary>
        public double[] Seac;
    }

    /// <summary>What <see cref="Type1Parser"/> extracts from a font program.</summary>
    public sealed class Type1FontProgram
    {
        public List<byte[]> Subrs = new List<byte[]>();
        public List<Type1Glyph> Charstrings = new List<Type1Glyph>();

        /// <summary>The Private dict values: <c>double</c>, or <c>double[]</c> for the array valued entries.</summary>
        public Dictionary<string, object> PrivateData;
    }

    /// <summary>
    /// CharStrings are encoded following the CharString Encoding sequence described in Chapter 6 of the "Adobe Type1
    /// Font Format" specification. This converts one Type 1 charstring to a Type 2 charstring.
    /// </summary>
    public class Type1CharString
    {
        // Hinting is currently disabled due to unknown problems on windows in tracemonkey and various other pdfs with type1 fonts.
        private static readonly bool HintingEnabled = false;
        // Subroutine nesting limit (FreeType).
        private const int MaxSubrNesting = 16;
        // Per-glyph token limit, including subroutines.
        private const int MaxCharstringTokens = 64 * 1024 * 1024;
        // Operand stack limit (FreeType's Adobe engine).
        private const int MaxStackSize = 48;
        // Converted Type 2 charstring limit in bytes (OTS).
        private const int MaxCharstringLength = 65535;

        private static readonly byte[] CmdHstem = { 1 };
        private static readonly byte[] CmdVstem = { 3 };
        private static readonly byte[] CmdVmoveto = { 4 };
        private static readonly byte[] CmdRlineto = { 5 };
        private static readonly byte[] CmdHlineto = { 6 };
        private static readonly byte[] CmdVlineto = { 7 };
        private static readonly byte[] CmdRrcurveto = { 8 };
        private static readonly byte[] CmdFlex = { 12, 35 };
        private static readonly byte[] CmdEndchar = { 14 };
        private static readonly byte[] CmdRmoveto = { 21 };
        private static readonly byte[] CmdHmoveto = { 22 };
        private static readonly byte[] CmdVhcurveto = { 30 };
        private static readonly byte[] CmdHvcurveto = { 31 };

        public double Width;
        public double Lsb;
        public bool Flexing;
        public List<byte> Output = new List<byte>();
        public List<double> Stack = new List<double>();
        public int Tokens;
        public double[] Seac;

        private double Pop()
        {
            double v = Stack[Stack.Count - 1];
            Stack.RemoveAt(Stack.Count - 1);
            return v;
        }

        /// <summary>Converts <paramref name="encoded"/> (decrypted Type 1 charstring); returns true on error.</summary>
        public bool Convert(byte[] encoded, IList<byte[]> subrs, bool seacAnalysisEnabled, int depth = 0)
        {
            if (depth > MaxSubrNesting) return true;
            int count = encoded.Length;
            bool error = false;
            double wx, sbx;
            for (int i = 0; i < count; i++)
            {
                if (++Tokens > MaxCharstringTokens || Stack.Count > MaxStackSize) return true;
                double value = encoded[i];
                if (value < 32)
                {
                    int cmd = (int)value;
                    if (cmd == 12)
                    {
                        cmd = i + 1 < count ? (12 << 8) + encoded[++i] : -1;
                        if (cmd == -1) ++i;
                    }
                    switch (cmd)
                    {
                        case 1: // hstem
                            if (!HintingEnabled)
                            {
                                Stack.Clear();
                                break;
                            }
                            error = ExecuteCommand(2, CmdHstem);
                            break;
                        case 3: // vstem
                            if (!HintingEnabled)
                            {
                                Stack.Clear();
                                break;
                            }
                            error = ExecuteCommand(2, CmdVstem);
                            break;
                        case 4: // vmoveto
                            if (Flexing)
                            {
                                if (Stack.Count < 1)
                                {
                                    error = true;
                                    break;
                                }
                                // Add the dx for flex and but also swap the values so they are the right order.
                                double dy = Pop();
                                Stack.Add(0);
                                Stack.Add(dy);
                                break;
                            }
                            error = ExecuteCommand(1, CmdVmoveto);
                            break;
                        case 5: // rlineto
                            error = ExecuteCommand(2, CmdRlineto);
                            break;
                        case 6: // hlineto
                            error = ExecuteCommand(1, CmdHlineto);
                            break;
                        case 7: // vlineto
                            error = ExecuteCommand(1, CmdVlineto);
                            break;
                        case 8: // rrcurveto
                            error = ExecuteCommand(6, CmdRrcurveto);
                            break;
                        case 9: // closepath
                            // closepath is a Type1 command that does not take argument and is useless in Type2 and it can
                            // simply be ignored.
                            Stack.Clear();
                            break;
                        case 10: // callsubr
                        {
                            if (Stack.Count < 1)
                            {
                                error = true;
                                break;
                            }
                            double subrNumber = Pop();
                            byte[] subr = subrNumber >= 0 && subrNumber < subrs.Count && subrNumber == Math.Floor(subrNumber)
                                ? subrs[(int)subrNumber]
                                : null;
                            if (subr == null)
                            {
                                error = true;
                                break;
                            }
                            error = Convert(subr, subrs, seacAnalysisEnabled, depth + 1);
                            break;
                        }
                        case 11: // return
                            return error;
                        case 13: // hsbw
                            if (Stack.Count < 2)
                            {
                                error = true;
                                break;
                            }
                            // To convert to type2 we have to move the width value to the first part of the charstring and
                            // then use hmoveto with lsb.
                            wx = Pop();
                            sbx = Pop();
                            Lsb = sbx;
                            Width = wx;
                            Stack.Add(wx);
                            Stack.Add(sbx);
                            error = ExecuteCommand(2, CmdHmoveto);
                            break;
                        case 14: // endchar
                            Output.Add(CmdEndchar[0]);
                            error = Output.Count > MaxCharstringLength;
                            break;
                        case 21: // rmoveto
                            if (Flexing) break;
                            error = ExecuteCommand(2, CmdRmoveto);
                            break;
                        case 22: // hmoveto
                            if (Flexing)
                            {
                                // Add the dy for flex.
                                Stack.Add(0);
                                break;
                            }
                            error = ExecuteCommand(1, CmdHmoveto);
                            break;
                        case 30: // vhcurveto
                            error = ExecuteCommand(4, CmdVhcurveto);
                            break;
                        case 31: // hvcurveto
                            error = ExecuteCommand(4, CmdHvcurveto);
                            break;
                        case (12 << 8) + 0: // dotsection
                            // dotsection is a Type1 command to specify some hinting feature for dots that do not take a
                            // parameter and it can safely be ignored for Type2.
                            Stack.Clear();
                            break;
                        case (12 << 8) + 1: // vstem3
                            if (!HintingEnabled)
                            {
                                Stack.Clear();
                                break;
                            }
                            // [vh]stem3 are Type1 only and Type2 supports [vh]stem with multiple parameters, so instead of
                            // returning [vh]stem3 take a shortcut and return [vhstem] instead.
                            error = ExecuteCommand(2, CmdVstem);
                            break;
                        case (12 << 8) + 2: // hstem3
                            if (!HintingEnabled)
                            {
                                Stack.Clear();
                                break;
                            }
                            // See vstem3.
                            error = ExecuteCommand(2, CmdHstem);
                            break;
                        case (12 << 8) + 6: // seac
                            // seac is like type 2's special endchar but it doesn't use the first argument asb, so remove it.
                            if (seacAnalysisEnabled)
                            {
                                double asb = Stack.Count >= 5 ? Stack[Stack.Count - 5] : double.NaN;
                                int take = Math.Min(4, Stack.Count);
                                var seac = new double[4];
                                for (int k = 0; k < 4; k++) seac[k] = double.NaN;
                                for (int k = 0; k < take; k++) seac[k] = Stack[Stack.Count - take + k];
                                Stack.RemoveRange(Stack.Count - take, take);
                                seac[0] += Lsb - asb;
                                Seac = seac;
                                error = ExecuteCommand(0, CmdEndchar);
                            }
                            else
                            {
                                error = ExecuteCommand(4, CmdEndchar);
                            }
                            break;
                        case (12 << 8) + 7: // sbw
                        {
                            if (Stack.Count < 4)
                            {
                                error = true;
                                break;
                            }
                            // To convert to type2 we have to move the width value to the first part of the charstring and
                            // then use rmoveto with (dx, dy). The height argument will not be used for vmtx and vhea
                            // tables reconstruction -- ignoring it.
                            Pop(); // wy
                            wx = Pop();
                            double sby = Pop();
                            sbx = Pop();
                            Lsb = sbx;
                            Width = wx;
                            Stack.Add(wx);
                            Stack.Add(sbx);
                            Stack.Add(sby);
                            error = ExecuteCommand(3, CmdRmoveto);
                            break;
                        }
                        case (12 << 8) + 12: // div
                        {
                            if (Stack.Count < 2)
                            {
                                error = true;
                                break;
                            }
                            double num2 = Pop();
                            double num1 = Pop();
                            Stack.Add(num1 / num2);
                            break;
                        }
                        case (12 << 8) + 16: // callothersubr
                        {
                            if (Stack.Count < 2)
                            {
                                error = true;
                                break;
                            }
                            double subrNumber = Pop();
                            double numArgs = Pop();
                            if (subrNumber == 0 && numArgs == 3)
                            {
                                int take = Math.Min(17, Stack.Count);
                                var flexArgs = new List<double>(Stack.GetRange(Stack.Count - take, take));
                                Stack.RemoveRange(Stack.Count - take, take);
                                Stack.Add(Arg(flexArgs, 2) + Arg(flexArgs, 0)); // bcp1x + rpx
                                Stack.Add(Arg(flexArgs, 3) + Arg(flexArgs, 1)); // bcp1y + rpy
                                Stack.Add(Arg(flexArgs, 4)); // bcp2x
                                Stack.Add(Arg(flexArgs, 5)); // bcp2y
                                Stack.Add(Arg(flexArgs, 6)); // p2x
                                Stack.Add(Arg(flexArgs, 7)); // p2y
                                Stack.Add(Arg(flexArgs, 8)); // bcp3x
                                Stack.Add(Arg(flexArgs, 9)); // bcp3y
                                Stack.Add(Arg(flexArgs, 10)); // bcp4x
                                Stack.Add(Arg(flexArgs, 11)); // bcp4y
                                Stack.Add(Arg(flexArgs, 12)); // p3x
                                Stack.Add(Arg(flexArgs, 13)); // p3y
                                Stack.Add(Arg(flexArgs, 14)); // flexDepth
                                // 15 = finalx unused by flex
                                // 16 = finaly unused by flex
                                error = ExecuteCommand(13, CmdFlex, true);
                                Flexing = false;
                                Stack.Add(Arg(flexArgs, 15));
                                Stack.Add(Arg(flexArgs, 16));
                            }
                            else if (subrNumber == 1 && numArgs == 0)
                            {
                                Flexing = true;
                            }
                            break;
                        }
                        case (12 << 8) + 17: // pop
                            // Ignore this since it is only used with othersubr.
                            break;
                        case (12 << 8) + 33: // setcurrentpoint
                            // Ignore for now.
                            Stack.Clear();
                            break;
                        default:
                            PdfLog.Warn("Unknown type 1 charstring command of \"" + cmd + "\"");
                            break;
                    }
                    if (error) break;
                    continue;
                }
                else if (value <= 246)
                {
                    value -= 139;
                }
                else if (value <= 250)
                {
                    value = (value - 247) * 256 + ByteOrNaN(encoded, ++i) + 108;
                }
                else if (value <= 254)
                {
                    value = -((value - 251) * 256) - ByteOrNaN(encoded, ++i) - 108;
                }
                else
                {
                    int b0 = ByteOrZero(encoded, ++i);
                    int b1 = ByteOrZero(encoded, ++i);
                    int b2 = ByteOrZero(encoded, ++i);
                    int b3 = ByteOrZero(encoded, ++i);
                    value = (b0 << 24) | (b1 << 16) | (b2 << 8) | b3;
                }
                Stack.Add(value);
            }
            return error;
        }

        private static double Arg(List<double> args, int index)
        {
            return index < args.Count ? args[index] : double.NaN;
        }

        private static double ByteOrNaN(byte[] a, int i)
        {
            return i < a.Length ? a[i] : double.NaN;
        }

        private static int ByteOrZero(byte[] a, int i)
        {
            return i < a.Length ? a[i] : 0;
        }

        private bool ExecuteCommand(int howManyArgs, byte[] command, bool keepStack = false)
        {
            int stackLength = Stack.Count;
            if (howManyArgs > stackLength) return true;
            int start = stackLength - howManyArgs;
            for (int i = start; i < stackLength; i++)
            {
                double value = Stack[i];
                if (!double.IsNaN(value) && !double.IsInfinity(value) && value == Math.Floor(value))
                {
                    int iv = JsNumber.ToInt32(value);
                    Output.Add(28);
                    Output.Add((byte)((iv >> 8) & 0xff));
                    Output.Add((byte)(iv & 0xff));
                }
                else
                {
                    // fixed point
                    int fixedValue = JsNumber.ToInt32(65536 * value);
                    Output.Add(255);
                    Output.Add((byte)((fixedValue >> 24) & 0xff));
                    Output.Add((byte)((fixedValue >> 16) & 0xff));
                    Output.Add((byte)((fixedValue >> 8) & 0xff));
                    Output.Add((byte)(fixedValue & 0xff));
                }
            }
            Output.AddRange(command);
            if (keepStack) Stack.RemoveRange(start, howManyArgs);
            else Stack.Clear();
            return Output.Count > MaxCharstringLength;
        }
    }

    /// <summary>
    /// Type1Parser encapsulates the code needed for parsing a Type 1 font program. Some of its logic depends on the Type 2
    /// charstrings structure. This doesn't really parse the font since that would require evaluation of PostScript, but it
    /// is possible in most cases to extract what we need without a full parse.
    /// </summary>
    public class Type1Parser
    {
        // Decrypt a sequence of ciphertext bytes to produce the original sequence of plaintext bytes. The key is for
        // decrypting the eexec block or for decoding charStrings.
        private const int EexecEncryptKey = 55665;
        private const int CharStrsEncryptKey = 4330;

        private static readonly Regex DigitsOnly = new Regex(@"^\d+$", RegexOptions.CultureInvariant);

        private BaseStream _stream;
        private readonly bool _seacAnalysisEnabled;
        private int _currentChar;

        public Type1Parser(BaseStream stream, bool encrypted, bool seacAnalysisEnabled)
        {
            if (encrypted)
            {
                byte[] data = stream.GetBytes();
                bool isBinary = !((IsHexDigit(At(data, 0)) || CoreUtils.IsWhiteSpace(At(data, 0))) &&
                    IsHexDigit(At(data, 1)) && IsHexDigit(At(data, 2)) && IsHexDigit(At(data, 3)) &&
                    IsHexDigit(At(data, 4)) && IsHexDigit(At(data, 5)) && IsHexDigit(At(data, 6)) && IsHexDigit(At(data, 7)));
                stream = new Core.Stream(isBinary ? Decrypt(data, EexecEncryptKey, 4) : DecryptAscii(data, EexecEncryptKey, 4));
            }
            _seacAnalysisEnabled = seacAnalysisEnabled;

            _stream = stream;
            NextChar();
        }

        private static int At(byte[] data, int i)
        {
            return i < data.Length ? data[i] : -1;
        }

        private static bool IsHexDigit(int code)
        {
            return (code >= 48 && code <= 57) || // '0'-'9'
                (code >= 65 && code <= 70) || // 'A'-'F'
                (code >= 97 && code <= 102); // 'a'-'f'
        }

        private static bool IsSpecial(int c)
        {
            return c == 0x2f || c == 0x5b || c == 0x5d || c == 0x7b || c == 0x7d || c == 0x28 || c == 0x29; // / [ ] { } ( )
        }

        public static byte[] Decrypt(byte[] data, int key, double discardNumber)
        {
            if (double.IsNaN(discardNumber) || discardNumber >= data.Length) return new byte[0];
            int discard = discardNumber < 0 ? 0 : (int)discardNumber;
            const int c1 = 52845, c2 = 22719;
            int r = key;
            int i, j;
            unchecked
            {
                for (i = 0; i < discard; i++) r = ((data[i] + r) * c1 + c2) & 0xffff;
                int count = data.Length - discard;
                var decrypted = new byte[count];
                for (i = discard, j = 0; j < count; i++, j++)
                {
                    int value = data[i];
                    decrypted[j] = (byte)(value ^ (r >> 8));
                    r = ((value + r) * c1 + c2) & 0xffff;
                }
                return decrypted;
            }
        }

        public static byte[] DecryptAscii(byte[] data, int key, int discardNumber)
        {
            const int c1 = 52845, c2 = 22719;
            int r = key;
            int count = data.Length;
            int maybeLength = (int)((uint)count >> 1);
            var decrypted = new byte[maybeLength];
            int digit1 = -1;
            int i, j;
            unchecked
            {
                for (i = 0, j = 0; i < count; i++)
                {
                    int digit = Lexer.ToHexDigit(data[i]);
                    if (digit < 0) continue;
                    if (digit1 < 0)
                    {
                        digit1 = digit;
                        continue;
                    }
                    int value = (digit1 << 4) | digit;
                    digit1 = -1;
                    decrypted[j++] = (byte)(value ^ (r >> 8));
                    r = ((value + r) * c1 + c2) & 0xffff;
                }
            }
            int start = Math.Min(discardNumber, j);
            var result = new byte[Math.Max(j - start, 0)];
            Buffer.BlockCopy(decrypted, start, result, 0, result.Length);
            return result;
        }

        public double[] ReadNumberArray()
        {
            GetToken(); // read '[' or '{' (arrays can start with either)
            var array = new List<double>();
            while (true)
            {
                string token = GetToken();
                if (token == null || token == "]" || token == "}") break;
                array.Add(JsNumber.ParseFloat(token));
            }
            return array.ToArray();
        }

        public double ReadNumber()
        {
            string token = GetToken();
            return token == null ? 0 : JsNumber.ParseFloat(token);
        }

        public int ReadInt()
        {
            string token = GetToken();
            return token == null ? 0 : JsNumber.ParseIntTruncated(token);
        }

        public double ReadBoolean()
        {
            string token = GetToken();
            // Use 1 and 0 since that's what type2 charstrings use.
            return token == "true" ? 1 : 0;
        }

        private int NextChar()
        {
            return _currentChar = _stream.GetByte();
        }

        private int PrevChar()
        {
            _stream.Skip(-2);
            return _currentChar = _stream.GetByte();
        }

        public string GetToken()
        {
            // Eat whitespace and comments.
            bool comment = false;
            int ch = _currentChar;
            while (true)
            {
                if (ch == -1) return null;

                if (comment)
                {
                    if (ch == 0x0a || ch == 0x0d) comment = false;
                }
                else if (ch == 0x25) // '%'
                {
                    comment = true;
                }
                else if (!CoreUtils.IsWhiteSpace(ch))
                {
                    break;
                }
                ch = NextChar();
            }
            if (IsSpecial(ch))
            {
                NextChar();
                return ((char)ch).ToString();
            }
            var token = new StringBuilder();
            do
            {
                token.Append((char)ch);
                ch = NextChar();
            } while (ch >= 0 && !CoreUtils.IsWhiteSpace(ch) && !IsSpecial(ch));
            return token.ToString();
        }

        private byte[] ReadCharStrings(byte[] bytes, double lenIV)
        {
            // This isn't in the spec, but Adobe's tx program handles -1 as plain text.
            return lenIV == -1 ? bytes : Decrypt(bytes, CharStrsEncryptKey, lenIV);
        }

        private static double GetLenIV(Dictionary<string, object> privateData)
        {
            object v;
            return privateData.TryGetValue("lenIV", out v) && v is double ? (double)v : double.NaN;
        }

        private static void SetSubr(List<byte[]> subrs, int index, byte[] encoded)
        {
            // Indexes outside this range are not array elements in the JS original.
            if (index < 0 || index > 0xfffff) return;
            while (subrs.Count <= index) subrs.Add(null);
            subrs[index] = encoded;
        }

        private sealed class RawGlyph
        {
            public string Glyph;
            public byte[] Encoded;
        }

        /// <summary>
        /// Returns the Subrs and CharStrings extracted from an eexec encrypted block of data (this parser must have been
        /// created with <c>encrypted</c> set). The Subrs list of the result is empty, as in pdf.js: the Type 1 subroutines
        /// are inlined while converting the charstrings.
        /// </summary>
        public Type1FontProgram ExtractFontProgram(FontProperties properties)
        {
            BaseStream stream = _stream;

            var subrs = new List<byte[]>();
            var charstrings = new List<RawGlyph>();
            var privateData = new Dictionary<string, object>();
            privateData["lenIV"] = 4.0;
            var program = new Type1FontProgram { PrivateData = privateData };
            string token;
            int length;
            byte[] data;
            // Some fonts (e.g. those embedded in issue18548.pdf) define a second `/Subrs` and `/CharStrings` block that the
            // PostScript runtime selects conditionally (e.g. high-resolution variants). Testing with other viewers shows
            // that none of them actually use these conditional blocks, so we can "safely" ignore them.
            bool subrsParsed = false;
            bool charStringsParsed = false;
            while ((token = GetToken()) != null)
            {
                if (token != "/") continue;
                token = GetToken();
                switch (token)
                {
                    case "CharStrings":
                        if (charStringsParsed) break;
                        charStringsParsed = true;
                        // The number immediately following CharStrings must be greater or equal to the number of CharStrings.
                        GetToken();
                        GetToken(); // read in 'dict'
                        GetToken(); // read in 'dup'
                        GetToken(); // read in 'begin'
                        while (true)
                        {
                            token = GetToken();
                            if (token == null || token == "end") break;

                            if (token != "/") continue;
                            string glyph = GetToken();
                            length = ReadInt();
                            GetToken(); // read in 'RD' or '-|'
                            data = length > 0 ? stream.GetBytes(length) : new byte[0];
                            byte[] encoded = ReadCharStrings(data, GetLenIV(privateData));
                            NextChar();
                            token = GetToken(); // read in 'ND' or '|-'
                            if (token == "noaccess")
                            {
                                GetToken(); // read in 'def'
                            }
                            else if (token == "/")
                            {
                                // The expected 'ND' or '|-' token is missing, avoid swallowing the start of the next glyph
                                // (fixes issue14462_reduced.pdf).
                                PrevChar();
                            }
                            charstrings.Add(new RawGlyph { Glyph = glyph, Encoded = encoded });
                        }
                        break;
                    case "Subrs":
                        if (subrsParsed) break;
                        subrsParsed = true;
                        ReadInt(); // num
                        GetToken(); // read in 'array'
                        while (GetToken() == "dup")
                        {
                            int index = ReadInt();
                            length = ReadInt();
                            GetToken(); // read in 'RD' or '-|'
                            data = length > 0 ? stream.GetBytes(length) : new byte[0];
                            byte[] encoded = ReadCharStrings(data, GetLenIV(privateData));
                            NextChar();
                            token = GetToken(); // read in 'NP' or '|'
                            if (token == "noaccess") GetToken(); // read in 'put'
                            SetSubr(subrs, index, encoded);
                        }
                        break;
                    case "BlueValues":
                    case "OtherBlues":
                    case "FamilyBlues":
                    case "FamilyOtherBlues":
                        // *Blue* values may contain invalid data: disables reading of those values when hinting is
                        // disabled (they are parsed to advance the stream, but not stored).
                        ReadNumberArray();
                        break;
                    case "StemSnapH":
                    case "StemSnapV":
                        privateData[token] = ReadNumberArray();
                        break;
                    case "StdHW":
                    case "StdVW":
                    {
                        double[] arr = ReadNumberArray();
                        // `[0]` of an empty array is undefined in pdf.js; nothing is stored for it here.
                        if (arr.Length > 0) privateData[token] = arr[0];
                        break;
                    }
                    case "BlueShift":
                    case "lenIV":
                    case "BlueFuzz":
                    case "BlueScale":
                    case "LanguageGroup":
                        privateData[token] = ReadNumber();
                        break;
                    case "ExpansionFactor":
                    {
                        // Firefox doesn't render correctly a font with a null factor on Windows (see issue 15289), hence we
                        // just reset it to its default value (0.06).
                        double n = ReadNumber();
                        privateData[token] = n == 0 || double.IsNaN(n) ? 0.06 : n;
                        break;
                    }
                    case "ForceBold":
                        privateData[token] = ReadBoolean();
                        break;
                }
            }

            foreach (RawGlyph raw in charstrings)
            {
                var charString = new Type1CharString();
                bool error = charString.Convert(raw.Encoded, subrs, _seacAnalysisEnabled);
                // It seems when FreeType encounters an error while evaluating a glyph that it completely ignores the glyph
                // so we'll mimic that behaviour here and put an endchar to make the validator happy.
                byte[] output = !error ? charString.Output.ToArray() : new byte[] { 14 };
                var charStringObject = new Type1Glyph
                {
                    GlyphName = raw.Glyph,
                    Charstring = output,
                    Width = charString.Width,
                    Lsb = charString.Lsb,
                    Seac = charString.Seac,
                };
                if (raw.Glyph == ".notdef")
                {
                    // Make sure .notdef is at index zero (issue #11477).
                    program.Charstrings.Insert(0, charStringObject);
                }
                else
                {
                    program.Charstrings.Add(charStringObject);
                }

                // Attempt to replace missing widths, from the font dictionary /Widths entry, with ones from the font data
                // (fixes issue11150_reduced.pdf).
                if (properties.BuiltInEncoding != null)
                {
                    int index = Array.IndexOf(properties.BuiltInEncoding, raw.Glyph);
                    if (index > -1 && !properties.Widths.ContainsKey(index) && index >= properties.FirstChar && index <= properties.LastChar)
                    {
                        properties.Widths[index] = charString.Width;
                    }
                }
            }

            return program;
        }

        private static string TokenAt(List<string> tokens, int fromEnd)
        {
            int i = tokens.Count - fromEnd;
            return i >= 0 && i < tokens.Count ? tokens[i] : null;
        }

        private static uint ReadUint(byte[] binary, int offset, int byteCount)
        {
            uint n = 0;
            for (int i = 0; i < byteCount; i++)
            {
                int p = offset + i;
                n = unchecked((n << 8) | (p >= 0 && p < binary.Length ? binary[p] : (uint)0));
            }
            return n;
        }

        /// <summary>
        /// Returns the Subrs and CharStrings extracted from a CID-keyed Type 1 font program (Adobe TechNote 5014,
        /// CIDFontType 0), or null when the data is not usable. The stream must start at the PostScript header.
        /// Only single-FDArray fonts are supported.
        /// </summary>
        public Type1FontProgram ExtractCidKeyedFontProgram(FontProperties properties)
        {
            BaseStream stream = _stream;
            var privateData = new Dictionary<string, object>();
            privateData["lenIV"] = 4.0;
            var program = new Type1FontProgram { PrivateData = privateData };

            int cidCount = 0;
            int cidMapOffset = -1;
            int fdBytes = 1;
            int gdBytes = 0;
            int subrMapOffset = -1;
            int sdBytes = 0;
            int subrCount = 0;
            int startDataLength = 0;
            bool startDataIsHex = false;
            bool foundStartData = false;
            var previousTokens = new List<string>();

            Action<string> rememberToken = value =>
            {
                previousTokens.Add(value);
                if (previousTokens.Count > 4) previousTokens.RemoveAt(0);
            };

            string token;
            while ((token = GetToken()) != null)
            {
                if (token == "StartData")
                {
                    string dataType = TokenAt(previousTokens, 3);
                    string dataLength = TokenAt(previousTokens, 1);
                    if (TokenAt(previousTokens, 4) != "(" || TokenAt(previousTokens, 2) != ")" ||
                        (dataType != "Binary" && dataType != "Hex") || dataLength == null || !DigitsOnly.IsMatch(dataLength))
                    {
                        return null;
                    }
                    startDataLength = JsNumber.ParseIntTruncated(dataLength);
                    if (startDataLength <= 0) return null;
                    startDataIsHex = dataType == "Hex";
                    foundStartData = true;
                    break;
                }
                rememberToken(token);
                if (token != "/") continue;
                token = GetToken();
                rememberToken(token);
                switch (token)
                {
                    case "FontMatrix":
                        properties.FontMatrix = ReadNumberArray();
                        break;
                    case "FontBBox":
                    {
                        double[] fontBBox = ReadNumberArray();
                        properties.Ascent = Math.Max(Item(fontBBox, 3), Item(fontBBox, 1));
                        properties.Descent = Math.Min(Item(fontBBox, 1), Item(fontBBox, 3));
                        properties.AscentScaled = true;
                        break;
                    }
                    case "CIDCount":
                        cidCount = ReadInt();
                        break;
                    case "CIDMapOffset":
                        cidMapOffset = ReadInt();
                        break;
                    case "FDBytes":
                        fdBytes = ReadInt();
                        break;
                    case "GDBytes":
                        gdBytes = ReadInt();
                        break;
                    case "SubrMapOffset":
                        subrMapOffset = ReadInt();
                        break;
                    case "SDBytes":
                        sdBytes = ReadInt();
                        break;
                    case "SubrCount":
                        subrCount = ReadInt();
                        break;
                    case "BlueValues":
                    case "OtherBlues":
                    case "FamilyBlues":
                    case "FamilyOtherBlues":
                        // *Blue* values are skipped while hinting is disabled.
                        ReadNumberArray();
                        break;
                    case "StemSnapH":
                    case "StemSnapV":
                        privateData[token] = ReadNumberArray();
                        break;
                    case "StdHW":
                    case "StdVW":
                    {
                        double[] arr = ReadNumberArray();
                        if (arr.Length > 0) privateData[token] = arr[0];
                        break;
                    }
                    case "BlueShift":
                    case "lenIV":
                    case "BlueFuzz":
                    case "BlueScale":
                    case "LanguageGroup":
                        privateData[token] = ReadNumber();
                        break;
                    case "ExpansionFactor":
                    {
                        double n = ReadNumber();
                        privateData[token] = n == 0 || double.IsNaN(n) ? 0.06 : n;
                        break;
                    }
                    case "ForceBold":
                        privateData[token] = ReadBoolean();
                        break;
                }
            }

            if (!foundStartData || cidCount <= 0 || cidMapOffset < 0 || fdBytes < 0 || fdBytes > 4 || gdBytes < 1 || gdBytes > 4)
            {
                return null;
            }

            // After "StartData", currentChar is the single separator byte (typically a space); the next byte starts the
            // binary block. `startDataLength` is only an upper bound: some generators (see issue 15292) write a wrong value,
            // and the buffer is also untrusted PostScript input -- cap to the stream's remaining bytes before allocating.
            int maxLength = stream.End - stream.Pos;
            if (startDataLength > maxLength)
            {
                if (!startDataIsHex)
                {
                    startDataLength = maxLength;
                }
                else if (startDataLength > 2L * maxLength)
                {
                    // Hex needs ~2 chars per output byte; anything larger is impossible.
                    return null;
                }
            }
            byte[] binary = stream.GetBytes(startDataIsHex ? 0 : startDataLength);
            if (startDataIsHex)
            {
                var decoded = new byte[startDataLength];
                int digit1 = -1, j = 0;
                for (int i = 0, ii = binary.Length; i < ii && j < startDataLength; i++)
                {
                    int digit = Lexer.ToHexDigit(binary[i]);
                    if (digit < 0) continue;
                    if (digit1 < 0)
                    {
                        digit1 = digit;
                        continue;
                    }
                    decoded[j++] = (byte)((digit1 << 4) | digit);
                    digit1 = -1;
                }
                if (j != startDataLength) return null;
                binary = decoded;
            }
            double lenIV = GetLenIV(privateData);
            int cidEntrySize = fdBytes + gdBytes;
            var subrs = new List<byte[]>();

            if ((long)cidMapOffset + (long)(cidCount + 1) * cidEntrySize > binary.Length ||
                (subrCount > 0 &&
                    (subrMapOffset < 0 || sdBytes < 1 || sdBytes > 4 ||
                        (long)subrMapOffset + (long)(subrCount + 1) * sdBytes > binary.Length)))
            {
                return null;
            }

            if (fdBytes > 0)
            {
                // Only single-FDArray fonts are supported here. Reject CID-keyed fonts that actually select multiple font
                // dictionaries, since each FD can define different private data and subroutines.
                for (int cid = 0; cid < cidCount; cid++)
                {
                    if (ReadUint(binary, cidMapOffset + cid * cidEntrySize, fdBytes) != 0) return null;
                }
            }

            if (subrCount > 0)
            {
                var subrOffsets = new long[subrCount + 1];
                for (int i = 0; i <= subrCount; i++) subrOffsets[i] = ReadUint(binary, subrMapOffset + i * sdBytes, sdBytes);
                for (int i = 0; i < subrCount; i++)
                {
                    long start = subrOffsets[i];
                    long end = subrOffsets[i + 1];
                    if (end > binary.Length || end < start)
                    {
                        subrs.Add(new byte[0]);
                        continue;
                    }
                    subrs.Add(ReadCharStrings(Slice(binary, (int)start, (int)end), lenIV));
                }
            }

            var charstrings = new List<Type1Glyph>();
            long prevOffset = ReadUint(binary, cidMapOffset + fdBytes, gdBytes);
            for (int cid = 0; cid < cidCount; cid++)
            {
                long nextOffset = ReadUint(binary, cidMapOffset + (cid + 1) * cidEntrySize + fdBytes, gdBytes);
                string glyphName = cid == 0 ? ".notdef" : "cid" + cid.ToString(CultureInfo.InvariantCulture);
                if (nextOffset > prevOffset && nextOffset <= binary.Length)
                {
                    byte[] encoded = ReadCharStrings(Slice(binary, (int)prevOffset, (int)nextOffset), lenIV);
                    var charString = new Type1CharString();
                    bool error = charString.Convert(encoded, subrs, _seacAnalysisEnabled);
                    charstrings.Add(new Type1Glyph
                    {
                        GlyphName = glyphName,
                        Charstring = error ? new byte[] { 14 } : charString.Output.ToArray(),
                        Width = charString.Width,
                        Lsb = charString.Lsb,
                        Seac = charString.Seac,
                    });
                }
                else
                {
                    // Empty intervals should select CID 0's notdef glyph, while still keeping the slot so the CID-to-GID
                    // mapping stays aligned.
                    Type1Glyph notDef = charstrings.Count > 0 ? charstrings[0] : null;
                    charstrings.Add(new Type1Glyph
                    {
                        GlyphName = glyphName,
                        Charstring = notDef != null ? (byte[])notDef.Charstring.Clone() : new byte[] { 0x8b, 0x0e }, // 0 endchar
                        Width = notDef != null ? notDef.Width : 0,
                        Lsb = notDef != null ? notDef.Lsb : 0,
                    });
                }
                prevOffset = nextOffset;
            }
            program.Subrs = subrs;
            program.Charstrings = charstrings;
            return program;
        }

        private static double Item(double[] a, int i)
        {
            return i < a.Length ? a[i] : double.NaN;
        }

        private static byte[] Slice(byte[] a, int start, int end)
        {
            var r = new byte[Math.Max(end - start, 0)];
            if (r.Length > 0) Buffer.BlockCopy(a, start, r, 0, r.Length);
            return r;
        }

        /// <summary>Reads the unencrypted header of a Type 1 font: /FontMatrix, /Encoding and /FontBBox.</summary>
        public void ExtractFontHeader(FontProperties properties)
        {
            string token;
            while ((token = GetToken()) != null)
            {
                if (token != "/") continue;
                token = GetToken();
                switch (token)
                {
                    case "FontMatrix":
                        properties.FontMatrix = ReadNumberArray();
                        break;
                    case "Encoding":
                    {
                        string encodingArg = GetToken();
                        string[] encoding;
                        if (encodingArg == null || !DigitsOnly.IsMatch(encodingArg))
                        {
                            // encoding name is specified
                            encoding = FontsUtils.GetEncoding(encodingArg);
                        }
                        else
                        {
                            var list = new List<string>();
                            int size = JsNumber.ParseIntTruncated(encodingArg);
                            GetToken(); // read in 'array'

                            for (int j = 0; j < size; j++)
                            {
                                token = GetToken();
                                // skipping till first dup or def (e.g. ignoring for statement)
                                while (token != "dup" && token != "def")
                                {
                                    token = GetToken();
                                    if (token == null) return; // invalid header
                                }
                                if (token == "def") break; // read all array data
                                int index = ReadInt();
                                GetToken(); // read in '/'
                                string glyph = GetToken();
                                // Indexes outside this range are not array elements in the JS original.
                                if (index >= 0 && index <= 0xffff) CffUtil.SetAt(list, index, glyph);
                                GetToken(); // read the in 'put'
                            }
                            encoding = list.ToArray();
                        }
                        properties.BuiltInEncoding = encoding;
                        break;
                    }
                    case "FontBBox":
                    {
                        double[] fontBBox = ReadNumberArray();
                        // adjusting ascent/descent
                        properties.Ascent = Math.Max(Item(fontBBox, 3), Item(fontBBox, 1));
                        properties.Descent = Math.Min(Item(fontBBox, 1), Item(fontBBox, 3));
                        properties.AscentScaled = true;
                        break;
                    }
                }
            }
        }
    }
}
