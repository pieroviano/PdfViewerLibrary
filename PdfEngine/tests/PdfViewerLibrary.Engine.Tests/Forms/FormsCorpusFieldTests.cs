// Original tests (Apache-2.0): the AcroForm model against the forms.json corpus subset and, when present, against the
// field objects pdf.js produced for the same files (PdfEngine/corpus/pdfjs-oracle/fields/<file>.json).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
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

        private readonly Xunit.Abstractions.ITestOutputHelper _output;

        public FormsCorpusFieldTests(Xunit.Abstractions.ITestOutputHelper output)
        {
            _output = output;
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

                Assert.Equal((int)f["fieldCount"], form.Fields.Count);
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
                Assert.Equal(expectedTypes, new List<string>(kinds.Keys));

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

        /// <summary>
        /// Differences from pdf.js that are accepted, as "file|property" (property: the name of the compared member, e.g.
        /// "field.value" or "widget.rect") with the reason. A difference that matches no entry fails the test and an
        /// entry that matches no difference fails it too, so the list cannot go stale.
        /// </summary>
        internal static readonly Dictionary<string, string> AllowedDifferences = new Dictionary<string, string>
        {
        };

        private sealed class Diffs
        {
            public readonly List<string> Items = new List<string>();
            public readonly List<string> Keys = new List<string>();

            public void Add(string file, string scope, string prop, object expected, object actual)
            {
                Keys.Add(file + "|" + prop);
                Items.Add(file + " | " + scope + " | " + prop + ": pdf.js " + Show(expected) + ", model " + Show(actual));
            }

            private static string Show(object o)
            {
                var token = o as JToken;
                string s = o == null ? "null" : token != null ? token.ToString(Newtonsoft.Json.Formatting.None) : o.ToString();
                return s.Length > 160 ? s.Substring(0, 160) + "..." : s.Replace("\r", " ").Replace("\n", " ");
            }
        }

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

        private static bool Same(JToken e, JToken a, double tolerance)
        {
            e = Missing(e);
            a = Missing(a);
            if (e.Type == JTokenType.Array && a.Type == JTokenType.Array)
            {
                if (e.Count() != a.Count()) return false;
                for (int i = 0; i < e.Count(); i++) if (!Same(e[i], a[i], tolerance)) return false;
                return true;
            }
            bool en = e.Type == JTokenType.Integer || e.Type == JTokenType.Float;
            bool an = a.Type == JTokenType.Integer || a.Type == JTokenType.Float;
            if (en && an) return Math.Abs((double)e - (double)a) <= tolerance;
            return JToken.DeepEquals(e, a);
        }

        private static void Check(Diffs d, string file, string scope, string prop, JToken expected, object actual, double tolerance = 0)
        {
            JToken a = actual as JToken ?? Norm(actual);
            if (!Same(expected, a, tolerance)) d.Add(file, scope, prop, Missing(expected), a);
        }

        private static JToken Items(IList<FieldOption> items)
        {
            if (items == null) return JValue.CreateNull();
            var arr = new JArray();
            foreach (FieldOption o in items)
            {
                arr.Add(new JObject { { "exportValue", o.ExportValue }, { "displayValue", o.DisplayValue } });
            }
            return arr;
        }

        private static void CompareField(Diffs d, string file, string key, int index, JObject e, FieldObject a)
        {
            string scope = "field [" + key + "][" + index + "]";
            Check(d, file, scope, "field.type", e["type"], a.Type);
            Check(d, file, scope, "field.value", e["value"], a.Value);
            Check(d, file, scope, "field.defaultValue", e["defaultValue"], a.DefaultValue);
            Check(d, file, scope, "field.exportValues", e["exportValues"], a.ExportValues);
            Check(d, file, scope, "field.page", e["page"], a.Page);
            Check(d, file, scope, "field.name", e["name"], a.Name);
            Check(d, file, scope, "field.id", e["id"], a.Id);
            string type = (string)e["type"];
            // pdf.js signature field objects only have id, value, page and type.
            if (type != "signature")
            {
                Check(d, file, scope, "field.rotation", e["rotation"], a.Rotation);
                Check(d, file, scope, "field.strokeColor", e["strokeColor"], a.StrokeColor);
                Check(d, file, scope, "field.fillColor", e["fillColor"], a.FillColor);
            }
            if (type == "") Check(d, file, scope, "field.kidIds", e["kidIds"], a.KidIds);
            else if (type != "signature")
            {
                Check(d, file, scope, "field.hidden", e["hidden"], a.Hidden);
                Check(d, file, scope, "field.rect", e["rect"], a.Rect, 0.01);
            }
            if (e["editable"] != null) Check(d, file, scope, "field.editable", e["editable"], a.Editable);
            if (e["readOnly"] != null) Check(d, file, scope, "field.readOnly", e["readOnly"], a.ReadOnly);
            if (e["required"] != null) Check(d, file, scope, "field.required", e["required"], a.Required);
            if (type == "text")
            {
                Check(d, file, scope, "field.multiline", e["multiline"], a.MultiLine);
                Check(d, file, scope, "field.password", e["password"], a.Password);
                Check(d, file, scope, "field.charLimit", e["charLimit"], a.CharLimit);
                Check(d, file, scope, "field.comb", e["comb"], a.Comb);
            }
            if (type == "combobox" || type == "listbox")
            {
                Check(d, file, scope, "field.multipleSelection", e["multipleSelection"], a.MultipleSelection);
                Check(d, file, scope, "field.numItems", e["numItems"], a.NumItems);
                Check(d, file, scope, "field.items", e["items"], Items(a.Items));
                JToken indices = a.MultipleSelection
                    ? Norm(a.SelectedIndices)
                    : (JToken)new JValue(a.SelectedIndices != null && a.SelectedIndices.Count > 0 ? a.SelectedIndices[0] : -1);
                Check(d, file, scope, "field.currentValueIndices", e["currentValueIndices"], indices);
            }
        }

        private static void CompareFieldObjects(Diffs d, string file, JObject expected, IDictionary<string, IList<FieldObject>> actual)
        {
            var expectedNames = new List<string>();
            foreach (KeyValuePair<string, JToken> kv in expected) expectedNames.Add(kv.Key);
            var actualNames = new List<string>(actual.Keys);
            expectedNames.Sort(StringComparer.Ordinal);
            actualNames.Sort(StringComparer.Ordinal);
            foreach (string n in expectedNames)
            {
                if (!actualNames.Contains(n)) d.Add(file, "fields", "field.names", n, "(missing)");
            }
            foreach (string n in actualNames)
            {
                if (!expectedNames.Contains(n)) d.Add(file, "fields", "field.names", "(missing)", n);
            }
            foreach (KeyValuePair<string, JToken> kv in expected)
            {
                IList<FieldObject> mine;
                if (!actual.TryGetValue(kv.Key, out mine)) continue;
                var list = (JArray)kv.Value;
                if (list.Count != mine.Count)
                {
                    d.Add(file, "field [" + kv.Key + "]", "field.count", list.Count, mine.Count);
                    continue;
                }
                for (int i = 0; i < list.Count; i++) CompareField(d, file, kv.Key, i, (JObject)list[i], mine[i]);
            }
        }

        // pdf.js parseDefaultAppearance for the operators a /DA string uses: Tf, g and rg.
        private static JObject ParseDefaultAppearance(string da)
        {
            string fontName = string.Empty;
            double fontSize = 0;
            int[] color = { 0, 0, 0 };
            var operands = new List<string>();
            foreach (string token in da.Split(new[] { ' ', '\t', '\r', '\n', '\f', '\0' }, StringSplitOptions.RemoveEmptyEntries))
            {
                double number;
                if (token[0] == '/' || double.TryParse(token, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number))
                {
                    operands.Add(token);
                    continue;
                }
                switch (token)
                {
                    case "Tf":
                        if (operands.Count >= 2)
                        {
                            string name = operands[operands.Count - 2];
                            double size;
                            if (name[0] == '/') fontName = name.Substring(1);
                            if (double.TryParse(operands[operands.Count - 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out size) && size > 0) fontSize = size;
                        }
                        break;
                    case "g":
                        if (operands.Count >= 1) color = new[] { Byte(operands[operands.Count - 1]), Byte(operands[operands.Count - 1]), Byte(operands[operands.Count - 1]) };
                        break;
                    case "rg":
                        if (operands.Count >= 3) color = new[] { Byte(operands[operands.Count - 3]), Byte(operands[operands.Count - 2]), Byte(operands[operands.Count - 1]) };
                        break;
                    case "k":
                        throw new NotSupportedException("a CMYK default appearance colour needs the pdf.js colour conversion: " + da);
                }
                operands.Clear();
            }
            return new JObject { { "fontSize", fontSize }, { "fontName", fontName }, { "fontColor", new JArray(color) } };
        }

        private static int Byte(string operand)
        {
            double v;
            if (!double.TryParse(operand, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return 0;
            return (int)Math.Round(Math.Min(1, Math.Max(0, v)) * 255, MidpointRounding.ToEven);
        }

        private static string ExpectedTypeName(string fieldType)
        {
            switch (fieldType)
            {
                case "Tx": return typeof(TextWidgetAnnotation).Name;
                case "Btn": return typeof(ButtonWidgetAnnotation).Name;
                case "Ch": return typeof(ChoiceWidgetAnnotation).Name;
                case "Sig": return typeof(SignatureWidgetAnnotation).Name;
                default: return typeof(WidgetAnnotation).Name;
            }
        }

        private static void CompareWidget(Diffs d, string file, JObject e, WidgetAnnotation a)
        {
            string scope = "widget " + e["id"];
            Check(d, file, scope, "widget.id", e["id"], a.Id);
            Check(d, file, scope, "widget.class", ExpectedTypeName((string)e["fieldType"]), a.GetType().Name);
            Check(d, file, scope, "widget.fieldName", e["fieldName"], a.FieldName);
            Check(d, file, scope, "widget.fieldType", e["fieldType"], a.FieldType);
            Check(d, file, scope, "widget.fieldValue", e["fieldValue"], a.FieldValue);
            Check(d, file, scope, "widget.rect", e["rect"], a.Rect, 0.01);
            Check(d, file, scope, "widget.hidden", e["hidden"], a.Hidden);
            Check(d, file, scope, "widget.readOnly", e["readOnly"], a.ReadOnly);

            var button = a as ButtonWidgetAnnotation;
            if (button != null)
            {
                Check(d, file, scope, "widget.checkBox", e["checkBox"], button.CheckBox);
                Check(d, file, scope, "widget.radioButton", e["radioButton"], button.RadioButton);
                Check(d, file, scope, "widget.pushButton", e["pushButton"], button.PushButton);
                Check(d, file, scope, "widget.exportValue", e["exportValue"], button.CheckBox ? button.ExportValue : null);
                Check(d, file, scope, "widget.buttonValue", e["buttonValue"], button.RadioButton ? button.ButtonValue : null);
            }
            var choice = a as ChoiceWidgetAnnotation;
            if (choice != null)
            {
                Check(d, file, scope, "widget.options", e["options"], Items(choice.Options));
                Check(d, file, scope, "widget.combo", e["combo"], choice.Combo);
                Check(d, file, scope, "widget.multiSelect", e["multiSelect"], choice.MultiSelect);
            }
            var text = a as TextWidgetAnnotation;
            if (text != null)
            {
                Check(d, file, scope, "widget.comb", e["comb"], text.Comb);
                Check(d, file, scope, "widget.multiLine", e["multiLine"], text.MultiLine);
                Check(d, file, scope, "widget.maxLen", e["maxLen"], text.MaxLen);
                Check(d, file, scope, "widget.textAlignment", e["textAlignment"], text.TextAlignment);
            }
            JObject da = ParseDefaultAppearance(a.DefaultAppearance);
            Check(d, file, scope, "widget.defaultAppearance.fontName", e["defaultAppearance"]["fontName"], da["fontName"]);
            Check(d, file, scope, "widget.defaultAppearance.fontSize", e["defaultAppearance"]["fontSize"], da["fontSize"]);
            Check(d, file, scope, "widget.defaultAppearance.fontColor", e["defaultAppearance"]["fontColor"], da["fontColor"]);
        }

        private static void CompareWidgets(Diffs d, string file, PdfFile pdf, JObject root)
        {
            int numPages = pdf.Catalog.NumPages;
            Check(d, file, "document", "document.numPages", root["numPages"], numPages);
            var byPage = new Dictionary<int, List<JObject>>();
            foreach (JToken w in (JArray)root["widgets"])
            {
                int page = (int)w["page"] - 1;
                List<JObject> l;
                if (!byPage.TryGetValue(page, out l)) byPage[page] = l = new List<JObject>();
                l.Add((JObject)w);
            }
            for (int p = 0; p < numPages; p++)
            {
                var mine = new List<WidgetAnnotation>();
                foreach (Annotation a in pdf.Catalog.GetPage(p).GetAnnotations())
                {
                    var w = a as WidgetAnnotation;
                    if (w != null) mine.Add(w);
                }
                List<JObject> theirs;
                if (!byPage.TryGetValue(p, out theirs)) theirs = new List<JObject>();
                if (theirs.Count != mine.Count)
                {
                    d.Add(file, "page " + p, "widget.count", theirs.Count, mine.Count);
                    continue;
                }
                for (int i = 0; i < theirs.Count; i++) CompareWidget(d, file, theirs[i], mine[i]);
            }
        }

        /// <summary>The files of the oracle: (pdf path, password) by oracle file name.</summary>
        private static Dictionary<string, KeyValuePair<string, string>> OracleSources()
        {
            var result = new Dictionary<string, KeyValuePair<string, string>>();
            foreach (JToken f in Files())
            {
                result[(string)f["name"]] = new KeyValuePair<string, string>(Corpus.PdfPath((string)f["name"]), (string)f["password"]);
            }
            foreach (JToken f in (JArray)JObject.Parse(File.ReadAllText(Path.Combine(Corpus.EngineDir(), "corpus", "forms.json"), Encoding.UTF8))["unreadable"])
            {
                result[(string)f["name"]] = new KeyValuePair<string, string>(Corpus.PdfPath((string)f["name"]), null);
            }
            string fixtures = Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle", "fixtures");
            foreach (JToken f in (JArray)JObject.Parse(File.ReadAllText(Path.Combine(fixtures, "fixtures.json"), Encoding.UTF8))["files"])
            {
                result[(string)f["name"]] = new KeyValuePair<string, string>(Path.Combine(fixtures, (string)f["name"]), (string)f["password"]);
            }
            return result;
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
            var diffs = new Diffs();
            CompareField(diffs, "self", "multilist", 0, multi, actual["multilist"][0]);
            Assert.DoesNotContain("field.items", diffs.Keys.ConvertAll(k => k.Substring(k.IndexOf('|') + 1)));
            multi["items"][2]["displayValue"] = "x";
            diffs = new Diffs();
            CompareField(diffs, "self", "multilist", 0, multi, actual["multilist"][0]);
            Assert.Contains("self|field.items", diffs.Keys);

            JObject check = JObject.Parse("{\"name\":\"check\",\"value\":\"Choice1\",\"defaultValue\":\"Off\",\"exportValues\":\"Choice1\","
                + "\"type\":\"checkbox\",\"editable\":true,\"hidden\":false,\"page\":0}");
            diffs = new Diffs();
            CompareField(diffs, "self", "check", 0, check, actual["check"][0]);
            Assert.DoesNotContain("self|field.value", diffs.Keys);
            Assert.DoesNotContain("self|field.page", diffs.Keys);
            check["page"] = 1;
            diffs = new Diffs();
            CompareField(diffs, "self", "check", 0, check, actual["check"][0]);
            Assert.Contains("self|field.page", diffs.Keys);

            // A numeric tolerance for rectangles only.
            Assert.True(Same(JToken.Parse("[1,2.5]"), JToken.Parse("[1.005,2.5]"), 0.01));
            Assert.False(Same(JToken.Parse("[1,2.5]"), JToken.Parse("[1.5,2.5]"), 0.01));
        }

        [FieldOracleFact]
        public void TheWidgetComparerReportsEveryChangedProperty()
        {
            string fixtures = Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle");
            string oraclePath = Path.Combine(fixtures, "fields", "full-table-none.pdf.json");
            JObject root = JObject.Parse(File.ReadAllText(oraclePath, Encoding.UTF8));
            PdfFile pdf = PdfFile.Open(File.ReadAllBytes(Path.Combine(fixtures, "fixtures", "full-table-none.pdf")), null);

            var clean = new Diffs();
            CompareWidgets(clean, "self", pdf, root);
            Assert.Empty(clean.Items);

            JObject text = null;
            foreach (JToken w in (JArray)root["widgets"]) if ((string)w["fieldType"] == "Tx" && text == null) text = (JObject)w;
            text["rect"][0] = (double)text["rect"][0] + 0.5;
            text["maxLen"] = 99;
            text["defaultAppearance"]["fontSize"] = 77;
            var changed = new Diffs();
            CompareWidgets(changed, "self", pdf, root);
            Assert.Equal(new[] { "self|widget.rect", "self|widget.maxLen", "self|widget.defaultAppearance.fontSize" }, changed.Keys.ToArray());
        }

        [Fact]
        public void TheDefaultAppearanceParserReadsFontSizeAndColour()
        {
            Assert.Equal("{\"fontSize\":10.0,\"fontName\":\"Helv\",\"fontColor\":[0,0,128]}",
                ParseDefaultAppearance("/Helv 10 Tf 0 0 0.5 rg").ToString(Newtonsoft.Json.Formatting.None));
            Assert.Equal("{\"fontSize\":0.0,\"fontName\":\"F1\",\"fontColor\":[255,255,255]}",
                ParseDefaultAppearance("/F1 0 Tf 1 g").ToString(Newtonsoft.Json.Formatting.None));
        }

        [FieldOracleFact]
        public void FieldObjectsAndWidgetsMatchWhatPdfJsProduces()
        {
            Dictionary<string, KeyValuePair<string, string>> sources = OracleSources();
            string[] oracleFiles = Directory.GetFiles(OracleDir(), "*.json");
            Array.Sort(oracleFiles, StringComparer.Ordinal);
            Assert.True(oracleFiles.Length >= 50, "oracle files: " + oracleFiles.Length);

            var diffs = new Diffs();
            var report = new List<string>();
            int errors = 0;
            foreach (string oraclePath in oracleFiles)
            {
                string name = Path.GetFileNameWithoutExtension(oraclePath);
                KeyValuePair<string, string> source;
                Assert.True(sources.TryGetValue(name, out source), name + ": not in forms.json or the fixtures");
                var root = JObject.Parse(File.ReadAllText(oraclePath, Encoding.UTF8));
                int before = diffs.Items.Count;
                if (root["error"] != null)
                {
                    // pdf.js cannot read the file: the engine must not read its pages and fields either.
                    bool opened = true;
                    try
                    {
                        PdfFile bad = PdfFile.Open(File.ReadAllBytes(source.Key), source.Value);
                        int widgetCount = 0;
                        for (int p = 0; p < bad.Catalog.NumPages; p++)
                        {
                            foreach (Annotation a in bad.Catalog.GetPage(p).GetAnnotations()) if (a is WidgetAnnotation) widgetCount++;
                        }
                        int fieldCount = bad.AcroForm != null ? bad.AcroForm.GetFieldObjects().Count : 0;
                        if (widgetCount + fieldCount > 0) diffs.Add(name, "document", "open.fieldData", 0, widgetCount + " widgets, " + fieldCount + " fields");
                    }
                    catch (Exception)
                    {
                        opened = false;
                    }
                    if (opened) diffs.Add(name, "document", "open", "error " + root["error"]["name"], "opened");
                    errors++;
                    report.Add(name + ": unreadable in pdf.js (" + root["error"]["name"] + "), " + (opened ? "opened here (difference)" : "unreadable here"));
                    continue;
                }
                PdfFile pdf = PdfFile.Open(File.ReadAllBytes(source.Key), source.Value);
                IDictionary<string, IList<FieldObject>> actual = pdf.AcroForm != null
                    ? pdf.AcroForm.GetFieldObjects()
                    : new Dictionary<string, IList<FieldObject>>();
                var fieldObjects = root["fieldObjects"] as JObject ?? new JObject();
                CompareFieldObjects(diffs, name, fieldObjects, actual);
                CompareWidgets(diffs, name, pdf, root);
                report.Add(name + ": " + fieldObjects.Count + " field names, " + ((JArray)root["widgets"]).Count
                    + " widgets, " + (diffs.Items.Count - before) + " differences");
            }
            _output.WriteLine(string.Join("\n", report.ToArray()));
            Assert.Equal(2, errors);

            var unexpected = new List<string>();
            var used = new HashSet<string>();
            for (int i = 0; i < diffs.Items.Count; i++)
            {
                if (AllowedDifferences.ContainsKey(diffs.Keys[i])) used.Add(diffs.Keys[i]);
                else unexpected.Add(diffs.Items[i]);
            }
            Assert.True(unexpected.Count == 0, unexpected.Count + " differences from pdf.js:\n" + string.Join("\n", unexpected.GetRange(0, Math.Min(60, unexpected.Count)).ToArray()));
            foreach (string key in AllowedDifferences.Keys) Assert.True(used.Contains(key), "stale allowed difference " + key);
        }
    }
}
