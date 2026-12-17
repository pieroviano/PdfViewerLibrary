// Test cases ported from pdf.js test/unit/string_utils_spec.js (stringToPDFString) (commit 79cabe36),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using PdfViewerLibrary.Engine.Document;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Document
{
    public class PdfStringUtilsTests
    {
        [Fact]
        public void IsoLatin1()
        {
            Assert.Equal("\u201Cstring\u201D", PdfStringUtils.StringToPdfString("\u008Dstring\u008E"));
        }

        [Fact]
        public void PdfDocEncodingSpecials()
        {
            Assert.Equal("\u02D8\u02C7\u02C6\u02D9\u02DD\u02DB\u02DA\u02DC", PdfStringUtils.StringToPdfString("\u0018\u0019\u001a\u001b\u001c\u001d\u001e\u001f", true));
            Assert.Equal("\u2022\u20AC", PdfStringUtils.StringToPdfString("\u0080\u00A0"));
            Assert.Equal("\u00E9", PdfStringUtils.StringToPdfString("\u00E9"));
            Assert.Equal("\u017E", PdfStringUtils.StringToPdfString("\u009E"));
        }

        [Fact]
        public void Utf16BigEndian()
        {
            Assert.Equal("string", PdfStringUtils.StringToPdfString("\u00FE\u00FF\u0000\u0073\u0000\u0074\u0000\u0072\u0000\u0069\u0000\u006E\u0000\u0067"));
        }

        [Fact]
        public void IncompleteUtf16BigEndian()
        {
            Assert.Equal("strin", PdfStringUtils.StringToPdfString("\u00FE\u00FF\u0000\u0073\u0000\u0074\u0000\u0072\u0000\u0069\u0000\u006E\u0000"));
        }

        [Fact]
        public void Utf16LittleEndian()
        {
            Assert.Equal("string", PdfStringUtils.StringToPdfString("\u00FF\u00FE\u0073\u0000\u0074\u0000\u0072\u0000\u0069\u0000\u006E\u0000\u0067\u0000"));
        }

        [Fact]
        public void IncompleteUtf16LittleEndian()
        {
            Assert.Equal("strin", PdfStringUtils.StringToPdfString("\u00FF\u00FE\u0073\u0000\u0074\u0000\u0072\u0000\u0069\u0000\u006E\u0000\u0067"));
        }

        [Fact]
        public void Utf8()
        {
            Assert.Equal("string", PdfStringUtils.StringToPdfString("\u00EF\u00BB\u00BF\u0073\u0074\u0072\u0069\u006E\u0067"));
            string complex =
                "\u00EF\u00BB\u00BF\u00E8\u00A1\u00A8\u00E3\u0083\u009D\u00E3\u0081\u0082\u0041\u00E9\u00B7\u0097" +
                "\u00C5\u0092\u00C3\u00A9\u00EF\u00BC\u00A2\u00E9\u0080\u008D\u00C3\u009C\u00C3\u009F\u00C2\u00AA" +
                "\u00C4\u0085\u00C3\u00B1\u00E4\u00B8\u0082\u00E3\u0090\u0080\u00F0\u00A0\u0080\u0080";
            Assert.Equal("\u8868\u30DD\u3042A\u9DD7\u0152\u00E9\uFF22\u900D\u00DC\u00DF\u00AA\u0105\u00F1\u4E02\u3400\uD840\uDC00",
                PdfStringUtils.StringToPdfString(complex));
        }

        [Fact]
        public void EmptyStrings()
        {
            Assert.Equal("", PdfStringUtils.StringToPdfString(""));
            Assert.Equal("", PdfStringUtils.StringToPdfString("\u00FE\u00FF"));
            Assert.Equal("", PdfStringUtils.StringToPdfString("\u00FF\u00FE"));
            Assert.Equal("", PdfStringUtils.StringToPdfString("\u00EF\u00BB\u00BF"));
        }

        [Fact]
        public void LanguageCodeEscapes()
        {
            Assert.Equal("hello world", PdfStringUtils.StringToPdfString("hello \u001benUS\u001bworld"));
            Assert.Equal("hello world", PdfStringUtils.StringToPdfString(
                "\u00FE\u00FF\u0000h\u0000e\u0000l\u0000l\u0000o\u0000 \u0000\u001b\u0000e\u0000n\u0000U\u0000S\u0000\u001b\u0000w\u0000o\u0000r\u0000l\u0000d"));
            Assert.Equal("hello world", PdfStringUtils.StringToPdfString(
                "\u00FF\u00FEh\u0000e\u0000l\u0000l\u0000o\u0000 \u0000\u001b\u0000e\u0000n\u0000U\u0000S\u0000\u001b\u0000w\u0000o\u0000r\u0000l\u0000d\u0000"));
        }

        [Fact]
        public void KeepEscapeSequence()
        {
            // Escapes kept: 0x1b is then mapped through the PDFDocEncoding table (U+02D9), as in pdf.js.
            Assert.Equal("hello \u02D9enUS\u02D9world", PdfStringUtils.StringToPdfString("hello \u001benUS\u001bworld", true));
            // UTF-16BE keeps the raw escape character.
            Assert.Equal("a\u001ben\u001bb", PdfStringUtils.StringToPdfString("\u00FE\u00FF\u0000a\u0000\u001b\u0000e\u0000n\u0000\u001b\u0000b", true));
        }

        [Fact]
        public void InvalidUtf16FallsBackToLatin1()
        {
            // A lone high surrogate is invalid UTF-16BE: decoded as PDFDocEncoding instead.
            string s = PdfStringUtils.StringToPdfString("\u00FE\u00FF\u00D8\u0000");
            Assert.Equal("\u00FE\u00FF\u00D8\u0000", s);
        }

        [Fact]
        public void StringToUtf8String()
        {
            Assert.Equal("\u00E9", PdfStringUtils.StringToUtf8String("\u00C3\u00A9"));
            Assert.Throws<FormatException>(() => PdfStringUtils.StringToUtf8String("\u00C3"));
        }
    }
}
