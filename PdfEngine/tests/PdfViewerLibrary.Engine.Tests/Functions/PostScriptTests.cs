using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Functions
{
    /// <summary>Lexer, parser and interpreter of PostScript Type 4 functions (cases from pdf.js postscript_spec.js).</summary>
    public class PostScriptTests
    {
        private static List<int> TokenIds(string src)
        {
            var lexer = new PostScriptLexer(src);
            var ids = new List<int>();
            PsTokenInfo tok;
            while ((tok = lexer.Next()).Id != PsToken.Eof) ids.Add(tok.Id);
            return ids;
        }

        // Lexer.

        [Fact]
        public void Lexer_TokenizesNumbers()
        {
            var lexer = new PostScriptLexer("3 -1.5 +0.5 .25 1.5e3");
            var values = new List<double>();
            PsTokenInfo tok;
            while ((tok = lexer.Next()).Id != PsToken.Eof) values.Add(tok.Number);
            Assert.Equal(new[] { 3, -1.5, 0.5, 0.25, 1500 }, values);
        }

        [Fact]
        public void Lexer_TokenizesBraces()
        {
            Assert.Equal(new[] { PsToken.LBrace, PsToken.RBrace }, TokenIds("{ }"));
        }

        [Fact]
        public void Lexer_TokenizesAllOperatorKeywords()
        {
            string ops = "abs add and atan bitshift ceiling copy cos cvi cvr div dup eq exch " +
                "exp false floor ge gt idiv if ifelse index le ln log lt mod mul ne " +
                "neg not or pop roll round sin sqrt sub true truncate xor";
            List<int> ids = TokenIds(ops);
            Assert.Equal(ops.Split(' ').Length, ids.Count);
            foreach (int id in ids)
            {
                Assert.True(id > PsToken.RBrace && id < PsToken.Eof);
            }
        }

        [Fact]
        public void Lexer_SkipsCommentsAndWhitespace()
        {
            Assert.Equal(new[] { PsToken.LBrace, PsToken.Add, PsToken.RBrace }, TokenIds("{ % comment\nadd }"));
            Assert.Equal(new[] { PsToken.Add }, TokenIds("  \t\n\r\fadd"));
            Assert.Equal(new[] { PsToken.Add }, TokenIds("% only a comment\radd"));
            Assert.Empty(TokenIds("% unterminated"));
        }

        [Fact]
        public void Lexer_OperatorTokensCarryTheirNameAndAreSingletons()
        {
            PsTokenInfo tok = new PostScriptLexer("mul").Next();
            Assert.Equal(PsToken.Mul, tok.Id);
            Assert.Equal("mul", tok.Name);
            Assert.Same(new PostScriptLexer("add").Next(), new PostScriptLexer("add").Next());
        }

        [Theory]
        [InlineData("foo")]
        [InlineData("1e999")]
        [InlineData("@")]
        [InlineData("+")]
        [InlineData("-")]
        public void Lexer_ReturnsNumberZeroForInvalidInput(string text)
        {
            PsTokenInfo tok = new PostScriptLexer(text).Next();
            Assert.Equal(PsToken.Number, tok.Id);
            Assert.Equal(0, tok.Number);
        }

        [Fact]
        public void Lexer_AdvancesPastInvalidTokens()
        {
            string[] data = { "+", "foo", "-", "bar", "1e999", "baz" };
            var lexer = new PostScriptLexer(string.Join(" ", data));
            foreach (string unused in data)
            {
                PsTokenInfo tok = lexer.Next();
                Assert.Equal(PsToken.Number, tok.Id);
                Assert.Equal(0, tok.Number);
            }
            PsTokenInfo eof = lexer.Next();
            Assert.Equal(PsToken.Eof, eof.Id);
            Assert.Null(eof.Name);
        }

        // Parser.

        [Fact]
        public void Parser_ParsesAnEmptyProgram()
        {
            PsProgram prog = PostScriptParser.ParseFunction("{ }");
            Assert.Empty(prog.Body.Instructions);
        }

        [Fact]
        public void Parser_ParsesNumbersAndOperators()
        {
            List<PsNode> instrs = PostScriptParser.ParseFunction("{ 1 2.5 -3 }").Body.Instructions;
            Assert.Equal(3, instrs.Count);
            Assert.Equal(new[] { 1, 2.5, -3 },
                new[] { ((PsNumber)instrs[0]).Value, ((PsNumber)instrs[1]).Value, ((PsNumber)instrs[2]).Value });

            instrs = PostScriptParser.ParseFunction("{ add mul sub }").Body.Instructions;
            Assert.Equal(new[] { PsToken.Add, PsToken.Mul, PsToken.Sub },
                new[] { ((PsOperator)instrs[0]).Op, ((PsOperator)instrs[1]).Op, ((PsOperator)instrs[2]).Op });
        }

        [Fact]
        public void Parser_ParsesIfAndIfElse()
        {
            PsNode last = PostScriptParser.ParseFunction("{ 0.5 gt { pop 1 } if }").Body.Instructions[2];
            Assert.IsType<PsIf>(last);
            Assert.Equal(2, ((PsIf)last).Then.Instructions.Count);

            last = PostScriptParser.ParseFunction("{ 0.5 gt { 2 mul } { 0.5 mul } ifelse }").Body.Instructions[2];
            var ie = Assert.IsType<PsIfElse>(last);
            Assert.Equal(2, ((PsNumber)ie.Then.Instructions[0]).Value);
            Assert.Equal(0.5, ((PsNumber)ie.Otherwise.Instructions[0]).Value);
        }

        [Fact]
        public void Parser_RejectsStandaloneIf()
        {
            var ex = Assert.Throws<FormatError>(() => PostScriptParser.ParseFunction("{ 1 if }"));
            Assert.Equal("PostScript function: unexpected 'if' operator.", ex.Message);
        }

        [Fact]
        public void Parser_IgnoresContentAfterTheClosingBrace()
        {
            PostScriptParser.ParseFunction("{ add } add");
        }

        [Fact]
        public void Parser_RejectsAFirstTokenThatIsNotALeftBrace()
        {
            var ex = Assert.Throws<FormatError>(() => PostScriptParser.ParseFunction("add }"));
            Assert.Equal("PostScript function: expected token id 1, got 5.", ex.Message);
        }

        [Fact]
        public void Parser_RejectsAProcedureWithoutIf()
        {
            var ex = Assert.Throws<FormatError>(() => PostScriptParser.ParseFunction("{ { 1 } add }"));
            Assert.Equal("PostScript function: a procedure block must be followed by 'if' or '{\u2026} ifelse'.", ex.Message);
        }

        [Fact]
        public void Parser_RejectsProceduresNestedTooDeeply()
        {
            Func<int, string> nested = n => "{ " + Repeat("true { ", n) + Repeat("} if ", n) + "}";
            PostScriptParser.ParseFunction(nested(1000));
            var ex = Assert.Throws<FormatError>(() => PostScriptParser.ParseFunction(nested(1001)));
            Assert.Equal("PostScript function: procedures are nested too deeply.", ex.Message);
        }

        [Fact]
        public void Parser_RejectsAnUnterminatedProgram()
        {
            Assert.Throws<FormatError>(() => PostScriptParser.ParseFunction("{ 1 2 add"));
        }

        private static string Repeat(string s, int n)
        {
            return new StringBuilder().Insert(0, s, n).ToString();
        }

        // Interpreter.

        private static double[] Run(string src, double[] domain, double[] range, params double[] args)
        {
            PdfFunctionEvaluator fn = PostScriptEvaluator.Build(src, domain, range);
            var dest = new double[range.Length >> 1];
            fn(args, 0, dest, 0);
            return dest;
        }

        private static double Run1(string src, double[] domain, double[] range, params double[] args)
        {
            return Run(src, domain, range, args)[0];
        }

        private static readonly double[] Unit = { 0, 1 };
        private static readonly double[] Unit2 = { 0, 1, 0, 1 };

        private static void Close(double expected, double actual, int digits = 9)
        {
            Assert.Equal(expected, actual, digits);
        }

        [Fact]
        public void Arithmetic()
        {
            Close(1.0, Run1("{ add }", Unit2, new double[] { 0, 2 }, 0.3, 0.7));
            Close(0.5, Run1("{ sub }", Unit2, Unit, 0.8, 0.3));
            Close(0.2, Run1("{ 0.5 mul }", Unit, Unit, 0.4));
            Close(2, Run1("{ div }", new double[] { 0, 10, 0, 10 }, new double[] { 0, 10 }, 6, 3));
            Close(0.5, Run1("{ neg }", new double[] { -1, 1 }, new double[] { -1, 1 }, -0.5));
            Close(0.8, Run1("{ neg abs }", new double[] { -1, 1 }, Unit, -0.8));
            Close(0.7, Run1("{ cvr }", Unit, Unit, 0.7));
        }

        [Fact]
        public void DivisionByZeroGivesZero()
        {
            double[] d = { 0, 10, 0, 10 }, r = { 0, 10 };
            Assert.Equal(0, Run1("{ div }", d, r, 5, 0));
            Assert.Equal(0, Run1("{ idiv }", d, r, 5, 0));
            Assert.Equal(0, Run1("{ mod }", d, r, 5, 0));
            Assert.Equal(0, Run1("{ 0 mod }", new double[] { 0, 10 }, r, 7));
        }

        [Fact]
        public void IntegerDivisionAndModulo()
        {
            Close(3, Run1("{ idiv }", new double[] { 0, 10, 1, 10 }, new double[] { 0, 10 }, 7, 2));
            Assert.Equal(7, Run1("{ 1 idiv }", new double[] { -10, 10 }, new double[] { -10, 10 }, 7.5));
            Assert.Equal(-2, Run1("{ 1 idiv }", new double[] { -10, 10 }, new double[] { -10, 10 }, -2.5));
            Close(1, Run1("{ mod }", new double[] { 0, 10, 1, 10 }, new double[] { 0, 10 }, 7, 3));
            Close(1, Run1("{ 3 mod }", new double[] { 0, 10 }, new double[] { 0, 3 }, 7));
            // The sign follows the dividend, as in JavaScript.
            Assert.Equal(-1, Run1("{ -7 3 mod }", Unit, new double[] { -10, 10 }, 0));
        }

        [Fact]
        public void RoundingAndConversions()
        {
            Close(2, Run1("{ 1.7 add cvi }", new double[] { 0, 2 }, new double[] { 0, 4 }, 0.5));
            Close(1, Run1("{ floor }", new double[] { -2, 2 }, new double[] { -2, 2 }, 1.7));
            Close(2, Run1("{ ceiling }", new double[] { -2, 2 }, new double[] { -2, 2 }, 1.2));
            Close(-1, Run1("{ truncate }", new double[] { -2, 2 }, new double[] { -2, 2 }, -1.9));
            // round is round-half-up.
            double[] d = { -2, 2 };
            Assert.Equal(2, Run1("{ round }", d, d, 1.5));
            Assert.Equal(1, Run1("{ round }", d, d, 0.5));
            Assert.Equal(0, Run1("{ round }", d, d, -0.5));
            Assert.Equal(-1, Run1("{ round }", d, d, -1.5));
        }

        [Fact]
        public void CviWrapsLikeInt32AndMapsNaNToZero()
        {
            double[] d = { -4, 4 };
            Assert.Equal(0, Run1("{ sqrt cvi }", d, new double[] { -10, 10 }, -4));
            double[] range = { -1e12, 1e12 };
            Assert.Equal(1410065408, Run1("{ 1e10 mul cvi }", d, range, 1));
            Assert.Equal(-1410065408, Run1("{ 1e10 mul cvi }", d, range, -1));
            Assert.Equal(0, Run1("{ 1e300 mul 1e300 mul cvi }", d, range, 1));
        }

        [Fact]
        public void MathFunctions()
        {
            Close(3, Run1("{ sqrt }", new double[] { 0, 100 }, new double[] { 0, 10 }, 9));
            Close(1, Run1("{ ln }", new double[] { 0.001, 10 }, new double[] { -10, 10 }, Math.E));
            Close(2, Run1("{ log }", new double[] { 0.001, 1000 }, new double[] { -3, 3 }, 100));
            Close(1024, Run1("{ exp }", new double[] { 0, 10, 0, 10 }, new double[] { 0, 2000 }, 2, 10), 6);
            Close(0.5, Run1("{ -1 exp }", new double[] { 0.1, 10 }, new double[] { 0.1, 10 }, 2));
            Assert.Equal(10, Run1("{ -1 exp }", new double[] { 0, 10 }, new double[] { 0, 10 }, 0));
            Close(2, Run1("{ 0.25 exp }", new double[] { 0, 16 }, new double[] { 0, 2 }, 16));
            Close(1, Run1("{ sin }", new double[] { -360, 360 }, new double[] { -1, 1 }, 90), 10);
            Close(1, Run1("{ cos }", new double[] { -360, 360 }, new double[] { -1, 1 }, 0), 10);
            Assert.Equal(0, Run1("{ sin }", new double[] { 0, 360 }, new double[] { -1, 1 }, 360));
            Assert.Equal(1, Run1("{ cos }", new double[] { 0, 360 }, new double[] { -1, 1 }, 360));
            Close(45, Run1("{ atan }", new double[] { -10, 10, -10, 10 }, new double[] { 0, 360 }, 1, 1), 6);
            Close(225, Run1("{ atan }", new double[] { -10, 10, -10, 10 }, new double[] { 0, 360 }, -1, -1), 6);
        }

        private static double[] Round9(double[] v)
        {
            var r = new double[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = Math.Round(v[i], 9);
            return r;
        }

        [Fact]
        public void StackOperators()
        {
            Close(0.25, Run1("{ dup mul }", Unit, Unit, 0.5));
            Close(2, Run1("{ exch div }", new double[] { 0, 10, 0, 10 }, new double[] { 0, 10 }, 1, 2));
            Close(0.3, Run1("{ pop }", Unit2, Unit, 0.3, 0.7));
            Close(0.8, Run1("{ 1 copy add }", Unit, new double[] { 0, 2 }, 0.4));
            Assert.Equal(new[] { 0.3, 1.0 }, Round9(Run("{ 1 index add }", Unit2, new double[] { 0, 1, 0, 2 }, 0.3, 0.7)));
            Assert.Equal(new[] { 0.7, 0.3 }, Run("{ 2 1 roll }", Unit2, Unit2, 0.3, 0.7));
            double[] d3 = { 0, 1, 0, 1, 0, 1 };
            Assert.Equal(new[] { 0.3, 0.1, 0.2 }, Run("{ 3 1 roll }", d3, d3, 0.1, 0.2, 0.3));
            Assert.Equal(new[] { 0.2, 0.3, 0.1 }, Run("{ 3 -1 roll }", d3, d3, 0.1, 0.2, 0.3));
            Assert.Equal(new[] { 0.5, 0.5, 0.5 }, Run("{ dup dup }", Unit, d3, 0.5));
            // Only the topmost outputs are used.
            Assert.Equal(new[] { 2.0, 3.0 }, Run("{ 1 2 3 }", Unit, new double[] { 0, 10, 0, 10 }, 0.5));
        }

        [Fact]
        public void StackUnderflowAndOverflowFollowTypedArraySemantics()
        {
            // pop on an empty stack, then pushes onto the underflowed stack are dropped; an output below the stack is 0.
            Assert.Equal(0, Run1("{ pop pop pop 7 }", Unit, new double[] { 0, 10 }, 0.5));
            // index out of range reads as NaN, which the range clamp keeps as NaN.
            Assert.True(double.IsNaN(Run1("{ 5 index }", Unit, new double[] { 0, 10 }, 0.5)));
            // copy past the end of the 100-slot stack does not crash.
            Run("{ 99 copy }", Unit, new double[] { 0, 1, 0, 1, 0, 1 }, 0.5);
        }

        [Fact]
        public void ComparisonsAndBooleans()
        {
            Assert.Equal(1, Run1("{ eq }", Unit2, Unit, 0.5, 0.5));
            Assert.Equal(1, Run1("{ 0.5 ne }", Unit, Unit, 0.3));
            Assert.Equal(1, Run1("{ 0.5 lt }", Unit, Unit, 0.3));
            Assert.Equal(1, Run1("{ 0.5 ge }", Unit, Unit, 0.7));
            Assert.Equal(1, Run1("{ gt }", Unit2, Unit, 0.8, 0.3));
            Assert.Equal(1, Run1("{ le }", Unit2, Unit, 0.3, 0.8));
            Assert.Equal(1, Run1("{ true }", new double[0], Unit));
            Assert.Equal(0, Run1("{ false }", new double[0], Unit));
        }

        [Theory]
        [InlineData("{ pop 0 not }", -1)]
        [InlineData("{ pop 1 not }", -2)]
        [InlineData("{ pop false not }", 1)]
        [InlineData("{ 0.5 lt not }", 0)]
        [InlineData("{ pop 1 2 or not }", -4)]
        [InlineData("{ pop true false or not }", 0)]
        [InlineData("{ pop 0 false exch not exch pop }", -1)]
        [InlineData("{ pop false 0 exch not exch pop }", 1)]
        [InlineData("{ pop false 0 index not exch pop }", 1)]
        [InlineData("{ pop false 0 0 3 2 roll not 3 1 roll pop pop }", 1)]
        [InlineData("{ pop 0 false eq }", 0)]
        [InlineData("{ pop 1 true ne }", 1)]
        public void BooleanAndIntegerNot(string src, double expected)
        {
            double[] d = { -8, 8 };
            Assert.Equal(expected, Run1(src, d, d, 0));
        }

        [Fact]
        public void BitwiseOperators()
        {
            double[] d = { -256, 256 };
            Close(8, Run1("{ 3 bitshift }", d, d, 1));
            Close(2, Run1("{ -2 bitshift }", d, d, 8));
            // Shift counts use the low five bits, like JS.
            Close(1, Run1("{ 128 bitshift }", d, d, 1));
            Close(6, Run1("{ 5 xor }", d, d, 3));
            Close(2, Run1("{ 6 and }", d, d, 3));
            Close(-6, Run1("{ not }", d, d, 5));
        }

        [Fact]
        public void Conditionals()
        {
            double[] r = { 0, 2 };
            Close(1.6, Run1("{ dup 0.5 gt { 2 mul } { 0.5 mul } ifelse }", Unit, r, 0.8));
            Close(0.1, Run1("{ dup 0.5 gt { 2 mul } { 0.5 mul } ifelse }", Unit, r, 0.2));
            double[] range3 = { 0, 1, 0, 1, 0, 1 };
            // The tint transform of issue5470.pdf: the paths reach the last `if` with different stack depths.
            string src = "{ dup 0 ge { dup 1 sub abs 0.005 lt { pop 0.934 0.1935 0.1406 -5 } if } if 0 ge { 1 0 0 } if }";
            Assert.Equal(new[] { 1.0, 0, 0 }, Run(src, Unit, range3, 0.5));
            Assert.Equal(new[] { 0.934, 0.1935, 0.1406 }, Run(src, Unit, range3, 1));
            // Conditions are tested against zero.
            Assert.Equal(1, Run1("{ { 1 } { 0 } ifelse }", Unit, Unit, 0.7));
            Assert.Equal(0, Run1("{ { 1 } { 0 } ifelse }", Unit, Unit, 0));
            string unknown = "{ dup 0.6 gt { true } { 0 } ifelse not exch pop }";
            double[] r11 = { -1, 1 };
            Assert.Equal(-1, Run1(unknown, Unit, r11, 0.5));
            Assert.Equal(0, Run1(unknown, Unit, r11, 0.7));
        }

        [Fact]
        public void OutputsAreClampedToTheRangeButInputsAreNot()
        {
            Close(0.5, Run1("{ add }", Unit2, new double[] { 0, 0.5 }, 0.4, 0.4));
            Close(0, Run1("{ sub }", Unit2, Unit, 0.25, 0.75));
            // The input is outside the domain and is used unchanged.
            Close(10, Run1("{ }", Unit, new double[] { 0, 100 }, 10));
        }

        [Fact]
        public void RespectsSourceAndDestinationOffsets()
        {
            PdfFunctionEvaluator fn = PostScriptEvaluator.Build("{ add }", Unit2, Unit);
            var dest = new double[] { 9, 9, 9 };
            fn(new double[] { 0, 0.125, 0.25 }, 1, dest, 2);
            Assert.Equal(new[] { 9, 9, 0.375 }, dest);
        }

        [Fact]
        public void MalformedProgramsAreRejectedWhenBuilt()
        {
            Assert.Throws<FormatError>(() => PostScriptEvaluator.Build("{ 1 { 2 }", Unit, Unit));
        }
    }
}
