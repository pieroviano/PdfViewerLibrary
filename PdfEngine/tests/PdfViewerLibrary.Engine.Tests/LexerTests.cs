// Test cases ported from pdf.js test/unit/parser_spec.js (Lexer, Linearization) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests
{
    public class LexerTests
    {
        private static Lexer LexerFor(string s) { return new Lexer(new StringStream(s)); }

        [Fact]
        public void NextChar_ReturnsMinusOneAtEnd()
        {
            var lexer = LexerFor("");
            Assert.Equal(-1, lexer.NextChar());
            Assert.Equal(-1, lexer.CurrentChar);
        }

        [Fact]
        public void NextChar_ReturnsCharAfterCurrent()
        {
            var lexer = LexerFor("123");
            Assert.Equal(0x32, lexer.NextChar());
            Assert.Equal(0x32, lexer.CurrentChar);
        }

        [Fact]
        public void PeekChar()
        {
            Assert.Equal(-1, LexerFor("").PeekChar());
            var lexer = LexerFor("123");
            Assert.Equal(0x32, lexer.PeekChar());
            Assert.Equal(0x31, lexer.CurrentChar);
        }

        private static double Num(string s) { return Convert.ToDouble(LexerFor(s).GetNumber(), CultureInfo.InvariantCulture); }

        [Fact]
        public void GetNumber_StopsAtEndOfStream()
        {
            Assert.Equal(11.234, Num("11.234"));
        }

        [Theory]
        [InlineData("-.002")]
        [InlineData("34.5")]
        [InlineData("-3.62")]
        [InlineData("-1.")]
        [InlineData("0.0")]
        [InlineData("123")]
        [InlineData("-98")]
        [InlineData("43445")]
        [InlineData("0")]
        [InlineData("+17")]
        public void GetNumber_ParsesPdfNumbers(string number)
        {
            double expected = double.Parse(number, CultureInfo.InvariantCulture);
            Assert.True(Math.Abs(Num(number) - expected) < 1e-15, number);
        }

        [Fact]
        public void GetNumber_IntegralValuesAreInts()
        {
            Assert.IsType<int>(LexerFor("123").GetNumber());
            Assert.IsType<int>(LexerFor("0.0").GetNumber());
            Assert.IsType<double>(LexerFor("1.5").GetNumber());
            Assert.IsType<double>(LexerFor("99999999999").GetNumber());
        }

        [Fact]
        public void GetNumber_IgnoresDoubleNegative()
        {
            Assert.Equal(-205.88, Num("--205.88"));
        }

        [Fact]
        public void GetNumber_IgnoresMinusSignsInTheMiddle()
        {
            Assert.Equal(205.88, Num("205--.88"));
        }

        [Fact]
        public void GetNumber_IgnoresLineBreaksBetweenOperatorAndDigit()
        {
            Assert.Equal(-205.88, Num("-\r\n205.88"));
            Assert.Equal(205.88, Num("+\r\n205.88"));
        }

        [Theory]
        [InlineData(".")]
        [InlineData("-")]
        [InlineData("+")]
        [InlineData("-.")]
        [InlineData("+.")]
        [InlineData("-\r\n.")]
        [InlineData("+\r\n.")]
        [InlineData("-(")]
        [InlineData("-<")]
        public void GetNumber_SingleSignOrPointIsZero(string s)
        {
            Assert.Equal(0, Num(s));
        }

        [Theory]
        [InlineData("..")]
        [InlineData(".-")]
        [InlineData(".+")]
        public void GetNumber_InvalidNumberThrows(string s)
        {
            var ex = Assert.Throws<FormatError>(() => LexerFor(s).GetNumber());
            Assert.StartsWith("Invalid number: ", ex.Message);
        }

        [Fact]
        public void GetNumber_HandlesGluedNumbersAndOperators()
        {
            var lexer = LexerFor("123ET");
            Assert.Equal(123, lexer.GetNumber());
            Assert.Equal(0x45, lexer.CurrentChar);
        }

        [Fact]
        public void GetString_StopsAtEndOfStream()
        {
            // "(1$4)" where '$' simulates end of file (issue 2766).
            var lexer = new Lexer(new EofAtDollarStream("(1$4)"));
            Assert.Equal("1", lexer.GetString());
        }

        [Fact]
        public void GetString_IgnoresEscapedCrAndLf()
        {
            Assert.Equal("ABCD", LexerFor("(\\101\\\r\n\\102\\\r\\103\\\n\\104)").GetString());
        }

        [Fact]
        public void GetString_EscapesAndBalancedParentheses()
        {
            Assert.Equal("a(b(c)d)e", LexerFor("(a(b(c)d)e)").GetString());
            Assert.Equal("a\nb\rc\td\be\ff\\g(h)i", LexerFor("(a\\nb\\rc\\td\\be\\ff\\\\g\\(h\\)i)").GetString());
            Assert.Equal("\u0001\u0053", LexerFor("(\\1\\123)").GetString());
            Assert.Equal("Ax", LexerFor("(\\101x)").GetString());
            Assert.Equal("q", LexerFor("(\\q)").GetString());
        }

        [Fact]
        public void GetString_UnterminatedReturnsContent()
        {
            Assert.Equal("abc", LexerFor("(abc").GetString());
        }

        [Fact]
        public void GetHexString_OddNumberOfDigits()
        {
            // '7 0 2 15 5 2 2 2 4 3 2 4' is parsed as '70 21 55 22 24 32 40'.
            Assert.Equal("p!U\"$2@", LexerFor("<7 0 2 15 5 2 2 2 4 3 2 4>").GetHexString());
        }

        [Fact]
        public void GetHexString_IgnoresInvalidCharacters()
        {
            Assert.Equal("\u00ab\u00cd", LexerFor("<aB zz cD>").GetHexString());
        }

        [Theory]
        [InlineData("/# 680 0 R", "#")]
        [InlineData("/#AQwerty", "#AQwerty")]
        [InlineData("/#A<</B", "#A")]
        public void GetName_InvalidNumberSign(string input, string expected)
        {
            Assert.Same(Name.Get(expected), LexerFor(input).GetName());
        }

        [Fact]
        public void GetName_DecodesHexEscapes()
        {
            Assert.Same(Name.Get("A B"), LexerFor("/A#20B").GetName());
            Assert.Same(Name.Get("Font#"), LexerFor("/Font#23 ").GetName());
            Assert.Same(Name.Get(""), LexerFor("/ ").GetName());
        }

        [Fact]
        public void GetObj_NonVisibleCommandStart_Issue13999()
        {
            var lexer = LexerFor("\x14q\nQ");
            Assert.Equal("\x14", ((Cmd)lexer.GetObj()).Value);
            Assert.Equal("q", ((Cmd)lexer.GetObj()).Value);
            Assert.Equal("Q", ((Cmd)lexer.GetObj()).Value);
            Assert.Same(Primitives.EOF, lexer.GetObj());
        }

        [Fact]
        public void GetObj_TokensCommentsAndOperators()
        {
            var lexer = LexerFor("% a comment\r\n12 -3.5 (str) <4142> /N#41me true false null [ ] << >> { } BT Tj");
            Assert.Equal(12, lexer.GetObj());
            Assert.Equal(-3.5, lexer.GetObj());
            Assert.Equal("str", lexer.GetObj());
            Assert.Equal("AB", lexer.GetObj());
            Assert.Same(Name.Get("NAme"), lexer.GetObj());
            Assert.Equal(true, lexer.GetObj());
            Assert.Equal(false, lexer.GetObj());
            Assert.Null(lexer.GetObj());
            foreach (string c in new[] { "[", "]", "<<", ">>", "{", "}", "BT", "Tj" })
            {
                Assert.Same(Cmd.Get(c), lexer.GetObj());
            }
            Assert.Same(Primitives.EOF, lexer.GetObj());
        }

        [Fact]
        public void GetObj_IllegalClosingParenthesisThrowsAndAdvances()
        {
            var lexer = LexerFor(") q");
            Assert.Throws<FormatError>(() => lexer.GetObj());
            Assert.Same(Cmd.Get("q"), lexer.GetObj());
        }

        [Fact]
        public void GetObj_KnownCommandsSplitGluedOperators()
        {
            var known = new Dictionary<string, KnownCommand>
            {
                { "q", new KnownCommand(0) },
                { "Q", new KnownCommand(0) },
            };
            var lexer = new Lexer(new StringStream("qQq"), known);
            Assert.Same(Cmd.Get("q"), lexer.GetObj());
            Assert.Same(Cmd.Get("Q"), lexer.GetObj());
            Assert.Same(Cmd.Get("q"), lexer.GetObj());
        }

        private sealed class EofAtDollarStream : StringStream
        {
            public EofAtDollarStream(string s) : base(s) { }

            public override int GetByte()
            {
                int ch = base.GetByte();
                return ch == 0x24 ? -1 : ch;
            }
        }
    }

    public class LinearizationTests
    {
        private static LinearizationInfo Create(string s) { return Linearization.Create(new StringStream(s)); }

        [Fact]
        public void NoLinearizationDictionary()
        {
            Assert.Null(Create("3 0 obj\n<<\n/Length 4622\n/Filter /FlateDecode\n>>\nendobj"));
            Assert.Null(Create("1 0 obj\n<<\n/Linearized 0\n>>\nendobj"));
        }

        [Fact]
        public void ValidLinearizationDictionary()
        {
            LinearizationInfo info = Create(
                "131 0 obj\n<<\n/Linearized 1\n/O 133\n/H [ 1388 863 ]\n/L 90\n/E 43573\n/N 18\n/T 193883\n>>\nendobj");
            Assert.Equal(90, info.Length);
            Assert.Equal(new[] { 1388, 863 }, info.Hints);
            Assert.Equal(133, info.ObjectNumberFirst);
            Assert.Equal(43573, info.EndFirst);
            Assert.Equal(18, info.NumPages);
            Assert.Equal(193883, info.MainXRefEntriesOffset);
            Assert.Equal(0, info.PageFirst);
        }

        [Fact]
        public void InvalidIntegerParameters()
        {
            var ex = Assert.Throws<PdfException>(() => Create(
                "1 0 obj\n<<\n/Linearized 1\n/O 133\n/H [ 1388 863 ]\n/L 196622\n/E 43573\n/N 18\n/T 193883\n>>\nendobj"));
            Assert.Equal("The \"L\" parameter in the linearization dictionary does not equal the stream length.", ex.Message);

            ex = Assert.Throws<PdfException>(() => Create(
                "1 0 obj\n<<\n/Linearized 1\n/O 133\n/H [ 1388 863 ]\n/L 84\n/E 0\n/N 18\n/T 193883\n>>\nendobj"));
            Assert.Equal("The \"E\" parameter in the linearization dictionary is invalid.", ex.Message);

            ex = Assert.Throws<PdfException>(() => Create(
                "1 0 obj\n<<\n/Linearized 1\n/O /abc\n/H [ 1388 863 ]\n/L 89\n/E 43573\n/N 18\n/T 193883\n>>\nendobj"));
            Assert.Equal("The \"O\" parameter in the linearization dictionary is invalid.", ex.Message);
        }

        [Fact]
        public void InvalidHintParameters()
        {
            var ex = Assert.Throws<PdfException>(() => Create(
                "1 0 obj\n<<\n/Linearized 1\n/O 133\n/H 1388\n/L 80\n/E 43573\n/N 18\n/T 193883\n>>\nendobj"));
            Assert.Equal("Hint array in the linearization dictionary is invalid.", ex.Message);

            ex = Assert.Throws<PdfException>(() => Create(
                "1 0 obj\n<<\n/Linearized 1\n/O 133\n/H [ 1388 ]\n/L 84\n/E 43573\n/N 18\n/T 193883\n>>\nendobj"));
            Assert.Equal("Hint array in the linearization dictionary is invalid.", ex.Message);

            ex = Assert.Throws<PdfException>(() => Create(
                "1 0 obj\n<<\n/Linearized 1\n/O 133\n/H [ 1388 863 0 234]\n/L 93\n/E 43573\n/N 18\n/T 193883\n>>\nendobj"));
            Assert.Equal("Hint (2) in the linearization dictionary is invalid.", ex.Message);
        }
    }
}
