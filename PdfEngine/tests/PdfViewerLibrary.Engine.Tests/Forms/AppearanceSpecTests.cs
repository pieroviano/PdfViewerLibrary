// Original tests (Apache-2.0) executing the appearance, drawing and saving cases of pdf.js test/unit/annotation_spec.js
// (commit 79cabe36), as transcribed in Forms/Oracles/AnnotationSpecOracle*.cs: the inputs are rebuilt here as dictionaries
// (AppearanceTestKit) and the expected strings are read from the oracle table; streams are compared after normalising the
// number formatting only. Cases that are field data are executed by AnnotationSpecFieldTests.
using System;
using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using PdfViewerLibrary.Engine.Tests.Forms.Oracles;
using PdfViewerLibrary.Engine.Writing;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;
using static PdfViewerLibrary.Engine.Tests.Forms.AppearanceTestKit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public partial class AppearanceSpecTests
    {
        private static readonly Dictionary<string, Action<OracleCase>> Handlers = new Dictionary<string, Action<OracleCase>>();

        // Cases that test the HTML display layer or scripting, which the engine leaves out.
        private static readonly Dictionary<string, string> NotPorted = new Dictionary<string, string>();

        private static void Register(string suite, string test, Action<OracleCase> handler)
        {
            Handlers[suite + " > " + test] = handler;
        }

        private static void Skip(string suite, string test, string reason)
        {
            NotPorted[suite + " > " + test] = reason;
        }

        static AppearanceSpecTests()
        {
            RegisterTextCases();
            RegisterChoiceCases();
            RegisterButtonCases();
            RegisterTextSaveCases();
        }

        public static IEnumerable<object[]> CaseKeys()
        {
            foreach (string key in Handlers.Keys) yield return new object[] { key };
        }

        [Theory]
        [MemberData(nameof(CaseKeys))]
        public void OracleCase(string key)
        {
            OracleCase c = AnnotationSpecOracle.All.First(x => x.ToString() == key);
            Handlers[key](c);
        }

        // Every case with an expected appearance, operator list or saved object has a handler here, a reason why it is not ported,
        // or is a field-data case that AnnotationSpecFieldTests executes.
        [Fact]
        public void EveryAppearanceAndSaveCaseIsAccountedFor()
        {
            string[] keys = { "appearance", "newData.data", "newData.data (with <compressed> the stream data)", "opList.argsArray.length", "opList.fnArray", "opList1.fnArray", "oldData.data contains", "oldData.data (the /M date replaced by (date))", "data.data (the /M date replaced by (date))", "radioData.data (the /M date replaced by (date))", "changes.size", "opList.length", "opList.fnArray contains setFillRGBColor", "getMarks(await getOpList(annotation))" };
            var unaccounted = new List<string>();
            foreach (OracleCase c in AnnotationSpecOracle.All)
            {
                bool relevant = false;
                foreach (string k in keys) if (c.Has(k)) relevant = true;
                if (c.Test.Contains("22602")) relevant = true;
                string key = c.ToString();
                if (relevant && !Handlers.ContainsKey(key) && !NotPorted.ContainsKey(key)) unaccounted.Add(key);
            }
            Assert.Empty(unaccounted);
        }

        [Fact]
        public void HandlersAndSkipsNameExistingCases()
        {
            var keys = new HashSet<string>(AnnotationSpecOracle.All.Select(x => x.ToString()));
            foreach (string k in Handlers.Keys.Concat(NotPorted.Keys)) Assert.Contains(k, keys);
        }

        private const string TextSuite = AnnotationSpecOracle.TextWidgetSuite;

        private static TextWidgetAnnotation TextWidget(FakeXRef xref, out Dict d, Dict acroForm = null, Ref widgetRef = null, params object[] kv)
        {
            Dict fonts;
            d = WidgetDict(xref, "Tx", out fonts, kv);
            return Build<TextWidgetAnnotation>(xref, d, acroForm, widgetRef);
        }

        // Builds the widget after the input changes of the case have been applied to its dictionary.
        private static TextWidgetAnnotation TextWith(Action<FakeXRef, Dict, Dict> setup, Dict acroForm = null, Ref widgetRef = null, FakeXRef xref = null)
        {
            xref = xref ?? new FakeXRef();
            Dict fonts;
            Dict d = WidgetDict(xref, "Tx", out fonts);
            if (setup != null) setup(xref, d, fonts);
            return Build<TextWidgetAnnotation>(xref, d, acroForm, widgetRef);
        }

        private static void UseGoth(FakeXRef xref, Dict d, Dict fonts, string size = "5")
        {
            fonts.Set("Goth", Goth(xref));
            d.Set("DA", "/Goth " + size + " Tf");
        }

        private static void RegisterTextCases()
        {
            Register(TextSuite, "should render regular text for printing", c =>
            {
                TextWidgetAnnotation w = TextWith(null);
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, "test\\print")));
            });

            Register(TextSuite, "should render fixed-size text in a narrow field for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => d.Set("Rect", L(0, 0, 4, 10)));
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, "i")));
            });

            Register(TextSuite, "should render regular text in Japanese for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => UseGoth(x, d, f));
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, AnnotationSpecOracle.Konnichiwa)));
            });

            Register(TextSuite, "should render auto-sized text for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => d.Set("DA", "/Helv 0 Tf"));
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, "test (print)")));
            });

            Register(TextSuite, "should render auto-sized text in Japanese for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => UseGoth(x, d, f, "0"));
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, AnnotationSpecOracle.Konnichiwa)));
            });

            Register(TextSuite, "should not render a password for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => d.Set("Ff", AnnotationFieldFlag.Password));
                Assert.Null(Appearance(w, "mypassword"));
                Assert.Null(c.Get("appearance"));
            });

            Register(TextSuite, "should render multiline text for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => d.Set("Ff", AnnotationFieldFlag.Multiline));
                Assert.Equal(Norm((string)c.Get("appearance")),
                    Norm(Appearance(w, "a aa aaa aaaa aaaaa aaaaaa pneumonoultramicroscopicsilicovolcanoconiosis")));
            });

            Register(TextSuite, "should not wrap a multiline text which fits with half the padding (bug 2065923)", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Multiline);
                    d.Set("DA", "/Helv 9 Tf");
                    d.Set("Rect", L(0, 0, 48, 12.25));
                });
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, "23.08.2026")));
            });

            Register(TextSuite, "should render multiline text in Japanese for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Multiline);
                    UseGoth(x, d, f);
                });
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, AnnotationSpecOracle.Konnichiwa)));
            });

            Register(TextSuite, "should render multiline text with various EOL for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Multiline);
                    d.Set("Rect", L(0, 0, 128, 10));
                });
                string value = "Lorem ipsum dolor sit amet, consectetur adipiscing elit.\r"
                    + "Aliquam vitae felis ac lectus bibendum ultricies quis non diam.\n"
                    + "Morbi id porttitor quam, a iaculis dui.\r\n"
                    + "Pellentesque habitant morbi tristique senectus et netus et malesuada fames ac turpis egestas.\n\r\n\r"
                    + "Nulla consectetur, ligula in tincidunt placerat, velit augue consectetur orci, sed mattis libero nunc ut massa.\r"
                    + "Etiam facilisis tempus interdum.";
                Assert.Equal((string)c.Get("input value"), value);
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, value)));
            });

            Register(TextSuite, "should render multiline auto-sized text in a narrow field for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Multiline);
                    d.Set("DA", "/Helv 0 Tf");
                    d.Set("Rect", L(0, 0, 5, 20));
                });
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, "AAAAAAAAAA")));
            });

            Register(TextSuite, "should render long multiline auto-sized text in a narrow field (bug 2069428)", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Multiline);
                    d.Set("DA", "/Helv 0 Tf");
                    d.Set("Rect", L(0, 0, 5, 75000));
                });
                string appearance = Appearance(w, Repeat("A", 50000));
                string[] lines = appearance.Split('\n');
                Assert.Equal((int)c.Get("appearance.split(\"\\n\").length"), lines.Length);
                Assert.Equal((string)c.Get("lines[0]"), lines[0]);
                Assert.Equal((string)c.Get("lines[1]"), lines[1]);
                Assert.Equal((string)c.Get("lines.at(-1)"), lines[lines.Length - 1]);
            });

            foreach (string rect in new[] { "[0, 0, 0, 75000]", "[0, 0, 4, 100]", "[0, 0, 200, 1]" })
            {
                string captured = rect;
                Register(TextSuite, "should not render text in a field which is too small (bug 2069428) [Rect " + rect + "]", c =>
                {
                    double[] r = captured.Trim('[', ']').Split(',').Select(s => double.Parse(s.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    TextWidgetAnnotation w = TextWith((x, d, f) =>
                    {
                        d.Set("Ff", AnnotationFieldFlag.Multiline);
                        d.Set("DA", "/Helv 0 Tf");
                        d.Set("Rect", L(r[0], r[1], r[2], r[3]));
                    });
                    Assert.Equal((string)c.Get("appearance"), Appearance(w, Repeat("A", 50000)));
                });
            }

            Register(TextSuite, "should render comb for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Comb);
                    d.Set("MaxLen", 4);
                });
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, "aa(aa)a\\")));
            });

            Register(TextSuite, "should render comb with Japanese text for printing", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Set("Ff", AnnotationFieldFlag.Comb);
                    d.Set("MaxLen", 4);
                    UseGoth(x, d, f);
                    d.Set("Rect", L(0, 0, 32, 10));
                });
                Assert.Equal(Norm((string)c.Get("appearance")), Norm(Appearance(w, AnnotationSpecOracle.Konnichiwa)));
            });

            foreach (string variant in new[] { "V unset", "V = \"\"", "V = \"saved\"" })
            {
                string v = variant;
                Register(TextSuite, "should keep the current and default text values separate (issue 22602) [" + v + "]", c =>
                {
                    var xref = new FakeXRef();
                    Dict parent = xref.D("FT", N("Tx"), "DV", "default");
                    if (v == "V = \"\"") parent.Set("V", "");
                    if (v == "V = \"saved\"") parent.Set("V", "saved");
                    TextWidgetAnnotation w = TextWith((x, d, f) => { d.Delete("FT"); d.Set("Parent", parent); }, xref.D("NeedAppearances", true), xref: xref);
                    OperatorList list = OpList(w);
                    Assert.Equal((bool)c.Get("opList.fnArray contains beginAnnotation"), HasFn(list, Ops.BeginAnnotation));
                    Assert.Equal((bool)c.Get("opList.fnArray includes showText"), HasFn(list, Ops.ShowText));
                });
            }

            Register(TextSuite, "should render regular text for printing using normal appearance", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) => d.Set("AP", x.D("N", new StringStream("0.1 0.2 0.3 rg", new Dict()))), widgetRef: Ref.Get(271, 0));
                OperatorList list = OpList(w);
                Assert.Equal(((string)c.Get("opList.fnArray")).Split(','), OpNames(list).Split(','));
                Assert.Equal((int)c.Get("opList.argsArray.length"), list.ArgsArray.Count);
                Assert.Equal(c.Get("opList.argsArray[0]"), Json(new object[] { list.ArgsArray[0][0], list.ArgsArray[0][1], list.ArgsArray[0][2], list.ArgsArray[0][3], list.ArgsArray[0][4] }));
                Assert.Equal(c.Get("opList.argsArray[1]"), Json(list.ArgsArray[1]));
            });

            Register(TextSuite, "should render the background of a small field without a default appearance", c =>
            {
                TextWidgetAnnotation w = TextWith((x, d, f) =>
                {
                    d.Delete("DA");
                    d.Set("Rect", L(0, 0, 4, 10));
                    d.Set("MK", x.D("BG", L(1, 0, 0)));
                });
                Entry(w, "test");
                OperatorList list = OpList(w);
                Assert.True(HasFn(list, Ops.SetFillRGBColor));
                Assert.True(HasColor(list, "#ff0000"));
            });

            Skip(TextSuite, "should not use its own canvas when the field has a zero dimension (bug 2069428)", "tests hasOwnCanvas of the HTML display layer");
            Skip(TextSuite, "should not use its own canvas when the field has a non-finite dimension [width Infinity]", "tests hasOwnCanvas of the HTML display layer");
            Skip(TextSuite, "should not use its own canvas when the field has a non-finite dimension [width NaN]", "tests hasOwnCanvas of the HTML display layer");
        }
    }
}
