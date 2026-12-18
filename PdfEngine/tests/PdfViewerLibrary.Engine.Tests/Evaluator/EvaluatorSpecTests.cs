// Ported from pdf.js test/unit/evaluator_spec.js (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Worker task termination tests are left out (no worker in this engine).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    public class EvaluatorSpecTests
    {
        private static OperatorList Run(string content, Dict resources = null, bool ignoreErrors = false, FakeXRef xref = null)
        {
            xref = xref ?? new FakeXRef();
            var options = new EvaluatorOptions { IgnoreErrors = ignoreErrors };
            var evaluator = new PartialEvaluator(new EvaluatorContext(xref, options), 0);
            var list = new OperatorList();
            evaluator.GetOperatorList(new StringStream(content), resources ?? Dict.Empty, list);
            return list;
        }

        private static double D(object o)
        {
            return Convert.ToDouble(o);
        }

        [Fact]
        public void RejectsUnknownOperations()
        {
            OperatorList r = Run("fTT");
            Assert.Single(r.FnArray);
            Assert.Equal(Ops.ConstructPath, r.FnArray[0]);
            Assert.Equal(Ops.Fill, Convert.ToInt32(r.ArgsArray[0][0]));
            Assert.Null(((object[])r.ArgsArray[0][1])[0]);
            Assert.Null(r.ArgsArray[0][2]);
        }

        [Fact]
        public void HandlesOneOperation()
        {
            Assert.Equal(new[] { Ops.Clip }, Run("W").FnArray.ToArray());
        }

        [Fact]
        public void HandlesTwoGluedOperations()
        {
            var xref = new FakeXRef();
            Dict img = xref.D("Subtype", Name.Get("Image"), "Width", 1, "Height", 1);
            var imgStream = new Stream(new byte[] { 0 }, 0, -1, img);
            Dict resources = xref.D("XObject", xref.D("Res1", imgStream));
            OperatorList r = Run("q/Res1 DoQ", resources, false, xref);
            Assert.Equal(new[] { Ops.Save, Ops.Dependency, Ops.PaintImageXObject, Ops.Restore }, r.FnArray.ToArray());
            Assert.Equal("img_p0_1", (string)((object[])r.ArgsArray[1])[0]);
            var args = r.ArgsArray[2];
            Assert.Equal("img_p0_1", (string)args[0]);
            Assert.Equal(1, D(args[1]));
            Assert.Equal(1, D(args[2]));
        }

        [Fact]
        public void HandlesThreeGluedOperations()
        {
            OperatorList r = Run("fff");
            Assert.Equal(new[] { Ops.ConstructPath, Ops.ConstructPath, Ops.ConstructPath }, r.FnArray.ToArray());
            foreach (object[] a in r.ArgsArray) Assert.Equal(Ops.Fill, Convert.ToInt32(a[0]));
        }

        [Fact]
        public void HandlesThreeGluedOperations2()
        {
            OperatorList r = Run("B*Bf*");
            Assert.Equal(3, r.FnArray.Count);
            Assert.Equal(Ops.EoFillStroke, Convert.ToInt32(r.ArgsArray[0][0]));
            Assert.Equal(Ops.FillStroke, Convert.ToInt32(r.ArgsArray[1][0]));
            Assert.Equal(Ops.EoFill, Convert.ToInt32(r.ArgsArray[2][0]));
        }

        [Fact]
        public void HandlesGluedOperationsAndOperands()
        {
            OperatorList r = Run("f5 Ts");
            Assert.Equal(new[] { Ops.ConstructPath, Ops.SetTextRise }, r.FnArray.ToArray());
            Assert.Single(r.ArgsArray[1]);
            Assert.Equal(5, D(r.ArgsArray[1][0]));
        }

        [Fact]
        public void HandlesGluedOperationsAndLiterals()
        {
            OperatorList r = Run("trueifalserinulln");
            Assert.Equal(new[] { Ops.SetFlatness, Ops.SetRenderingIntent, Ops.ConstructPath }, r.FnArray.ToArray());
            Assert.Equal(true, r.ArgsArray[0][0]);
            Assert.Equal(false, r.ArgsArray[1][0]);
            Assert.Equal(Ops.EndPath, Convert.ToInt32(r.ArgsArray[2][0]));
            Assert.Null(r.ArgsArray[2][2]);
        }

        [Fact]
        public void ExecutesWithTheCorrectNumberOfArguments()
        {
            OperatorList r = Run("5 1 d0");
            Assert.Equal(5, D(r.ArgsArray[0][0]));
            Assert.Equal(1, D(r.ArgsArray[0][1]));
            Assert.Equal(Ops.SetCharWidth, r.FnArray[0]);
        }

        [Fact]
        public void ExecutesWithTooManyArguments()
        {
            OperatorList r = Run("5 1 4 d0");
            Assert.Equal(1, D(r.ArgsArray[0][0]));
            Assert.Equal(4, D(r.ArgsArray[0][1]));
            Assert.Equal(Ops.SetCharWidth, r.FnArray[0]);
        }

        [Fact]
        public void ExecutesNestedCommands()
        {
            var xref = new FakeXRef();
            Dict resources = xref.D("ExtGState", xref.D("GS2", xref.D("LW", 2, "CA", 0.5)));
            OperatorList r = Run("/F2 /GS2 gs 5.711 Tf", resources, false, xref);
            Assert.Equal(new[] { Ops.SetGState, Ops.Dependency, Ops.SetFont }, r.FnArray.ToArray());
            var entries = (IList<object>)r.ArgsArray[0][0];
            Assert.Equal(2, entries.Count);
            var lw = (object[])entries[0];
            Assert.Equal("LW", lw[0]);
            Assert.Equal(2, D(lw[1]));
            var ca = (object[])entries[1];
            Assert.Equal("CA", ca[0]);
            Assert.Equal(0.5, D(ca[1]));
            Assert.Equal("g_font_error", (string)((object[])r.ArgsArray[1])[0]);
            Assert.Equal("g_font_error", (string)r.ArgsArray[2][0]);
            Assert.Equal(5.711, D(r.ArgsArray[2][1]));
        }

        [Fact]
        public void SkipsWhenTooFewArguments()
        {
            OperatorList r = Run("5 d0");
            Assert.Empty(r.FnArray);
            Assert.Empty(r.ArgsArray);
        }

        [Fact]
        public void ErrorsWhenManyPathOperatorsHaveTooFewArguments()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 25; i++) sb.Append("10 Td\n");
            OperatorList r = Run(sb.ToString());
            Assert.Empty(r.ArgsArray);
            Assert.Empty(r.FnArray);

            sb.Length = 0;
            for (int i = 0; i < 25; i++) sb.Append("20 l\n");
            var ex = Assert.Throws<FormatError>(() => Run(sb.ToString()));
            Assert.Equal("Invalid command l: expected 2 args, but received 1 args.", ex.Message);
        }

        [Fact]
        public void ErrorsOnPaintXObjectIfNameIsMissing()
        {
            var ex = Assert.Throws<FormatError>(() => Run("/ Do"));
            Assert.Equal("XObject should be a stream", ex.Message);
        }

        [Fact]
        public void SkipsPaintXObjectIfSubtypeIsPS()
        {
            var xref = new FakeXRef();
            var xobj = new Stream(new byte[0], 0, 0, xref.D("Subtype", Name.Get("PS")));
            Dict resources = xref.D("XObject", xref.D("Res1", xobj));
            OperatorList r = Run("/Res1 Do", resources, false, xref);
            Assert.Empty(r.ArgsArray);
            Assert.Empty(r.FnArray);
        }

        [Fact]
        public void SkipsEmptySetFillStrokeColorOperators()
        {
            foreach (string op in new[] { "SC", "SCN", "sc", "scn", "G", "g", "RG", "rg", "K", "k" })
            {
                OperatorList r = Run("/DeviceRGB CS /DeviceRGB cs " + op);
                Assert.Empty(r.ArgsArray);
                Assert.Empty(r.FnArray);
            }
        }

        [Fact]
        public void HandlesInvalidDashStuff()
        {
            OperatorList r = Run("[ none ] 0 d");
            Assert.Equal(Ops.SetDash, r.FnArray[0]);
            Assert.Empty((double[])r.ArgsArray[0][0]);
            Assert.Equal(0, D(r.ArgsArray[0][1]));
        }

        [Fact]
        public void IgnoresARestoreWithoutASave()
        {
            Assert.Equal(new[] { Ops.Save, Ops.Restore }, Run("Q q Q Q").FnArray.ToArray());
        }

        [Fact]
        public void ClosesOpenedSaves()
        {
            Assert.Equal(new[] { Ops.Save, Ops.Save, Ops.Restore, Ops.Restore }, Run("qq").FnArray.ToArray());
        }

        [Fact]
        public void ConvertsNegativeLineWidthToAbsoluteValue()
        {
            var xref = new FakeXRef();
            Dict resources = xref.D("ExtGState", xref.D("GSneg", xref.D("LW", -5)));
            OperatorList r = Run("/GSneg gs", resources, false, xref);
            Assert.Equal(new[] { Ops.SetGState }, r.FnArray.ToArray());
            var entries = (IList<object>)r.ArgsArray[0][0];
            var lw = (object[])entries[0];
            Assert.Equal("LW", lw[0]);
            Assert.Equal(5, D(lw[1]));
        }

        [Fact]
        public void ConstructPathBuffersAndMinMax()
        {
            OperatorList r = Run("10 20 m 110 20 l 110 70 l h f");
            Assert.Equal(new[] { Ops.ConstructPath }, r.FnArray.ToArray());
            Assert.Equal(Ops.Fill, Convert.ToInt32(r.ArgsArray[0][0]));
            var path = (float[])((object[])r.ArgsArray[0][1])[0];
            Assert.Equal(10f, path[1]);
            Assert.Equal(20f, path[2]);
            var minMax = (float[])r.ArgsArray[0][2];
            Assert.Equal(new[] { 10f, 20f, 110f, 70f }, minMax);
        }

        [Fact]
        public void SetsRgbColorsAsHexStrings()
        {
            OperatorList r = Run("1 0 0 rg 0 0 1 RG");
            Assert.Equal(new[] { Ops.SetFillRGBColor, Ops.SetStrokeRGBColor }, r.FnArray.ToArray());
            Assert.Equal("#ff0000", r.ArgsArray[0][0]);
            Assert.Equal("#0000ff", r.ArgsArray[1][0]);
        }

        [Fact]
        public void TextOperatorsAreEmitted()
        {
            OperatorList r = Run("BT 12 TL 5 Tc 2 Tw 50 Tz ET");
            Assert.Equal(new[] { Ops.BeginText, Ops.SetLeading, Ops.SetCharSpacing, Ops.SetWordSpacing, Ops.SetHScale, Ops.EndText },
                r.FnArray.ToArray());
            Assert.Equal(50, D(r.ArgsArray[4][0]));
        }

        [Fact]
        public void MarkedContentIsBalancedAndNested()
        {
            OperatorList r = Run("/Span BMC /Foo <</MCID 3>> BDC EMC EMC");
            Assert.Equal(new[] { Ops.BeginMarkedContent, Ops.BeginMarkedContentProps, Ops.EndMarkedContent, Ops.EndMarkedContent },
                r.FnArray.ToArray());
            Assert.Equal("Span", r.ArgsArray[0][0]);
            Assert.Equal("Foo", r.ArgsArray[1][0]);
        }

        [Fact]
        public void ClosesUnbalancedMarkedContentAtTheEnd()
        {
            OperatorList r = Run("/Span BMC");
            Assert.Equal(new[] { Ops.BeginMarkedContent, Ops.EndMarkedContent }, r.FnArray.ToArray());
        }

        // text content, marked content part of "text content" in evaluator_spec.js

        private static List<string> Markers(string operators)
        {
            var evaluator = new PartialEvaluator(new EvaluatorContext(new FakeXRef(), new EvaluatorOptions { IgnoreErrors = false }), 0);
            TextContent tc = evaluator.GetTextContent(new StringStream(operators), Dict.Empty,
                new TextContentOptions { IncludeMarkedContent = true }, null, null);
            var result = new List<string>();
            foreach (object item in tc.Items)
            {
                var m = item as TextMarkedContent;
                result.Add(m.Tag ?? m.Type);
            }
            return result;
        }

        [Fact]
        public void ClosesMarkedContentOpenedInATextObject()
        {
            Assert.Equal(new[] { "Artifact", "Inner", "endMarkedContent", "Sibling", "endMarkedContent", "endMarkedContent" },
                Markers("/Artifact BMC BT /Inner <</MCID 0>> BDC ET /Sibling <</MCID 1>> BDC EMC EMC").ToArray());
        }

        [Fact]
        public void PreservesMarkedContentOpenedBeforeATextObject()
        {
            Assert.Equal(new[] { "Artifact", "Inner", "endMarkedContent", "endMarkedContent" },
                Markers("/Artifact BMC BT ET BT ET /Inner <</MCID 0>> BDC EMC EMC").ToArray());
        }

        [Fact]
        public void DoesNotCloseMarkedContentOnAnUnmatchedEndText()
        {
            Assert.Equal(new[] { "Artifact", "Inner", "endMarkedContent", "endMarkedContent" },
                Markers("/Artifact BMC ET /Inner <</MCID 0>> BDC EMC EMC").ToArray());
        }
    }
}
