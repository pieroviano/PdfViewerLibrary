// Ported from pdf.js src/core/postscript/lexer.js (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PdfViewerLibrary.Engine.Functions
{
    /// <summary>Token ids of the PostScript calculator (Type 4) language (pdf.js <c>TOKEN</c>).</summary>
    internal static class PsToken
    {
        // Structural tokens.
        public const int Number = 0;
        public const int LBrace = 1;
        public const int RBrace = 2;
        public const int True = 3;
        public const int False = 4;
        public const int Add = 5;
        public const int Sub = 6;
        public const int Mul = 7;
        public const int Div = 8;
        public const int IDiv = 9;
        public const int Mod = 10;
        public const int Exp = 11;
        public const int Eq = 12;
        public const int Ne = 13;
        public const int Gt = 14;
        public const int Ge = 15;
        public const int Lt = 16;
        public const int Le = 17;
        public const int And = 18;
        public const int Or = 19;
        public const int Xor = 20;
        public const int BitShift = 21;
        public const int Abs = 22;
        public const int Neg = 23;
        public const int Ceiling = 24;
        public const int Floor = 25;
        public const int Round = 26;
        public const int Truncate = 27;
        public const int Not = 28;
        public const int Sqrt = 29;
        public const int Sin = 30;
        public const int Cos = 31;
        public const int Ln = 32;
        public const int Log = 33;
        public const int Atan = 34;
        public const int Cvi = 35;
        public const int Cvr = 36;
        public const int Dup = 37;
        public const int Exch = 38;
        public const int Pop = 39;
        public const int Copy = 40;
        public const int Index = 41;
        public const int Roll = 42;
        public const int If = 43;
        public const int IfElse = 44;
        public const int Eof = 45;
        // Synthetic (optimizer only, never emitted by the lexer).
        public const int Min = 46;
        public const int Max = 47;
    }

    internal sealed class PsTokenInfo
    {
        public PsTokenInfo(int id, double number)
        {
            Id = id;
            Number = number;
        }

        public PsTokenInfo(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public int Id { get; private set; }

        /// <summary>The value of a number token.</summary>
        public double Number { get; private set; }

        /// <summary>The operator name of a keyword token; null for structural tokens.</summary>
        public string Name { get; private set; }
    }

    /// <summary>Tokenizer of Type 4 function bodies (pdf.js <c>postscript/lexer.js</c> <c>Lexer</c>).</summary>
    internal sealed class PostScriptLexer
    {
        private static readonly Dictionary<string, PsTokenInfo> OperatorSingletons = BuildOperators();
        private static readonly PsTokenInfo LBraceToken = new PsTokenInfo(PsToken.LBrace, (string)null);
        private static readonly PsTokenInfo RBraceToken = new PsTokenInfo(PsToken.RBrace, (string)null);
        private static readonly PsTokenInfo EofToken = new PsTokenInfo(PsToken.Eof, (string)null);

        // Sticky patterns: \G anchors the match at the start offset.
        private static readonly Regex NumberPattern = new Regex(
            @"\G[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)(?:[eE][+-]?[0-9]+)?", RegexOptions.CultureInvariant);
        private static readonly Regex IdentifierPattern = new Regex(@"\G[a-z]+", RegexOptions.CultureInvariant);

        private readonly string _data;
        private readonly int _len;
        private int _pos;

        public PostScriptLexer(string data)
        {
            _data = data;
            _len = data.Length;
        }

        private static Dictionary<string, PsTokenInfo> BuildOperators()
        {
            string[] names =
            {
                "true", "false", "add", "sub", "mul", "div", "idiv", "mod", "exp", "eq", "ne", "gt", "ge", "lt", "le",
                "and", "or", "xor", "bitshift", "abs", "neg", "ceiling", "floor", "round", "truncate", "not", "sqrt",
                "sin", "cos", "ln", "log", "atan", "cvi", "cvr", "dup", "exch", "pop", "copy", "index", "roll", "if",
                "ifelse"
            };
            var map = new Dictionary<string, PsTokenInfo>();
            for (int i = 0; i < names.Length; i++) map[names[i]] = new PsTokenInfo(PsToken.True + i, names[i]);
            return map;
        }

        // Skip a % comment, advancing past the next \n or \r (or to EOF).
        private void SkipComment()
        {
            int lf = _data.IndexOf('\n', _pos);
            int cr = _data.IndexOf('\r', _pos);
            int eol = Math.Min(lf < 0 ? _len : lf, cr < 0 ? _len : cr);
            _pos = Math.Min(eol + 1, _len);
        }

        private PsTokenInfo GetNumber()
        {
            Match match = NumberPattern.Match(_data, _pos);
            if (!match.Success)
            {
                _pos++;
                return new PsTokenInfo(PsToken.Number, 0.0);
            }
            double number;
            if (!double.TryParse(match.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
                || double.IsInfinity(number) || double.IsNaN(number))
            {
                number = 0;
            }
            _pos += match.Length;
            return new PsTokenInfo(PsToken.Number, number);
        }

        private PsTokenInfo GetOperator()
        {
            Match match = IdentifierPattern.Match(_data, _pos);
            if (!match.Success)
            {
                _pos++;
                return new PsTokenInfo(PsToken.Number, 0.0);
            }
            _pos += match.Length;
            PsTokenInfo token;
            return OperatorSingletons.TryGetValue(match.Value, out token) ? token : new PsTokenInfo(PsToken.Number, 0.0);
        }

        /// <summary>The next token; an end-of-input token at the end.</summary>
        public PsTokenInfo Next()
        {
            while (_pos < _len)
            {
                char ch = _data[_pos++];
                switch (ch)
                {
                    case '\0':
                    case '\t':
                    case '\n':
                    case '\f':
                    case '\r':
                    case ' ':
                        break;
                    case '%':
                        SkipComment();
                        break;
                    case '{':
                        return LBraceToken;
                    case '}':
                        return RBraceToken;
                    case '+':
                    case '-':
                    case '.':
                        _pos--;
                        return GetNumber();
                    default:
                        if (ch >= '0' && ch <= '9')
                        {
                            _pos--;
                            return GetNumber();
                        }
                        if (ch >= 'a' && ch <= 'z')
                        {
                            _pos--;
                            return GetOperator();
                        }
                        return new PsTokenInfo(PsToken.Number, 0.0);
                }
            }
            return EofToken;
        }
    }
}
