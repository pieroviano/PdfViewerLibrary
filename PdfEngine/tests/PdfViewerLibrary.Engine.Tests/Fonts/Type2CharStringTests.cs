using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;
using T = PdfViewerLibrary.Engine.Tests.Fonts.FontTestData;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    public class Type2CharStringTests
    {
        private const string FM = "Transform(0.001, 0, 0, 0.001, 0, 0) ";

        private static string Run(params object[] cs)
        {
            Type2Compiled f = T.Type2(new[] { new byte[] { 14 } });
            return T.Dump(f.CompileGlyph(T.CS(cs), 1)).Substring(FM.Length - 1).TrimStart();
        }

        [Fact]
        public void MoveAndLineOperators()
        {
            Assert.Equal("MoveTo(100, 200) LineTo(150, 200) LineTo(150, 250) ClosePath()",
                Run(100, 200, "rmoveto", 50, 0, 0, 50, "rlineto", "endchar"));
            Assert.Equal("MoveTo(100, 200) LineTo(110, 200) LineTo(110, 220) LineTo(140, 220) ClosePath()",
                Run(100, 200, "rmoveto", 10, 20, 30, "hlineto"));
            Assert.Equal("MoveTo(100, 200) LineTo(100, 210) LineTo(120, 210) LineTo(120, 240) ClosePath()",
                Run(100, 200, "rmoveto", 10, 20, 30, "vlineto"));
            Assert.Equal("MoveTo(7, 0) LineTo(7, 5) ClosePath()", Run(7, "hmoveto", 5, "vlineto"));
            Assert.Equal("MoveTo(0, 9) ClosePath()", Run(9, "vmoveto"));
        }

        [Fact]
        public void SecondMoveToClosesThePreviousSubpath()
        {
            Assert.Equal("MoveTo(10, 10) LineTo(20, 10) LineTo(10, 10) MoveTo(120, 110) LineTo(130, 110) ClosePath()",
                Run(10, 10, "rmoveto", 10, 0, "rlineto", 100, 100, "rmoveto", 10, 0, "rlineto"));
        }

        [Fact]
        public void NumberEncodings()
        {
            Assert.Equal("MoveTo(1200, -300) ClosePath()", Run(1200, -300, "rmoveto"));
            Assert.Equal("MoveTo(2.5, -0.25) ClosePath()", Run(2.5, -0.25, "rmoveto"));
            Assert.Equal("MoveTo(-1131, 1131) ClosePath()", Run(-1131, 1131, "rmoveto"));
            Assert.Equal("MoveTo(-107, 107) ClosePath()", Run(-107, 107, "rmoveto"));
        }

        [Fact]
        public void CurveOperators()
        {
            Assert.Equal("MoveTo(0, 0) CurveTo(1, 2, 4, 6, 9, 12) ClosePath()", Run(0, 0, "rmoveto", 1, 2, 3, 4, 5, 6, "rrcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 5, 30, 35, 70, 35) ClosePath()", Run(0, 0, "rmoveto", 5, 10, 20, 30, 40, "hhcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(5, 10, 25, 40, 25, 80) ClosePath()", Run(0, 0, "rmoveto", 5, 10, 20, 30, 40, "vvcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(0, 10, 20, 40, 60, 40) ClosePath()", Run(0, 0, "rmoveto", 10, 20, 30, 40, "vhcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(0, 10, 20, 40, 60, 90) ClosePath()", Run(0, 0, "rmoveto", 10, 20, 30, 40, 50, "vhcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 0, 30, 30, 30, 70) ClosePath()", Run(0, 0, "rmoveto", 10, 20, 30, 40, "hvcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 0, 30, 30, 30, 70) CurveTo(30, 120, 90, 190, 170, 190) ClosePath()",
                Run(0, 0, "rmoveto", 10, 20, 30, 40, 50, 60, 70, 80, "hvcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(0, 10, 20, 40, 60, 40) CurveTo(110, 40, 170, 110, 170, 190) ClosePath()",
                Run(0, 0, "rmoveto", 10, 20, 30, 40, 50, 60, 70, 80, "vhcurveto"));
            Assert.Equal("MoveTo(0, 0) CurveTo(1, 2, 4, 6, 9, 12) LineTo(16, 20) ClosePath()",
                Run(0, 0, "rmoveto", 1, 2, 3, 4, 5, 6, 7, 8, "rcurveline"));
            Assert.Equal("MoveTo(0, 0) LineTo(1, 2) CurveTo(4, 6, 9, 12, 16, 20) ClosePath()",
                Run(0, 0, "rmoveto", 1, 2, 3, 4, 5, 6, 7, 8, "rlinecurve"));
        }

        [Fact]
        public void FlexOperators()
        {
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 0, 20, 5, 30, 5) CurveTo(40, 5, 50, 0, 60, 0) ClosePath()",
                Run(0, 0, "rmoveto", 10, 0, 10, 5, 10, 0, 10, 0, 10, -5, 10, 0, 50, "flex"));
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 0, 20, 5, 30, 5) CurveTo(40, 5, 50, 0, 60, 0) ClosePath()",
                Run(0, 0, "rmoveto", 10, 10, 5, 10, 10, 10, 10, "hflex"));
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 2, 20, 5, 30, 5) CurveTo(40, 5, 50, 9, 60, 0) ClosePath()",
                Run(0, 0, "rmoveto", 10, 2, 10, 3, 10, 10, 10, 4, 10, "hflex1"));
            Assert.Equal("MoveTo(0, 0) CurveTo(10, 2, 20, 5, 30, 9) CurveTo(40, 14, 50, 8, 57, 8) ClosePath()",
                Run(0, 0, "rmoveto", 10, 2, 10, 3, 10, 4, 10, 5, 10, -6, 7, "flex1"));
            // The last delta goes to y when the move is more vertical than horizontal.
            Assert.Equal("MoveTo(0, 0) CurveTo(1, 20, 2, 40, 3, 60) CurveTo(4, 80, 5, 100, 5, 107) ClosePath()",
                Run(0, 0, "rmoveto", 1, 20, 1, 20, 1, 20, 1, 20, 1, 20, 7, "flex1"));
        }

        [Fact]
        public void HintOperatorsAreSkippedIncludingMaskBytes()
        {
            // 2 hstemhm stems + 1 implicit vstem: one mask byte, chosen to look like rmoveto.
            Assert.Equal("MoveTo(100, 200) LineTo(110, 200) ClosePath()",
                Run(0, 10, 20, 30, "hstemhm", 40, 50, "hintmask", new byte[] { 21 }, 100, 200, "rmoveto", 10, 0, "rlineto"));
            // 9 stems: two mask bytes.
            var stems = new List<object>();
            for (int i = 0; i < 18; i++) stems.Add(i);
            stems.Add("hstem");
            stems.Add("cntrmask");
            stems.Add(new byte[] { 21, 21 });
            stems.AddRange(new object[] { 5, 6, "rmoveto" });
            Assert.Equal("MoveTo(5, 6) ClosePath()", Run(stems.ToArray()));
            // 8 stems still need exactly one byte.
            var eight = new List<object>();
            for (int i = 0; i < 16; i++) eight.Add(i);
            eight.AddRange(new object[] { "vstem", "hintmask", new byte[] { 21 }, 1, 2, "rmoveto" });
            Assert.Equal("MoveTo(1, 2) ClosePath()", Run(eight.ToArray()));
            // Stem operators drop their arguments.
            Assert.Equal("MoveTo(3, 0) ClosePath()", Run(1, 2, "hstem", 3, "hmoveto"));
            Assert.Equal("MoveTo(3, 0) ClosePath()", Run(1, 2, "vstem", 3, "hmoveto"));
            Assert.Equal("MoveTo(3, 0) ClosePath()", Run(1, 2, "vstemhm", 3, "hmoveto"));
        }

        [Fact]
        public void EmptyStackYieldsNaNLikeJavaScript()
        {
            Type2Compiled f = T.Type2(new[] { new byte[] { 14 } });
            GlyphOutline o = f.CompileGlyph(T.CS("hmoveto"), 1);
            double[] a = o.Commands[1].Args;
            Assert.Equal(GlyphCommandType.MoveTo, o.Commands[1].Type);
            Assert.True(double.IsNaN(a[0]));
            Assert.Equal(0, a[1]);
        }

        [Fact]
        public void UnknownOperatorsAndTruncationThrow()
        {
            Type2Compiled f = T.Type2(new[] { new byte[] { 14 } });
            Assert.Contains("unknown operator: 0", Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[] { 1, 0 }, 1)).Message);
            Assert.Contains("unknown operator: 9", Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[] { 9 }, 1)).Message);
            Assert.Contains("unknown operator: 12 99", Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[] { 12, 99 }, 1)).Message);
            Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[] { 12 }, 1));
            Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[] { 28, 1 }, 1));
            Assert.Throws<FormatError>(() => f.CompileGlyph(new byte[] { 255, 0, 0 }, 1));
        }

        [Fact]
        public void GlyphStartingWithEndcharIsEmpty()
        {
            Type2Compiled f = T.Type2(new[] { new byte[] { 14 } });
            Assert.Same(GlyphOutline.Empty, f.CompileGlyph(new byte[] { 14, 21 }, 0));
            Assert.Same(GlyphOutline.Empty, f.CompileGlyph(new byte[0], 0));
        }

        // ---- subroutines ----

        private static byte[][] Subrs(int count, params KeyValuePair<int, byte[]>[] set)
        {
            var r = new byte[count][];
            for (int i = 0; i < count; i++) r[i] = new byte[] { 11 };
            foreach (var kv in set) r[kv.Key] = kv.Value;
            return r;
        }

        private static string CallWith(byte[][] subrs, byte[][] gsubrs, params object[] cs)
        {
            Type2Compiled f = T.Type2(new[] { new byte[] { 14 } }, subrs, gsubrs);
            return T.Dump(f.CompileGlyph(T.CS(cs), 1)).Substring(FM.Length - 1).TrimStart();
        }

        private static readonly byte[] Line = T.CS(100, 0, "rlineto", "return");

        [Theory]
        [InlineData(10, 107)]
        [InlineData(1239, 107)]
        [InlineData(1240, 1131)]
        [InlineData(33899, 1131)]
        [InlineData(33900, 32768)]
        [InlineData(40000, 32768)]
        public void SubroutineBiasBoundaries(int count, int bias)
        {
            var subrs = Subrs(count, new KeyValuePair<int, byte[]>(count - 1, Line));
            Assert.Equal("MoveTo(0, 0) LineTo(100, 0) ClosePath()", CallWith(subrs, null, 0, 0, "rmoveto", count - 1 - bias, "callsubr"));
            // The most negative operand reaches subrs[0].
            var subrs0 = Subrs(count, new KeyValuePair<int, byte[]>(0, Line));
            Assert.Equal("MoveTo(0, 0) LineTo(100, 0) ClosePath()", CallWith(subrs0, null, 0, 0, "rmoveto", -bias, "callsubr"));
            // One below it is out of range and ignored.
            Assert.Equal("MoveTo(0, 0) ClosePath()", CallWith(subrs0, null, 0, 0, "rmoveto", -bias - 1, "callsubr"));
            // The same bias rule applies to global subroutines.
            Assert.Equal("MoveTo(0, 0) LineTo(100, 0) ClosePath()", CallWith(null, subrs, 0, 0, "rmoveto", count - 1 - bias, "callgsubr"));
            Assert.Equal("MoveTo(0, 0) LineTo(100, 0) ClosePath()", CallWith(null, subrs0, 0, 0, "rmoveto", -bias, "callgsubr"));
        }

        [Fact]
        public void SubroutineBiasMatchesTheCffSpecAtTheBoundaries()
        {
            Assert.Equal(107, CharStringCompiler.GetSubroutineBias(new byte[0][]));
            Assert.Equal(1131, CharStringCompiler.GetSubroutineBias(new byte[1240][]));
            Assert.Equal(32768, CharStringCompiler.GetSubroutineBias(new byte[33900][]));
        }

        [Fact]
        public void LargestEncodableOperandReachesTheTopOfALargeSubrIndex()
        {
            // 33900 subrs: bias 32768, operand 32767 is subr 65535 (outside), operand 1131 is subr 33899 (last).
            var subrs = Subrs(33900, new KeyValuePair<int, byte[]>(33899, Line));
            Assert.Equal("MoveTo(0, 0) LineTo(100, 0) ClosePath()", CallWith(subrs, null, 0, 0, "rmoveto", 1131, "callsubr"));
            Assert.Equal("MoveTo(0, 0) ClosePath()", CallWith(subrs, null, 0, 0, "rmoveto", 1132, "callsubr"));
        }

        [Fact]
        public void SubroutinesShareTheStackAndNest()
        {
            byte[][] subrs =
            {
                T.CS(50, 0, "return"),                       // pushes operands for the caller
                T.CS(-107, "callsubr", "rlineto", "return"), // nested call, then uses the operands
                T.CS(1, 1, "rlineto", "return", 99, 99, "rlineto"), // code after return is not run
            };
            Assert.Equal("MoveTo(0, 0) LineTo(50, 0) ClosePath()", CallWith(subrs, null, 0, 0, "rmoveto", -106, "callsubr"));
            Assert.Equal("MoveTo(0, 0) LineTo(1, 1) LineTo(2, 2) ClosePath()", CallWith(subrs, null, 0, 0, "rmoveto", -105, "callsubr", -105, "callsubr"));
            // Operands are consumed by an unresolvable call too.
            Assert.Equal("MoveTo(4, 4) ClosePath()", CallWith(subrs, null, 4, 4, "rmoveto", 5000, "callsubr"));
        }

        [Fact]
        public void EndcharInsideASubroutineOnlyLeavesTheSubroutine()
        {
            byte[][] subrs = { T.CS(100, 0, "rlineto", "endchar") };
            Assert.Equal("MoveTo(0, 0) LineTo(100, 0) LineTo(105, 5) ClosePath()", CallWith(subrs, null, 0, 0, "rmoveto", -107, "callsubr", 5, 5, "rlineto")); // pdf.js: endchar in a subr only ends that parse()
        }

        // ---- seac ----

        private static Func<string, int> _savedNames;
        private static Func<int, string> _savedEnc;

        private static void WithSeacProviders(Action body)
        {
            _savedNames = FontRendererFactory.GlyphNameToUnicode;
            _savedEnc = FontRendererFactory.StandardEncodingLookup;
            try
            {
                FontRendererFactory.GlyphNameToUnicode = n => n == "A" ? 0x41 : n == "acute" ? 0xB4 : -1;
                FontRendererFactory.StandardEncodingLookup = c => c == 65 ? "A" : c == 194 ? "acute" : null;
                body();
            }
            finally
            {
                FontRendererFactory.GlyphNameToUnicode = _savedNames;
                FontRendererFactory.StandardEncodingLookup = _savedEnc;
            }
        }

        private static Type2Compiled SeacFont(byte[] composite)
        {
            return T.Type2(new[]
            {
                new byte[] { 14 },
                T.CS(0, 0, "rmoveto", 100, 0, "rlineto", "endchar"),                    // A
                T.CS(0, 0, "rmoveto", 10, 10, "rlineto", "endchar"),                    // acute
                composite,
            }, cmap: new Dictionary<int, int> { { 0x41, 1 }, { 0xB4, 2 } });
        }

        [Fact]
        public void EndcharWithFourOperandsDrawsTheAccentThenTheBase()
        {
            WithSeacProviders(() =>
            {
                Type2Compiled f = SeacFont(T.CS(30, 40, 65, 194, "endchar"));
                GlyphOutline o = f.CompileGlyph(f.Glyphs[3], 3);
                Assert.Equal(FM + "Save() Transform(1, 0, 0, 1, 30, 40) MoveTo(0, 0) LineTo(10, 10) Restore() MoveTo(0, 0) LineTo(100, 0) ClosePath()", T.Dump(o));
                float[] p = o.GetPath();
                // accent moved by (30,40) and scaled by 0.001
                Assert.Equal(0.03f, p[1], 5);
                Assert.Equal(0.04f, p[2], 5);
                Assert.Equal(0.04f, p[4], 5);
                Assert.Equal(0.05f, p[5], 5); Assert.Equal(0f, p[7], 5); Assert.Equal(0f, p[8], 5);
            });
        }

        [Fact]
        public void SeacWithExtraOperandsUsesTheTopFour()
        {
            WithSeacProviders(() =>
            {
                Type2Compiled f = SeacFont(T.CS(777, 30, 40, 65, 194, "endchar"));
                Assert.Contains("Transform(1, 0, 0, 1, 30, 40)", T.Dump(f.CompileGlyph(f.Glyphs[3], 3)));
            });
        }

        [Fact]
        public void SeacWithUnknownCodesFallsBackToTheNotdefGlyph()
        {
            WithSeacProviders(() =>
            {
                Type2Compiled f = SeacFont(T.CS(1, 2, 250, 251, "endchar"));
                Assert.Equal(FM + "Save() Transform(1, 0, 0, 1, 1, 2) Restore() ClosePath()", T.Dump(f.CompileGlyph(f.Glyphs[3], 3)));
            });
        }

        [Fact]
        public void SeacReferencingAMissingGlyphThrows()
        {
            WithSeacProviders(() =>
            {
                Type2Compiled f = T.Type2(new[] { new byte[] { 14 }, T.CS(0, 0, 65, 65, "endchar") }, cmap: new Dictionary<int, int> { { 0x41, 99 } });
                Assert.Throws<FormatError>(() => f.CompileGlyph(f.Glyphs[1], 1));
            });
        }

        [Fact]
        public void SeacWithoutProvidersFailsClearly()
        {
            Func<string, int> n = FontRendererFactory.GlyphNameToUnicode;
            Func<int, string> e = FontRendererFactory.StandardEncodingLookup;
            try
            {
                FontRendererFactory.GlyphNameToUnicode = null;
                FontRendererFactory.StandardEncodingLookup = null;
                Type2Compiled f = SeacFont(T.CS(0, 0, 65, 194, "endchar"));
                Assert.Throws<InvalidOperationException>(() => f.CompileGlyph(f.Glyphs[3], 3));
            }
            finally
            {
                FontRendererFactory.GlyphNameToUnicode = n;
                FontRendererFactory.StandardEncodingLookup = e;
            }
        }

        // ---- CID fonts ----

        private sealed class FdSelect : ICffFdSelect
        {
            private readonly int[] _map;
            public FdSelect(params int[] map) { _map = map; }
            public int GetFDIndex(int glyphId) { return glyphId >= 0 && glyphId < _map.Length ? _map[glyphId] : -1; }
        }

        private static Type2Compiled CidFont()
        {
            var info = new CffFontInfo
            {
                IsCFFCIDFont = true,
                Glyphs = new[] { new byte[] { 14 }, new byte[] { 14 } },
                Subrs = Subrs(3, new KeyValuePair<int, byte[]>(0, T.CS(1, 1, "rlineto", "return"))), // must not be used
                FdSelect = new FdSelect(0, 1, 2, 7),
                FdArray = new List<CffFontDictInfo>
                {
                    new CffFontDictInfo { Subrs = null, FontMatrix = null },
                    new CffFontDictInfo { Subrs = Subrs(1300, new KeyValuePair<int, byte[]>(1131 + 2, Line)), FontMatrix = new[] { 0.002, 0, 0, 0.003, 0, 0 } },
                    new CffFontDictInfo { Subrs = Subrs(3, new KeyValuePair<int, byte[]>(0, T.CS(5, 5, "rlineto", "return"))), FontMatrix = new[] { 0.5, 0, 0, 0.5, 1, 1 } },
                },
            };
            return new Type2Compiled(info, new List<CmapRange> { new CmapRange { Start = 0, End = 0xffff, IdDelta = 0 } }, null);
        }

        [Fact]
        public void CidFontUsesThePerFontDictSubrsAndMatrix()
        {
            Type2Compiled f = CidFont();
            GlyphOutline g1 = f.CompileGlyph(T.CS(0, 0, "rmoveto", 2, "callsubr"), 1);
            Assert.Equal("Transform(0.002, 0, 0, 0.003, 0, 0) MoveTo(0, 0) LineTo(100, 0) ClosePath()", T.Dump(g1));
            Assert.Equal(new[] { 0.002, 0, 0, 0.003, 0, 0 }, g1.FontMatrix);
            // Third FD has 3 subrs (bias 107).
            GlyphOutline g2 = f.CompileGlyph(T.CS(0, 0, "rmoveto", -107, "callsubr"), 2);
            Assert.Equal("Transform(0.5, 0, 0, 0.5, 1, 1) MoveTo(0, 0) LineTo(5, 5) ClosePath()", T.Dump(g2));
            // FD without matrix: FONT_IDENTITY_MATRIX; FD without subrs: calls are ignored.
            GlyphOutline g0 = f.CompileGlyph(T.CS(0, 0, "rmoveto", -107, "callsubr"), 0);
            Assert.Equal("Transform(0.001, 0, 0, 0.001, 0, 0) MoveTo(0, 0) ClosePath()", T.Dump(g0));
        }

        [Fact]
        public void CidGlyphWithInvalidFdIndexKeepsTheFontMatrixAndIgnoresSubrs()
        {
            var warnings = new List<string>();
            Action<string> h = warnings.Add;
            PdfLog.Warning += h;
            try
            {
                Type2Compiled f = CidFont();
                GlyphOutline g = f.CompileGlyph(T.CS(0, 0, "rmoveto", -107, "callsubr"), 3);
                Assert.Equal("Transform(0.001, 0, 0, 0.001, 0, 0) MoveTo(0, 0) ClosePath()", T.Dump(g));
                Assert.Equal(2, warnings.Count);
                Assert.All(warnings, w => Assert.Equal("Invalid fd index for glyph index.", w));
            }
            finally { PdfLog.Warning -= h; }
        }

        // ---- factory with CFF ----

        [Fact]
        public void FactoryPassesTheCffTableToTheParserAndBuildsAType2Font()
        {
            CffParseDelegate saved = FontRendererFactory.CffParser;
            Func<string, int> savedN = FontRendererFactory.GlyphNameToUnicode;
            var args = new List<object>();
            byte[] cffBytes = { 1, 0, 4, 1, 0xAA, 0xBB, 0xCC, 0xDD, 0xEE };
            try
            {
                FontRendererFactory.CffParser = (d, s, e, seac, validate) =>
                {
                    var slice = new byte[e - s];
                    Array.Copy(d, s, slice, 0, slice.Length);
                    args.Add(slice); args.Add(seac); args.Add(validate);
                    return new CffFontInfo { Glyphs = new[] { new byte[] { 14 }, T.CS(0, 0, "rmoveto", 10, 20, "rlineto") } };
                };
                byte[] data = T.Sfnt(T.Table("CFF ", cffBytes), T.Table("cmap", T.CmapFormat4(new Dictionary<int, int> { { 'x', 1 } })));
                CompiledFont f = FontRendererFactory.Create(data, null, true, false);
                Assert.IsType<Type2Compiled>(f);
                Assert.Equal(cffBytes, (byte[])args[0]);
                Assert.Equal(true, args[1]);
                Assert.Equal(false, args[2]);
                Assert.Equal(new[] { 0.001, 0, 0, 0.001, 0, 0 }, f.FontMatrix);
                Assert.Equal("Transform(0.001, 0, 0, 0.001, 0, 0) MoveTo(0, 0) LineTo(10, 20) ClosePath()", T.Dump(f.GetPath("x")));

                var withMatrix = FontRendererFactory.Create(data, new[] { 0.0005, 0, 0, 0.0005, 0, 0 }, false);
                Assert.Equal(0.0005, withMatrix.FontMatrix[0]);

                FontRendererFactory.CffParser = null;
                Assert.Throws<InvalidOperationException>(() => FontRendererFactory.Create(data, null, false));
            }
            finally
            {
                FontRendererFactory.CffParser = saved;
                FontRendererFactory.GlyphNameToUnicode = savedN;
            }
        }

        [Fact]
        public void FontWithoutGlyfOrCffThrows()
        {
            byte[] data = T.Sfnt(T.Table("head", T.Head(1000, 0)));
            Assert.Throws<FormatError>(() => FontRendererFactory.Create(data, null, false));
        }
    }
}
