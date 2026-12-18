// Original tests (Apache-2.0) executing the field-data cases of pdf.js test/unit/annotation_spec.js (commit 79cabe36),
// as transcribed in Forms/Oracles/AnnotationSpecOracle*.cs: the inputs are rebuilt here as dictionaries and the expected
// values are read from the oracle table. Appearance, saving and rendering cases are classified in NotFieldData.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Tests.Document;
using PdfViewerLibrary.Engine.Tests.Forms.Oracles;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class AnnotationSpecFieldTests
    {
        private static readonly Dictionary<string, Action<OracleCase>> Handlers = new Dictionary<string, Action<OracleCase>>();

        // Cases whose expected values are appearance streams, saved bytes, operator lists or scripting data (actions, URLs),
        // which the field model leaves out.
        private static readonly string[] NotFieldDataMarkers =
        {
            "for printing", "should save", "should compress and save", "should render", "should not render", "should not wrap",
            "should not use its own canvas", "should not draw", "should construct the appearances", "should construct round", "should use the /MK", "should keep the /MK",
            "field which is too small", "get field object for usage in JS sandbox", "text content", "URL in A",
        };

        private static bool IsNotFieldData(OracleCase c)
        {
            foreach (string marker in NotFieldDataMarkers)
            {
                if (c.Test.Contains(marker)) return true;
            }
            return false;
        }

        static AnnotationSpecFieldTests()
        {
            RegisterWidgetCases();
            RegisterTextCases();
            RegisterButtonCases();
            RegisterChoiceCases();
        }

        // ---- helpers ----

        private static Dict Annot(FakeXRef xref, string ft, params object[] kv)
        {
            Dict d = xref.D("Type", N("Annot"), "Subtype", N("Widget"));
            if (ft != null) d.Set("FT", N(ft));
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        // The widget annotation Page.GetAnnotations() makes of the dictionary (a reference when widgetRef is given).
        private static T Widget<T>(FakeXRef xref, Dict d, Dict acroForm = null, Ref widgetRef = null) where T : WidgetAnnotation
        {
            Ref pagesRef = xref.Add(900, xref.D("Type", N("Pages"), "Count", 1, "Kids", L()));
            Dict cat = xref.D("Type", N("Catalog"), "Pages", pagesRef);
            if (acroForm != null) cat.Set("AcroForm", acroForm);
            var catalog = new Catalog(cat, xref);
            object entry = d;
            if (widgetRef != null)
            {
                xref.Add(widgetRef.Num, d);
                entry = widgetRef;
            }
            var page = new Page(catalog, xref.D("Type", N("Page"), "Annots", L(entry)), null, 0);
            IList<Annotation> annots = page.GetAnnotations();
            Assert.Single(annots);
            Assert.IsType<T>(annots[0]);
            return (T)annots[0];
        }

        private static Dict TextDict(FakeXRef xref, params object[] kv)
        {
            Ref helv = xref.Add(314, xref.D("BaseFont", N("Helvetica"), "Type", N("Font"), "Subtype", N("Type1")));
            Dict d = Annot(xref, "Tx");
            d.Set("DA", "/Helv 5 Tf");
            d.Set("DR", xref.D("Font", xref.D("Helv", helv)));
            d.Set("Rect", L(0, 0, 32, 10));
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        private static Dict ChoiceDict(FakeXRef xref, params object[] kv)
        {
            Ref helv = xref.Add(314, xref.D("BaseFont", N("Helvetica"), "Type", N("Font"), "Subtype", N("Type1")));
            Dict d = Annot(xref, "Ch");
            d.Set("DA", "/Helv 5 Tf");
            d.Set("DR", xref.D("Font", xref.D("Helv", helv)));
            d.Set("Rect", L(0, 0, 32, 10));
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        private static void Register(string suite, string test, Action<OracleCase> handler)
        {
            Handlers[suite + " > " + test] = handler;
        }

        private static List<string> Strings(object value)
        {
            var list = new List<string>();
            foreach (object o in (System.Collections.IEnumerable)value) list.Add((string)o);
            return list;
        }

        private static void AssertOptions(AnnotationSpecOracle.ChoiceOption[] expected, IList<FieldOption> actual)
        {
            Assert.Equal(expected.Length, actual.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].ExportValue, actual[i].ExportValue);
                Assert.Equal(expected[i].DisplayValue, actual[i].DisplayValue);
            }
        }

        // ---- WidgetAnnotation ----

        private static void RegisterWidgetCases()
        {
            const string suite = "WidgetAnnotation";

            Register(suite, "should honor scripted visibility over NoView", c =>
            {
                var xref = new FakeXRef();
                WidgetAnnotation w = Widget<WidgetAnnotation>(xref, Annot(xref, null, "F", 32), widgetRef: Ref.Get(20, 0));
                Assert.Equal((int)c.Get("annotation.flags"), w.Flags);
                // Without scripting a NoView widget is not drawn on the canvas ("with empty entry" false); it is hidden.
                Assert.Equal((bool)c.Get("mustBeViewed(storage, false) with empty entry"), w.MustBeViewed());
                Assert.True(w.Hidden);
                Assert.True(w.Viewable);
            });

            Register(suite, "should handle unknown field names", c =>
            {
                var xref = new FakeXRef();
                Assert.Equal(c.Get("data.fieldName"), Widget<WidgetAnnotation>(xref, Annot(xref, null), widgetRef: Ref.Get(20, 0)).FieldName);
            });

            Register(suite, "should construct the field name when there are no ancestors", c =>
            {
                var xref = new FakeXRef();
                Assert.Equal(c.Get("data.fieldName"), Widget<WidgetAnnotation>(xref, Annot(xref, null, "T", "foo")).FieldName);
            });

            Register(suite, "should construct the field name when there are ancestors", c =>
            {
                var xref = new FakeXRef();
                Dict first = xref.D("T", "foo");
                Dict second = xref.D("Parent", first, "T", "bar");
                Assert.Equal(c.Get("data.fieldName"), Widget<WidgetAnnotation>(xref, Annot(xref, null, "Parent", second, "T", "baz")).FieldName);
            });

            Register(suite, "should construct the field name if a parent is not a dictionary (issue 8143)", c =>
            {
                var xref = new FakeXRef();
                Dict parent = xref.D("Parent", null, "T", "foo");
                Assert.Equal(c.Get("data.fieldName"), Widget<WidgetAnnotation>(xref, Annot(xref, null, "Parent", parent, "T", "bar")).FieldName);
            });
        }

        // ---- TextWidgetAnnotation ----

        private static void AssertTextFlags(OracleCase c, TextWidgetAnnotation w)
        {
            if (c.Has("data.textAlignment")) Assert.Equal((int?)c.Get("data.textAlignment"), w.TextAlignment);
            if (c.Has("data.maxLen")) Assert.Equal((int)c.Get("data.maxLen"), w.MaxLen);
            if (c.Has("data.readOnly")) Assert.Equal((bool)c.Get("data.readOnly"), w.ReadOnly);
            if (c.Has("data.hidden")) Assert.Equal((bool)c.Get("data.hidden"), w.Hidden);
            if (c.Has("data.multiLine")) Assert.Equal((bool)c.Get("data.multiLine"), w.MultiLine);
            if (c.Has("data.comb")) Assert.Equal((bool)c.Get("data.comb"), w.Comb);
        }

        private static void RegisterCombCase(string suffix, int ff, int? maxLen)
        {
            Register("TextWidgetAnnotation", "should only accept comb fields when the flags are valid [" + suffix + "]", c =>
            {
                var xref = new FakeXRef();
                Dict d = TextDict(xref, "Ff", ff);
                if (maxLen.HasValue) d.Set("MaxLen", maxLen.Value);
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, d));
            });
        }

        private static void RegisterTextCases()
        {
            const string suite = "TextWidgetAnnotation";

            Register(suite, "should handle unknown text alignment, maximum length and flags", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref)));
            });

            foreach (string v in new[] { "V unset", "V = \"\"", "V = \"saved\"" })
            {
                string variant = v;
                Register(suite, "should keep the current and default text values separate (issue 22602) [" + variant + "]", c =>
                {
                    var xref = new FakeXRef();
                    Dict parent = xref.D("FT", N("Tx"), "DV", "default");
                    if (variant == "V = \"\"") parent.Set("V", "");
                    if (variant == "V = \"saved\"") parent.Set("V", "saved");
                    Dict d = TextDict(xref);
                    d.Delete("FT");
                    d.Set("Parent", parent);
                    var w = Widget<TextWidgetAnnotation>(xref, d, xref.D("NeedAppearances", true));
                    FieldObject field = w.GetFieldObject();
                    Assert.Equal(c.Get("field.value"), field.Value);
                    Assert.Equal(c.Get("field.defaultValue"), field.DefaultValue);
                    Assert.Equal("text", field.Type);
                });
            }

            Register(suite, "should not set invalid text alignment, maximum length and flags", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref, "Q", "center", "MaxLen", "five", "Ff", "readonly")));
            });

            Register(suite, "should set valid text alignment, maximum length and flags", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref, "Q", 1, "MaxLen", 20, "Ff", AnnotationFieldFlag.ReadOnly + AnnotationFieldFlag.Multiline)));
            });

            Register(suite, "should inherit text alignment from acroform", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref), xref.D("Q", 2)));
            });

            Register(suite, "should not inherit text alignment from acroform if field has its own", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref, "Q", 0), xref.D("Q", 2)));
            });

            Register(suite, "should reject comb fields without a maximum length", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref, "Ff", AnnotationFieldFlag.Comb)));
            });

            Register(suite, "should accept comb fields with a maximum length", c =>
            {
                var xref = new FakeXRef();
                AssertTextFlags(c, Widget<TextWidgetAnnotation>(xref, TextDict(xref, "MaxLen", 20, "Ff", AnnotationFieldFlag.Comb)));
            });

            RegisterCombCase("COMB+MULTILINE+PASSWORD+FILESELECT", (1 << 24) + (1 << 12) + (1 << 13) + (1 << 20), 20);
            RegisterCombCase("COMB+MULTILINE+PASSWORD", (1 << 24) + (1 << 12) + (1 << 13), 20);
            RegisterCombCase("COMB+MULTILINE", (1 << 24) + (1 << 12), 20);
            RegisterCombCase("COMB", 1 << 24, 20);
        }

        // ---- ButtonWidgetAnnotation ----

        private static Dict ButtonDict(FakeXRef xref, params object[] kv)
        {
            Dict d = Annot(xref, "Btn");
            for (int i = 0; i < kv.Length; i += 2) d.Set((string)kv[i], kv[i + 1]);
            return d;
        }

        // /AP << /N << state null ... >> >>; the values of the states are not used.
        private static Dict Appearance(FakeXRef xref, params string[] states)
        {
            Dict n = xref.D();
            foreach (string s in states) n.Set(s, 0);
            return xref.D("N", n);
        }

        private static void AssertButton(OracleCase c, ButtonWidgetAnnotation w)
        {
            if (c.Has("data.checkBox")) Assert.Equal((bool)c.Get("data.checkBox"), w.CheckBox);
            if (c.Has("data.radioButton")) Assert.Equal((bool)c.Get("data.radioButton"), w.RadioButton);
            if (c.Has("data.pushButton")) Assert.Equal((bool)c.Get("data.pushButton"), w.PushButton);
            if (c.Has("data.fieldValue")) Assert.Equal(c.Get("data.fieldValue"), w.FieldValue);
            if (c.Has("data.defaultFieldValue")) Assert.Equal(c.Get("data.defaultFieldValue"), w.DefaultFieldValue);
            if (c.Has("data.exportValue")) Assert.Equal(c.Get("data.exportValue"), w.ExportValue);
            if (c.Has("data.buttonValue")) Assert.Equal(c.Get("data.buttonValue"), w.ButtonValue);
            if (c.Has("data.alternativeText")) Assert.Equal(c.Get("data.alternativeText"), w.AlternativeText);
        }

        private static void RegisterButtonCases()
        {
            const string suite = "ButtonWidgetAnnotation";

            Register(suite, "should handle checkboxes with export value", c =>
            {
                var xref = new FakeXRef();
                Dict d = ButtonDict(xref, "V", N("Checked"), "DV", N("Off"), "AP", Appearance(xref, "Off", "Checked"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d, widgetRef: Ref.Get(124, 0)));
            });

            Register(suite, "should handle checkboxes with an Opt export value", c =>
            {
                var xref = new FakeXRef();
                Dict d = ButtonDict(xref, "V", N("0"), "DV", N("0"), "Opt", L("I Agree to terms"), "AP", Appearance(xref, "Off", "0"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d, widgetRef: Ref.Get(124, 0)));
            });

            Register(suite, "should handle checkboxes with an Opt export value in the parent", c =>
            {
                var xref = new FakeXRef();
                Ref parentRef = Ref.Get(125, 0);
                Dict parent = xref.D("V", N("CheckedState"), "DV", N("CheckedState"), "Kids", L(Ref.Get(124, 0)), "T", "CheckboxGroup", "Opt", L("I Agree to terms"));
                xref.Add(125, parent);
                Dict d = ButtonDict(xref, "AP", Appearance(xref, "Off", "CheckedState"), "Parent", parentRef);
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d, widgetRef: Ref.Get(124, 0)));
            });

            Register(suite, "should handle checkboxes without export value", c =>
            {
                var xref = new FakeXRef();
                Dict d = ButtonDict(xref, "V", N("Checked"), "DV", N("Off"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d, widgetRef: Ref.Get(124, 0)));
            });

            Register(suite, "should handle checkboxes without /Off appearance", c =>
            {
                var xref = new FakeXRef();
                Dict d = ButtonDict(xref, "V", N("Checked"), "DV", N("Off"), "AP", Appearance(xref, "Checked"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d, widgetRef: Ref.Get(124, 0)));
            });

            Register(suite, "should synthesize a checked appearance for checkboxes without an /AP", c =>
            {
                var xref = new FakeXRef();
                Dict d = ButtonDict(xref, "V", N("Checked"), "Rect", L(0, 0, 20, 20));
                var w = Widget<ButtonWidgetAnnotation>(xref, d, widgetRef: Ref.Get(124, 0));
                Assert.Equal((bool)c.Get("annotation.data.checkBox"), w.CheckBox);
                Assert.Equal(c.Get("annotation.data.exportValue"), w.ExportValue);
                Assert.Equal("124R", w.Id);
            });

            Register(suite, "should handle radio buttons with a field value", c =>
            {
                var xref = new FakeXRef();
                Dict parent = xref.D("V", N("1"));
                Dict d = ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parent, "AP", Appearance(xref, "2"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d));
            });

            Register(suite, "should handle radio buttons with an Opt export value", c =>
            {
                var xref = new FakeXRef();
                Dict parent = xref.D("V", N("1"), "Opt", L("Apple", "Banane", "Cherry"));
                Dict d = ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parent, "AP", Appearance(xref, "2"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d));
            });

            Register(suite, "should not map non-canonical numeric radio states through Opt", c =>
            {
                var xref = new FakeXRef();
                Dict parent = xref.D("V", N("02"), "Opt", L("Apple", "Banane", "Cherry"));
                Dict d = ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parent, "AP", Appearance(xref, "02"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d));
            });

            Register(suite, "should handle radio buttons with non-numeric Opt export values", c =>
            {
                var xref = new FakeXRef();
                Ref parentRef = Ref.Get(125, 0);
                xref.Add(125, xref.D("V", N("BananaState"), "Kids", L(Ref.Get(122, 0), Ref.Get(123, 0), Ref.Get(124, 0)), "T", "Fruits",
                    "Opt", L("Apple", "Banane", "Cherry")));
                xref.Add(122, ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parentRef, "AP", Appearance(xref, "AppleState")));
                xref.Add(123, ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parentRef, "AP", Appearance(xref, "BananaState")));
                Dict cherry = ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parentRef, "AP", Appearance(xref, "CherryState"));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, cherry, widgetRef: Ref.Get(124, 0)));
            });

            Register(suite, "should handle radio buttons with a field value that's not an ASCII string", c =>
            {
                var xref = new FakeXRef();
                string name = "\u0091I=\u0091\u00f0\u0093\u00e0\u0097e3";
                Dict parent = xref.D("V", N(name));
                Dict d = ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "Parent", parent, "AP", Appearance(xref, name));
                AssertButton(c, Widget<ButtonWidgetAnnotation>(xref, d));
            });

            Register(suite, "should handle radio buttons without a field value", c =>
            {
                var xref = new FakeXRef();
                Dict d = ButtonDict(xref, "Ff", AnnotationFieldFlag.Radio, "AP", Appearance(xref, "2"));
                var w = Widget<ButtonWidgetAnnotation>(xref, d);
                AssertButton(c, w);
                Assert.Equal("Off", w.DefaultFieldValue);
            });

            Register(suite, "should handle push buttons", c =>
            {
                var xref = new FakeXRef();
                Dict action = xref.D("S", N("JavaScript"), "JS", "do_something();");
                var w = Widget<ButtonWidgetAnnotation>(xref, ButtonDict(xref, "Ff", AnnotationFieldFlag.PushButton, "A", action));
                AssertButton(c, w);
                // The actions themselves are scripting data and left out; the button has an action, so it is not tooltip only.
                Assert.False(w.IsTooltipOnly);
            });

            Register(suite, "should handle push buttons that act as a tooltip only", c =>
            {
                var xref = new FakeXRef();
                var w = Widget<ButtonWidgetAnnotation>(xref, ButtonDict(xref, "Ff", AnnotationFieldFlag.PushButton, "TU", "An alternative text"));
                AssertButton(c, w);
                Assert.True(w.IsTooltipOnly);
            });
        }

        // ---- ChoiceWidgetAnnotation ----

        private static void RegisterChoiceCases()
        {
            const string suite = "ChoiceWidgetAnnotation";

            Register(suite, "should handle missing option arrays", c =>
            {
                var xref = new FakeXRef();
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref), widgetRef: Ref.Get(122, 0));
                AssertOptions((AnnotationSpecOracle.ChoiceOption[])c.Get("data.options"), w.Options);
            });

            Register(suite, "should handle option arrays with array elements", c =>
            {
                var xref = new FakeXRef();
                Ref bar = xref.Add(20, "Bar");
                Ref one = xref.Add(10, L("bar_export", bar));
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "Opt", L(L("foo_export", "Foo"), one)));
                AssertOptions((AnnotationSpecOracle.ChoiceOption[])c.Get("data.options"), w.Options);
            });

            Register(suite, "should handle option arrays with string elements", c =>
            {
                var xref = new FakeXRef();
                Ref bar = xref.Add(10, "Bar");
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "Opt", L("Foo", bar)));
                AssertOptions((AnnotationSpecOracle.ChoiceOption[])c.Get("data.options"), w.Options);
            });

            Register(suite, "should handle inherited option arrays (issue 8094)", c =>
            {
                var xref = new FakeXRef();
                Dict parent = xref.D("Opt", L(L("Value1", "Description1"), L("Value2", "Description2")));
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "Parent", parent));
                AssertOptions((AnnotationSpecOracle.ChoiceOption[])c.Get("data.options"), w.Options);
            });

            Register(suite, "should decode form values", c =>
            {
                var xref = new FakeXRef();
                const string encoded = "\u00fe\u00ff\u0000F\u0000o\u0000o";
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "Opt", L(encoded), "V", encoded, "DV", N("foo")));
                Assert.Equal((string[])c.Get("data.fieldValue"), w.SelectedValues);
                Assert.Equal(c.Get("data.defaultFieldValue"), w.DefaultFieldValue);
                AssertOptions((AnnotationSpecOracle.ChoiceOption[])c.Get("data.options"), w.Options);
            });

            Register(suite, "should convert the field value to an array [V null]", c =>
            {
                var xref = new FakeXRef();
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "V", null));
                Assert.Equal((string[])c.Get("data.fieldValue"), w.SelectedValues);
            });

            Register(suite, "should convert the field value to an array [V \"Foo\"]", c =>
            {
                var xref = new FakeXRef();
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "V", "Foo"));
                Assert.Equal((string[])c.Get("data.fieldValue"), w.SelectedValues);
            });

            Register(suite, "should convert the field value to an array [V [\"Foo\", \"Bar\"]]", c =>
            {
                var xref = new FakeXRef();
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "V", L("Foo", "Bar")));
                Assert.Equal((string[])c.Get("data.fieldValue"), w.SelectedValues);
            });

            Register(suite, "should read the indices from the parent field (issue 22720)", c =>
            {
                var xref = new FakeXRef();
                Dict parent = xref.D("T", "choice", "Opt", L("A", "B", "A"), "V", "A", "I", L(2));
                var w = Widget<ChoiceWidgetAnnotation>(xref, ChoiceDict(xref, "Parent", parent));
                Assert.Equal((int[])c.Get("data.selectedIndices"), w.SelectedIndices);
                Assert.True(w.HasIndices);
            });

            Action<OracleCase> flags = c =>
            {
                var xref = new FakeXRef();
                Dict d = ChoiceDict(xref);
                if (c.Test == "should not set invalid flags") d.Set("Ff", "readonly");
                if (c.Test == "should set valid flags") d.Set("Ff", AnnotationFieldFlag.ReadOnly + AnnotationFieldFlag.Combo + AnnotationFieldFlag.MultiSelect);
                var w = Widget<ChoiceWidgetAnnotation>(xref, d);
                Assert.Equal((bool)c.Get("data.readOnly"), w.ReadOnly);
                Assert.Equal((bool)c.Get("data.hidden"), w.Hidden);
                Assert.Equal((bool)c.Get("data.combo"), w.Combo);
                Assert.Equal((bool)c.Get("data.multiSelect"), w.MultiSelect);
            };
            Register(suite, "should handle unknown flags", flags);
            Register(suite, "should not set invalid flags", flags);
            Register(suite, "should set valid flags", flags);
        }

        // ---- the theory ----

        public static IEnumerable<object[]> Cases()
        {
            foreach (OracleCase c in AnnotationSpecOracle.All) yield return new object[] { c.Suite + " > " + c.Test };
        }

        private static OracleCase Find(string key)
        {
            foreach (OracleCase c in AnnotationSpecOracle.All)
            {
                if (c.Suite + " > " + c.Test == key) return c;
            }
            throw new KeyNotFoundException(key);
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void OracleCase(string key)
        {
            OracleCase c = Find(key);
            Action<OracleCase> handler;
            if (Handlers.TryGetValue(key, out handler))
            {
                handler(c);
                return;
            }
            Assert.True(IsNotFieldData(c), "no field-data test for oracle case: " + key);
        }

        [Fact]
        public void EveryHandlerMatchesAnOracleCaseAndNoFieldDataCaseIsSkipped()
        {
            var keys = new HashSet<string>();
            foreach (OracleCase c in AnnotationSpecOracle.All) keys.Add(c.Suite + " > " + c.Test);
            foreach (string handlerKey in Handlers.Keys) Assert.True(keys.Contains(handlerKey), "handler without oracle case: " + handlerKey);
            int executed = 0;
            foreach (OracleCase c in AnnotationSpecOracle.All)
            {
                string key = c.Suite + " > " + c.Test;
                if (Handlers.ContainsKey(key)) executed++;
                else Assert.True(IsNotFieldData(c), "case is neither executed nor classified: " + key);
            }
            Assert.True(executed >= 45, "executed oracle cases: " + executed);
        }
    }
}
