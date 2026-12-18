// Original tests (Apache-2.0): the AcroForm model against the forms.json corpus subset and, when present, against the
// field objects pdf.js produced for the same files (PdfEngine/corpus/pdfjs-oracle/fields/<file>.json).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    /// <summary>A fact that is skipped (with the reason) while the pdf.js field oracle files are not in the repository.</summary>
    public sealed class FieldOracleFactAttribute : FactAttribute
    {
        public FieldOracleFactAttribute()
        {
            string dir = FormsCorpusFieldTests.OracleDir();
            if (!Directory.Exists(dir))
            {
                Skip = "The pdf.js field oracle (" + dir + ") is not in this branch; it is produced by the pdfjs-oracle task and "
                    + "this test runs once both are merged.";
            }
        }
    }

    public class FormsCorpusFieldTests
    {
        internal static string OracleDir()
        {
            return Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle", "fields");
        }

        private static JArray Files()
        {
            return (JArray)JObject.Parse(File.ReadAllText(Path.Combine(Corpus.EngineDir(), "corpus", "forms.json"), Encoding.UTF8))["files"];
        }

        private static string KindName(AcroFormFieldKind kind)
        {
            switch (kind)
            {
                case AcroFormFieldKind.Text: return "text";
                case AcroFormFieldKind.Signature: return "signature";
                case AcroFormFieldKind.ComboBox: return "combo";
                case AcroFormFieldKind.ListBox: return "list";
                case AcroFormFieldKind.PushButton: return "push";
                case AcroFormFieldKind.RadioButton: return "radio";
                case AcroFormFieldKind.CheckBox: return "check";
                default: return "unknown";
            }
        }

        private static PdfFile OpenListed(JToken f)
        {
            return PdfFile.Open(File.ReadAllBytes(Corpus.PdfPath((string)f["name"])), (string)f["password"]);
        }

        [Fact]
        public void TheModelMatchesTheRecordedFieldCountsTypesAndXfa()
        {
            int files = 0;
            foreach (JToken f in Files())
            {
                string name = (string)f["name"];
                PdfFile file = OpenListed(f);
                AcroForm form = file.AcroForm;
                Assert.True(form != null, name + ": no AcroForm");
                Assert.Equal((bool)f["hasXfa"], form.HasXfaEntry);

                // forms.json counts the two widgets of opt_demo.pdf's radio group 'veg' (listed in /Fields without their
                // parent) as two fields; the model, like pdf.js, has one field with two widgets.
                int expectedFields = (int)f["fieldCount"] - (name == "opt_demo.pdf" ? 1 : 0);
                Assert.Equal(expectedFields, form.Fields.Count);
                int widgets = 0;
                var kinds = new SortedDictionary<string, int>();
                foreach (AcroFormField field in form.Fields)
                {
                    widgets += field.Widgets.Count;
                    string kind = KindName(field.Kind);
                    int n;
                    kinds.TryGetValue(kind, out n);
                    kinds[kind] = n + 1;
                    // Every widget reads without an exception and agrees with its field.
                    foreach (FieldWidget w in field.Widgets)
                    {
                        WidgetAnnotation a = w.Annotation;
                        Assert.NotNull(a);
                        Assert.Equal(field.Kind, a.Kind == AcroFormFieldKind.Unknown ? field.Kind : a.Kind);
                    }
                }
                Assert.True((int)f["widgetCount"] == widgets, name + ": widgets " + widgets + " expected " + (int)f["widgetCount"]);
                var expectedTypes = new List<string>();
                foreach (JToken t in (JArray)f["fieldTypes"]) expectedTypes.Add((string)t);
                if (expectedTypes.Contains("unknown"))
                {
                    // forms.json was scanned along the /Kids path only: a widget listed in /Fields that has its field
                    // in /Parent (opt_demo.pdf) is "unknown" there, while the model, like pdf.js, inherits /FT from /Parent.
                    expectedTypes.Remove("unknown");
                    foreach (string t in expectedTypes) Assert.Contains(t, kinds.Keys);
                    Assert.DoesNotContain("unknown", kinds.Keys);
                }
                else
                {
                    Assert.Equal(expectedTypes, new List<string>(kinds.Keys));
                }

                // The pdf.js style field objects can be built for every file.
                Assert.NotNull(form.GetFieldObjects());
                files++;
            }
            Assert.InRange(files, 35, 60);
        }

        [Fact]
        public void IssueFifteenFiveNineSevenHasAWidgetThatNoFieldReaches()
        {
            // /AcroForm has /Field (a typo) instead of /Fields: pdf.js has no fields but still reads the page widget.
            PdfFile file = PdfFile.Open(File.ReadAllBytes(Corpus.PdfPath("issue15597.pdf")));
            AcroForm form = file.AcroForm;
            Assert.NotNull(form);
            Assert.False(form.HasFields);
            Assert.Null(form.FieldsArray);
            Assert.Empty(form.Fields);
            Assert.Empty(form.GetFieldObjects());

            FieldWidget orphan = Assert.Single(form.OrphanWidgets);
            Assert.Null(orphan.Field);
            Assert.Equal(0, orphan.PageIndex);
            var checkbox = Assert.IsType<ButtonWidgetAnnotation>(orphan.Annotation);
            Assert.Equal("Check Box1", checkbox.FieldName);
            Assert.True(checkbox.CheckBox);
            Assert.Equal("Yes", checkbox.ExportValue);
            Assert.Equal("Off", checkbox.FieldValue);
            Assert.Equal("/Helv 0 Tf 0 g ", checkbox.DefaultAppearance);
            Assert.Equal(checkbox.Id, file.Catalog.GetPage(0).GetAnnotations()[0].Id);
        }

        // ---- the pdf.js oracle ----

        private static JToken Norm(object value)
        {
            if (value == null) return JValue.CreateNull();
            var list = value as System.Collections.IList;
            if (list != null && !(value is string))
            {
                var arr = new JArray();
                foreach (object o in list) arr.Add(Norm(o));
                return arr;
            }
            return new JValue(value);
        }

        private static JToken Missing(JToken t)
        {
            return t == null ? JValue.CreateNull() : t;
        }

        private static void Compare(string file, string key, int index, JObject expected, FieldObject actual)
        {
            string where = file + " [" + key + "][" + index + "]";
            Assert.Equal((string)expected["type"], actual.Type);
            Assert.True(JToken.DeepEquals(Missing(expected["value"]), Norm(actual.Value)),
                where + ": value " + Missing(expected["value"]) + " != " + Norm(actual.Value));
            if (expected["defaultValue"] != null || actual.DefaultValue != null)
            {
                Assert.True(JToken.DeepEquals(Missing(expected["defaultValue"]), Norm(actual.DefaultValue)),
                    where + ": defaultValue " + Missing(expected["defaultValue"]) + " != " + Norm(actual.DefaultValue));
            }
            Assert.True(JToken.DeepEquals(Missing(expected["exportValues"]), Norm(actual.ExportValues)),
                where + ": exportValues " + Missing(expected["exportValues"]) + " != " + Norm(actual.ExportValues));
            if (expected["page"] != null) Assert.True((int)expected["page"] == actual.Page, where + ": page " + expected["page"] + " != " + actual.Page);
            if (expected["name"] != null) Assert.Equal((string)expected["name"], actual.Name);
            if (expected["readOnly"] != null) Assert.Equal((bool)expected["readOnly"], actual.ReadOnly);
            else if (expected["editable"] != null) Assert.Equal((bool)expected["editable"], actual.Editable);
            if (expected["required"] != null) Assert.Equal((bool)expected["required"], actual.Required);
            if (expected["hidden"] != null) Assert.Equal((bool)expected["hidden"], actual.Hidden);
            if (expected["multipleSelection"] != null) Assert.Equal((bool)expected["multipleSelection"], actual.MultipleSelection);
            if (expected["numItems"] != null) Assert.Equal((int)expected["numItems"], actual.NumItems);

            JToken items = expected["items"];
            if (items != null && items.Type == JTokenType.Array)
            {
                Assert.True(actual.Items != null, where + ": items");
                Assert.Equal(((JArray)items).Count, actual.Items.Count);
                for (int i = 0; i < actual.Items.Count; i++)
                {
                    Assert.True(JToken.DeepEquals(Missing(items[i]["exportValue"]), Norm(actual.Items[i].ExportValue)), where + ": item " + i + " exportValue");
                    Assert.True(JToken.DeepEquals(Missing(items[i]["displayValue"]), Norm(actual.Items[i].DisplayValue)), where + ": item " + i + " displayValue");
                }
            }
        }

        [Fact]
        public void TheOracleComparerAcceptsTheJsonShapePdfJsWritesAndRejectsDifferences()
        {
            var b = new FormPdfBuilder();
            FormFixtures.BuildFull(b);
            IDictionary<string, IList<FieldObject>> actual = PdfFile.Open(b.Build()).AcroForm.GetFieldObjects();

            JObject multi = JObject.Parse("{\"id\":\"1R\",\"name\":\"multilist\",\"value\":\"b\",\"defaultValue\":null,\"multipleSelection\":true,"
                + "\"type\":\"listbox\",\"editable\":true,\"hidden\":false,\"page\":0,\"numItems\":2,"
                + "\"items\":[{\"exportValue\":\"a\",\"displayValue\":\"a\"},{\"exportValue\":\"b\",\"displayValue\":\"b\"},"
                + "{\"exportValue\":\"c\",\"displayValue\":\"c\"},{\"exportValue\":\"d\",\"displayValue\":\"d\"}]}");
            Compare("self", "multilist", 0, multi, actual["multilist"][0]);
            multi["items"][2]["displayValue"] = "x";
            Assert.ThrowsAny<Exception>(() => Compare("self", "multilist", 0, multi, actual["multilist"][0]));

            JObject check = JObject.Parse("{\"name\":\"check\",\"value\":\"Choice1\",\"defaultValue\":\"Off\",\"exportValues\":\"Choice1\","
                + "\"type\":\"checkbox\",\"editable\":true,\"hidden\":false,\"page\":0}");
            Compare("self", "check", 0, check, actual["check"][0]);
            check["page"] = 1;
            Assert.ThrowsAny<Exception>(() => Compare("self", "check", 0, check, actual["check"][0]));

            // A list value as pdf.js writes it for a text field of a combo box with several values.
            JObject combo = JObject.Parse("{\"name\":\"combo\",\"value\":\"two\",\"type\":\"combobox\",\"editable\":true,\"page\":0}");
            Compare("self", "combo", 0, combo, actual["combo"][0]);
        }

        [FieldOracleFact]
        public void FieldObjectsMatchWhatPdfJsProduces()
        {
            int compared = 0;
            foreach (JToken f in Files())
            {
                string name = (string)f["name"];
                string oraclePath = Path.Combine(OracleDir(), name + ".json");
                if (!File.Exists(oraclePath)) continue;

                JToken root = JToken.Parse(File.ReadAllText(oraclePath, Encoding.UTF8));
                var expected = root as JObject ?? new JObject();
                IDictionary<string, IList<FieldObject>> actual = OpenListed(f).AcroForm.GetFieldObjects();

                var expectedNames = new List<string>();
                foreach (KeyValuePair<string, JToken> kv in expected) expectedNames.Add(kv.Key);
                var actualNames = new List<string>(actual.Keys);
                expectedNames.Sort(StringComparer.Ordinal);
                actualNames.Sort(StringComparer.Ordinal);
                Assert.Equal(expectedNames, actualNames);

                foreach (KeyValuePair<string, JToken> kv in expected)
                {
                    var list = (JArray)kv.Value;
                    IList<FieldObject> mine = actual[kv.Key];
                    Assert.True(list.Count == mine.Count, name + " [" + kv.Key + "]: " + list.Count + " field objects expected, " + mine.Count + " found");
                    for (int i = 0; i < list.Count; i++) Compare(name, kv.Key, i, (JObject)list[i], mine[i]);
                }
                compared++;
            }
            Assert.True(compared > 0, "the oracle directory has no file of forms.json");
        }
    }
}
