// Test tooling for the AcroForm appearance work; original code, no pdf.js port. For every case of
// corpus/pdfjs-oracle/save: the values pdf.js saved are applied through the engine API, the generated appearances are
// compared with the ones pdf.js wrote (numbers normalised), the file is saved and reopened, and the pdf.js harness
// (when node is available) must read the same field values from our file as from the pdf.js one.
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
using static PdfViewerLibrary.Engine.Tests.Forms.AppearanceTestKit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    public class AppearanceSaveCorpusTests
    {
        internal static string SaveDir { get { return Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle", "save"); } }

        public static IEnumerable<object[]> Cases()
        {
            string[] dirs = Directory.GetDirectories(SaveDir);
            Array.Sort(dirs, StringComparer.Ordinal);
            foreach (string d in dirs) yield return new object[] { Path.GetFileName(d) };
        }

        [Fact]
        public void TheOracleHasTwentyTwoCases()
        {
            Assert.Equal(22, Directory.GetDirectories(SaveDir).Length);
        }

        internal static void Source(string name, out string path, out string password)
        {
            password = null;
            string fixtures = Path.Combine(Corpus.EngineDir(), "corpus", "pdfjs-oracle", "fixtures");
            string fixture = Path.Combine(fixtures, name + ".pdf");
            if (File.Exists(fixture))
            {
                path = fixture;
                foreach (JToken f in (JArray)JObject.Parse(File.ReadAllText(Path.Combine(fixtures, "fixtures.json")))["files"])
                    if ((string)f["name"] == name + ".pdf") password = (string)f["password"];
                return;
            }
            path = Corpus.PdfPath(name + ".pdf");
            foreach (JToken f in (JArray)JObject.Parse(File.ReadAllText(Path.Combine(Corpus.EngineDir(), "corpus", "forms.json"), Encoding.UTF8))["files"])
                if ((string)f["name"] == name + ".pdf") password = (string)f["password"];
        }

        private static List<WidgetAnnotation> WidgetsOf(AcroForm form, Func<AcroFormField, bool> field)
        {
            var list = new List<WidgetAnnotation>();
            foreach (AcroFormField f in form.Fields)
            {
                if (!field(f)) continue;
                foreach (FieldWidget w in f.Widgets) if (w.Annotation != null) list.Add(w.Annotation);
            }
            return list;
        }

        internal static WidgetAnnotation ById(AcroForm form, string id)
        {
            foreach (AcroFormField f in form.Fields)
                foreach (FieldWidget w in f.Widgets)
                    if (w.Annotation != null && w.Annotation.Id == id) return w.Annotation;
            return null;
        }

        // pdf.js save.mjs semantics: every widget of the named field gets its own storage entry.
        internal static void Apply(AcroForm form, JObject values)
        {
            foreach (KeyValuePair<string, JToken> kv in values)
            {
                List<WidgetAnnotation> widgets;
                if (kv.Key.StartsWith("id:", StringComparison.Ordinal))
                {
                    WidgetAnnotation one = ById(form, kv.Key.Substring(3));
                    Assert.NotNull(one);
                    widgets = new List<WidgetAnnotation> { one };
                }
                else
                {
                    widgets = WidgetsOf(form, f => f.FullName == kv.Key);
                    Assert.NotEmpty(widgets);
                }
                foreach (WidgetAnnotation w in widgets)
                {
                    var button = w as ButtonWidgetAnnotation;
                    if (button != null && button.RadioButton) form.SetValue(w, (string)kv.Value == button.ButtonValue);
                    else if (button != null && kv.Value.Type == JTokenType.String) form.SetValue(w, button.ExportValue == (string)kv.Value);
                    else if (button != null) form.SetValue(w, (bool)kv.Value);
                    else if (kv.Value.Type == JTokenType.Array) form.SetValue(w, kv.Value.Select(t => (string)t).ToArray());
                    else form.SetValue(w, (string)kv.Value);
                }
            }
        }

        private static string Latin1(byte[] b) { return Encoding.GetEncoding(28591).GetString(b); }

        [Theory]
        [MemberData(nameof(Cases))]
        public void OurSaveMatchesWhatPdfJsSaved(string name)
        {
            string dir = Path.Combine(SaveDir, name);
            string source, password;
            Source(name, out source, out password);
            JObject values = JObject.Parse(File.ReadAllText(Path.Combine(dir, "values.json"), Encoding.UTF8));
            JObject expected = JObject.Parse(File.ReadAllText(Path.Combine(dir, "out.pdf.appearances.json"), Encoding.UTF8));

            byte[] bytes = File.ReadAllBytes(source);
            PdfFile file = PdfFile.Open(bytes, password);
            AcroForm form = file.AcroForm;
            Assert.NotNull(form);
            Apply(form, values);
            Assert.True(form.IsModified);

            string tmp = Path.Combine(Path.GetTempPath(), "af-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                string outPath = Path.Combine(tmp, "out.pdf");
                form.Save(file, outPath);
                byte[] saved = File.ReadAllBytes(outPath);
                Assert.True(saved.Length > bytes.Length);
                // An incremental update: the original bytes are untouched.
                Assert.True(saved.Take(bytes.Length).SequenceEqual(bytes));

                PdfFile reopened = PdfFile.Open(saved, password);
                AcroForm reForm = reopened.AcroForm;
                int compared = 0;
                foreach (JToken wj in (JArray)expected["widgets"])
                {
                    string id = (string)wj["id"];
                    WidgetAnnotation w = ById(reForm, id);
                    Assert.True(w != null, "widget " + id + " is not in the saved file");
                    if (!(bool)wj["changed"]) continue;
                    Dict dict = w.Dict;
                    string state = (string)wj["as"];
                    string fieldType = (string)wj["fieldType"];
                    if (fieldType == "Btn")
                    {
                        Assert.Equal(state, dict.Get("AS") is Name ? ((Name)dict.Get("AS")).Value : null);
                    }
                    var ap = dict.Get("AP") as Dict;
                    if (((JObject)wj["streams"]).Count == 0)
                    {
                        // pdf.js could not encode the text with the font: no appearance, /NeedAppearances true on the AcroForm.
                        Assert.Null(ap);
                        Assert.True(reForm.NeedAppearances);
                        continue;
                    }
                    Assert.NotNull(ap);
                    object n = ap.Get("N");
                    foreach (KeyValuePair<string, JToken> s in ((JObject)wj["streams"]).Properties().Select(p => new KeyValuePair<string, JToken>(p.Name, p.Value)))
                    {
                        BaseStream stream;
                        if (s.Key.Length == 0) stream = n as BaseStream;
                        else stream = (n as Dict) != null ? ((Dict)n).Get(s.Key) as BaseStream : null;
                        Assert.True(stream != null, "widget " + id + " has no appearance stream for state \"" + s.Key + "\"");
                        stream.Reset();
                        Assert.Equal(Norm((string)s.Value), Norm(stream.GetString()));
                        compared++;
                    }
                }
                var changedFields = new HashSet<string>();
                foreach (JToken wj in (JArray)expected["widgets"]) if ((bool)wj["changed"]) changedFields.Add((string)wj["fieldName"]);
                if (changedFields.Count > 0 && ((JArray)expected["widgets"]).Any(x => ((JObject)x["streams"]).Count > 0 && (bool)x["changed"])) Assert.True(compared > 0);

                // The values read back from our file are the values set.
                foreach (KeyValuePair<string, JToken> kv in values)
                {
                    if (kv.Key.StartsWith("id:", StringComparison.Ordinal) || !changedFields.Contains(kv.Key)) continue;
                    AcroFormField field = reForm.Fields.First(f => f.FullName == kv.Key);
                    object value = reForm.GetValue(field);
                    if (kv.Value.Type == JTokenType.Array) Assert.Equal(kv.Value.Select(t => (string)t).ToArray(), (string[])value);
                    else if (field.Kind == AcroFormFieldKind.CheckBox && kv.Value.Type == JTokenType.Boolean) Assert.Equal((bool)kv.Value, (string)value != "Off");
                    else Assert.Equal((string)kv.Value, (string)value);
                }

                if (PdfJsHarness.IsAvailable)
                {
                    string[] args = password != null ? new[] { outPath, password } : new[] { outPath };
                    HarnessResult ours = PdfJsHarness.Run("check.mjs", args);
                    Assert.True(ours.ExitCode == 0, ours.StdErr + ours.StdOut);
                    JObject o = ours.Json;
                    Assert.True((bool)o["ok"], ours.StdOut);
                    string[] refArgs = password != null ? new[] { Path.Combine(dir, "out.pdf"), password } : new[] { Path.Combine(dir, "out.pdf") };
                    JObject theirs = PdfJsHarness.Run("check.mjs", refArgs).Json;
                    Assert.True((bool)theirs["ok"]);
                    Assert.Equal(theirs["fields"].ToString(), o["fields"].ToString());
                }
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch (IOException) { }
            }
        }
    }
}
