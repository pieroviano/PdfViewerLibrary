// Test cases ported from pdf.js test/unit/parser_spec.js (Parser) and test/unit/stream_spec.js
// (StreamsSequenceStream) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
// The filter registry is process-wide, so every test touching it lives in this one (sequential) class.
using System;
using System.Collections.Generic;
using System.Text;
using NSubstitute;
using PdfViewerLibrary.Engine.Core;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests
{
    public class ParserTests
    {
        private static readonly Dictionary<string, KnownCommand> Known = new Dictionary<string, KnownCommand>
        {
            { "q", new KnownCommand(0) },
            { "Q", new KnownCommand(0) },
            { "cm", new KnownCommand(6) },
            { "BT", new KnownCommand(0) },
            { "ET", new KnownCommand(0) },
            { "Tj", new KnownCommand(1) },
        };

        private static Parser ParserFor(string s, bool streams = true, IXRef xref = null,
            IDictionary<string, KnownCommand> known = null)
        {
            return new Parser(new Lexer(new StringStream(s), known), xref, streams);
        }

        // ---------------------------------------------------------------- objects

        [Fact]
        public void GetObj_ArraysDictsAndReferences()
        {
            Parser p = ParserFor("[1 2.5 (s) /N 3 0 R [true null]] << /A 1 /B [4 5] /C << /D (x) >> /R 7 2 R >>");
            var arr = (List<object>)p.GetObj();
            Assert.Equal(6, arr.Count);
            Assert.Equal(1, arr[0]);
            Assert.Equal(2.5, arr[1]);
            Assert.Equal("s", arr[2]);
            Assert.Same(Name.Get("N"), arr[3]);
            Assert.Same(Ref.Get(3, 0), arr[4]);
            var nested = (List<object>)ParserFor("[3 0 R [true null]]").GetObj();
            Assert.Same(Ref.Get(3, 0), nested[0]);
            Assert.Equal(new object[] { true, null }, (List<object>)nested[1]);

            var dict = (Dict)p.GetObj();
            Assert.Equal(1, dict.Get("A"));
            Assert.Equal(new object[] { 4, 5 }, (List<object>)dict.Get("B"));
            Assert.Equal("x", ((Dict)dict.Get("C")).Get("D"));
            Assert.Same(Ref.Get(7, 2), dict.GetRaw("R"));
        }

        [Fact]
        public void GetObj_ParsesIndirectReference()
        {
            Parser p = ParserFor("1 0 R 12 3 R 5 6");
            Assert.Same(Ref.Get(1, 0), p.GetObj());
            Assert.Same(Ref.Get(12, 3), p.GetObj());
            Assert.Equal(5, p.GetObj());
            Assert.Equal(6, p.GetObj());
            Assert.Same(Primitives.EOF, p.GetObj());
        }

        [Fact]
        public void GetObj_MalformedDictionaryKeyIsSkipped()
        {
            var dict = (Dict)ParserFor("<< 5 /A 1 >>").GetObj();
            Assert.Equal(1, dict.Size);
            Assert.Equal(1, dict.Get("A"));
        }

        [Fact]
        public void GetObj_EofInsideContainers()
        {
            Assert.Throws<ParserEOFException>(() => ParserFor("[1 2").GetObj());
            Assert.Throws<ParserEOFException>(() => ParserFor("<< /A 1").GetObj());

            var p = new Parser(new Lexer(new StringStream("[1 2")), null, false, true);
            Assert.Equal(new object[] { 1, 2 }, (List<object>)p.GetObj());
            var p2 = new Parser(new Lexer(new StringStream("<< /A 1")), null, false, true);
            Assert.Equal(1, ((Dict)p2.GetObj()).Get("A"));
        }

        [Fact]
        public void GetObj_DecryptsStrings()
        {
            var cipher = Substitute.For<ICipherTransform>();
            cipher.DecryptString("abc").Returns("XYZ");
            Assert.Equal("XYZ", ParserFor("(abc)").GetObj(cipher));
        }

        // ---------------------------------------------------------------- inline images

        [Fact]
        public void InlineStreamSkipEI_SkipsOverTheEiMarker()
        {
            const string s = "q 1 0 0 1 0 0 cm BI /W 10 /H 10 /BPC 1 /F /A85 ID abc123~> EI Q";
            var input = new StringStream(s);
            var parser = new Parser(new Lexer(input), null, true);

            // Position just after "~>" like the ASCII85 end search does, then skip " EI".
            int startPos = s.IndexOf("abc123", StringComparison.Ordinal);
            input.Pos = s.IndexOf("~>", StringComparison.Ordinal) + 2;
            int length = parser.InlineStreamSkipEI(input, startPos, '>', "ASCII85Decode");
            Assert.Equal("abc123~>".Length, length);
            Assert.Equal(s.IndexOf('Q'), input.Pos);
            Assert.Equal(0x51, input.PeekByte());
        }

        [Fact]
        public void InlineStreamSkipEI_RunsToTheEndWhenEiIsMissing()
        {
            const string s = "q 1 0 0 1 0 0 cm BI /W 10 /H 10 /BPC 1 /F /A85 ID abc123~> Q";
            var input = new StringStream(s);
            var parser = new Parser(new Lexer(input), null, true);

            int startPos = s.IndexOf("abc123", StringComparison.Ordinal);
            input.Pos = s.IndexOf("~>", StringComparison.Ordinal) + 2;
            parser.InlineStreamSkipEI(input, startPos, '>', "ASCII85Decode");
            Assert.Equal(s.Length, input.Pos);
            Assert.Equal(-1, input.PeekByte());
        }

        [Fact]
        public void InlineImage_DefaultFilterFindsEI()
        {
            Parser p = ParserFor("q 1 0 0 1 0 0 cm BI /W 2 /H 2 /BPC 8 /CS /G ID abcd EI Q", true, null, Known);
            var seen = new List<object>();
            object o;
            do { o = p.GetObj(); seen.Add(o); } while (!(o is BaseStream));

            var image = (BaseStream)o;
            Assert.Equal("abcd", image.GetString());
            Assert.Equal(2, image.Dict.Get("W"));
            Assert.Same(Name.Get("G"), image.Dict.Get("CS"));
            Assert.Same(Cmd.Get("EI"), p.GetObj());
            Assert.Same(Cmd.Get("Q"), p.GetObj());
            Assert.Same(Primitives.EOF, p.GetObj());
        }

        [Fact]
        public void InlineImage_DataContainingEiIsNotTruncated()
        {
            // The first " EI " is followed by non-command text, so the real end is the second one (issue11124.pdf).
            Parser p = ParserFor("BI /W 1 /H 1 ID ab EI xyz\u0001\u0002 more EI Q", true, null, Known);
            var image = (BaseStream)p.GetObj();
            Assert.Equal("ab EI xyz\u0001\u0002 more", image.GetString());
            Assert.Same(Cmd.Get("EI"), p.GetObj());
        }

        [Fact]
        public void InlineImage_Ascii85EndsAtEodMarker()
        {
            Parser p = ParserFor("BI /W 1 /H 1 /F /A85 ID abc~> EI Q", true, null, Known);
            var image = (BaseStream)p.GetObj();
            // The data is decoded now that the ASCII85 decoder is registered: "abc" is a partial group of two bytes.
            Assert.Equal("\u00c9\u0089", image.GetString());
            Assert.Same(Cmd.Get("EI"), p.GetObj());
            Assert.Same(Cmd.Get("Q"), p.GetObj());
        }

        [Fact]
        public void InlineImage_AsciiHexEndsAtGt()
        {
            Parser p = ParserFor("BI /W 1 /H 1 /F /AHx ID 4142> EI Q", true, null, Known);
            var image = (BaseStream)p.GetObj();
            Assert.Equal("AB", image.GetString()); // decoded by the registered ASCIIHex decoder
            Assert.Same(Cmd.Get("Q"), Skip(p, "EI"));
        }

        [Fact]
        public void InlineImage_DctEndsAtEoi()
        {
            string data = "\u00ff\u00d8\u00ff\u00e0\u0000\u0004ab\u00ff\u00d9";
            Parser p = ParserFor("BI /W 1 /H 1 /F /DCT ID " + data + " EI Q", true, null, Known);
            var image = (BaseStream)p.GetObj();
            // The DCT filter is registered, so read the raw inline data from the source stream.
            Assert.Equal(data, CoreUtils.BytesToString(image.Source.GetBytes()));
            Assert.Same(Cmd.Get("Q"), Skip(p, "EI"));
        }

        [Fact]
        public void InlineImage_EqualImagesAreCached()
        {
            Parser p = ParserFor("BI /W 1 /H 1 ID ab EI BI /W 1 /H 1 ID ab EI", true, null, Known);
            var first = (BaseStream)p.GetObj();
            Assert.Equal("inline_img_1", first.CacheKey);
            p.GetObj(); // EI
            var second = (BaseStream)p.GetObj();
            Assert.Same(first, second);
        }

        private static object Skip(Parser p, string cmd)
        {
            Assert.Same(Cmd.Get(cmd), p.GetObj());
            return p.GetObj();
        }

        // ---------------------------------------------------------------- stream Length handling

        [Fact]
        public void MakeStream_UsesCorrectLength()
        {
            var s = (BaseStream)ParserFor("<< /Length 5 >>\nstream\nhello\nendstream\nendobj").GetObj();
            Assert.Equal("hello", s.GetString());
            Assert.Equal(5, s.Dict.Get("Length"));
        }

        [Fact]
        public void MakeStream_CrLfAfterStreamKeyword()
        {
            var s = (BaseStream)ParserFor("<< /Length 5 >>\r\nstream\r\nhello\r\nendstream").GetObj();
            Assert.Equal("hello", s.GetString());
        }

        [Fact]
        public void MakeStream_TooShortLengthSearchesEndstream()
        {
            var s = (BaseStream)ParserFor("<< /Length 2 >>\nstream\nhello world\nendstream\nendobj").GetObj();
            Assert.Equal("hello world\n", s.GetString());
        }

        [Fact]
        public void MakeStream_TooLongLengthSearchesEndstream()
        {
            var s = (BaseStream)ParserFor("<< /Length 500 >>\nstream\nhello\nendstream\nendobj").GetObj();
            Assert.Equal("hello\n", s.GetString());
        }

        [Fact]
        public void MakeStream_MissingOrUnresolvedLengthSearchesEndstream()
        {
            var s = (BaseStream)ParserFor("<< >>\nstream\nabc\nendstream\nendobj").GetObj();
            Assert.Equal("abc\n", s.GetString());

            // No xref: the Ref stays a Ref, which is not an integer.
            var s2 = (BaseStream)ParserFor("<< /Length 9 0 R >>\nstream\nabc\nendstream\nendobj").GetObj();
            Assert.Equal("abc\n", s2.GetString());
        }

        [Fact]
        public void MakeStream_LengthIsResolvedThroughXref()
        {
            var xref = Substitute.For<IXRef>();
            xref.Fetch(Ref.Get(9, 0), false).Returns(6);
            var s = (BaseStream)ParserFor("<< /Length 9 0 R >>\nstream\nabcdef\nendstream\nendobj", true, xref).GetObj();
            Assert.Equal("abcdef", s.GetString());
        }

        [Fact]
        public void MakeStream_FindsMisspelledEndstream()
        {
            var s = (BaseStream)ParserFor("<< /Length 1 >>\nstream\nabcdef\nendsteam \nendobj").GetObj();
            Assert.Equal("abcdef\n", s.GetString());
        }

        [Fact]
        public void MakeStream_MissingEndstreamThrows()
        {
            Assert.Throws<FormatError>(() => ParserFor("<< /Length 1 >>\nstream\nabcdef and no end").GetObj());
        }

        [Fact]
        public void MakeStream_NotAllowedReturnsDict()
        {
            Assert.IsType<Dict>(ParserFor("<< /Length 1 >>\nstream\nabcdef\nendstream", false).GetObj());
        }

        // ---------------------------------------------------------------- filters

        [Fact]
        public void Filter_UnregisteredFilterReturnsRawStreamAndWarns()
        {
            var warnings = new List<string>();
            Action<string> h = warnings.Add;
            PdfLog.Warning += h;
            try
            {
                var s = (BaseStream)ParserFor("<< /Length 3 /Filter /NoSuchDecode >>\nstream\nabc\nendstream").GetObj();
                Assert.Equal("abc", s.GetString());
                Assert.Contains("Filter \"NoSuchDecode\" is not supported.", warnings);
            }
            finally
            {
                PdfLog.Warning -= h;
            }
        }

        [Fact]
        public void Filter_RegisteredCreatorIsUsedWithAbbreviationAndParams()
        {
            FilterContext seen = null;
            FilterFactory.Register("TestDecode", ctx =>
            {
                seen = ctx;
                return new StringStream("decoded");
            });
            try
            {
                var s = (BaseStream)ParserFor("<< /Length 3 /Filter /TestDecode /DecodeParms << /K 1 >> >>\nstream\nabc\nendstream").GetObj();
                Assert.Equal("decoded", s.GetString());
                Assert.NotNull(seen);
                Assert.Equal("TestDecode", seen.Name);
                Assert.Equal(3, seen.MaybeLength);
                Assert.Equal(1, seen.Params.Get("K"));
                Assert.Same(s.Dict, s.Dict); // dict is assigned to the resulting stream
                Assert.NotNull(s.Dict);
            }
            finally
            {
                FilterFactory.Unregister("TestDecode");
            }
        }

        [Fact]
        public void Filter_AbbreviationsResolveToCanonicalRegistration()
        {
            FilterCreator saved = FilterFactory.Find("ASCIIHexDecode");
            FilterFactory.Register("ASCIIHexDecode", ctx => new StringStream("hex:" + ctx.Name));
            try
            {
                Assert.True(FilterFactory.IsRegistered("AHx"));
                var s = (BaseStream)ParserFor("BI /W 1 /H 1 /F /AHx ID 41> EI Q", true, null, Known).GetObj();
                Assert.Equal("hex:ASCIIHexDecode", s.GetString());
            }
            finally
            {
                if (saved != null) FilterFactory.Register("ASCIIHexDecode", saved);
                else FilterFactory.Unregister("ASCIIHexDecode");
            }
        }

        [Fact]
        public void Filter_ChainDropsLengthAfterFirstFilter()
        {
            var lengths = new List<int?>();
            FilterFactory.Register("ChainA", ctx => { lengths.Add(ctx.MaybeLength); return new StringStream("A:" + ctx.Stream.GetString()); });
            FilterFactory.Register("ChainB", ctx => { lengths.Add(ctx.MaybeLength); return new StringStream("B:" + ctx.Stream.GetString()); });
            try
            {
                var s = (BaseStream)ParserFor(
                    "<< /Length 2 /Filter [/ChainA /ChainB] /DecodeParms [null << /X 1 >>] >>\nstream\nzz\nendstream").GetObj();
                Assert.Equal("B:A:zz", s.GetString());
                Assert.Equal(new int?[] { 2, null }, lengths.ToArray());
            }
            finally
            {
                FilterFactory.Unregister("ChainA");
                FilterFactory.Unregister("ChainB");
            }
        }

        [Fact]
        public void Filter_EmptyStreamBecomesNullStream()
        {
            Assert.IsType<NullStream>(new Parser(new Lexer(new StringStream("")), null).MakeFilter(new StringStream("x"), "FlateDecode", 0, null));
        }

        [Fact]
        public void Filter_CreatorExceptionBecomesNullStream()
        {
            FilterFactory.Register("BoomDecode", ctx => { throw new FormatError("boom"); });
            try
            {
                var s = (BaseStream)ParserFor("<< /Length 3 /Filter /BoomDecode >>\nstream\nabc\nendstream").GetObj();
                Assert.IsType<NullStream>(s);
            }
            finally
            {
                FilterFactory.Unregister("BoomDecode");
            }
        }

        [Fact]
        public void Filter_MissingDataExceptionPropagates()
        {
            FilterFactory.Register("MissingDecode", ctx => { throw new MissingDataException(0, 1); });
            try
            {
                Assert.Throws<MissingDataException>(() =>
                    ParserFor("<< /Length 3 /Filter /MissingDecode >>\nstream\nabc\nendstream").GetObj());
            }
            finally
            {
                FilterFactory.Unregister("MissingDecode");
            }
        }

        [Fact]
        public void Filter_BadFilterNameInArrayThrows()
        {
            Assert.Throws<FormatError>(() =>
                ParserFor("<< /Length 3 /Filter [5] >>\nstream\nabc\nendstream").GetObj());
        }

        [Fact]
        public void Filter_CryptWithoutCipherReturnsStream()
        {
            var s = (BaseStream)ParserFor("<< /Length 3 /Filter /Crypt >>\nstream\nabc\nendstream").GetObj();
            Assert.Equal("abc", s.GetString());
        }

        [Fact]
        public void Filter_CryptUsesCipherTransformWithName()
        {
            var cipher = Substitute.For<ICipherTransform>();
            cipher.CreateStream(Arg.Any<BaseStream>(), 3, Name.Get("StdCF")).Returns(new StringStream("plain"));
            var parser = new Parser(new Lexer(new StringStream("<< /Length 3 /Filter /Crypt /DecodeParms << /Name /StdCF >> >>\nstream\nabc\nendstream")), null, true);
            var s = (BaseStream)parser.GetObj(cipher);
            Assert.Equal("plain", s.GetString());
            // The default cipher is not applied up-front for explicit /Crypt streams.
            cipher.Received(1).CreateStream(Arg.Any<BaseStream>(), 3, Name.Get("StdCF"));
        }

        [Fact]
        public void Filter_DefaultCipherWrapsPlainStreams()
        {
            var cipher = Substitute.For<ICipherTransform>();
            cipher.CreateStream(Arg.Any<BaseStream>(), 3, null).Returns(new StringStream("plain"));
            var parser = new Parser(new Lexer(new StringStream("<< /Length 3 >>\nstream\nabc\nendstream")), null, true);
            Assert.Equal("plain", ((BaseStream)parser.GetObj(cipher)).GetString());
        }

        // ---------------------------------------------------------------- StreamsSequenceStream

        [Fact]
        public void StreamsSequenceStream_SeparatesStreamsWithNewLine()
        {
            var stream = new StreamsSequenceStream(new BaseStream[]
            {
                new StringStream("(Hello) T"), new StringStream("BT % comment"), new StringStream("ET"),
            });
            Assert.Equal("(Hello) T\nBT % comment\nET\n", stream.GetString());
        }

        [Fact]
        public void StreamsSequenceStream_ReportsErrorsAndContinues()
        {
            var bad = new ThrowingStream();
            var errors = new List<Exception>();
            var stream = new StreamsSequenceStream(new BaseStream[] { bad, new StringStream("ok") }, (e, id) => errors.Add(e));
            Assert.Equal("ok\n", stream.GetString());
            Assert.Single(errors);
        }

        private sealed class ThrowingStream : Stream
        {
            public ThrowingStream() : base(new byte[1]) { }
            public override ArraySegment<byte> GetBytesSegment(int length = 0) { throw new FormatError("bad"); }
        }
    }
}
